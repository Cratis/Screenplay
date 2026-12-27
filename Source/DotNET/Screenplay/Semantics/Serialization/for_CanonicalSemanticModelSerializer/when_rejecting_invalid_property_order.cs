// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Semantics.for_PropertyOrder;
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_rejecting_invalid_property_order : Specification
{
    SemanticApplication _application;
    SemanticModule _module;
    SemanticFeature _feature;
    SemanticSlice _slice;
    SemanticReadModel _model;

    void Establish()
    {
        _application = canonical_serialization_golden_vectors.CreateSemanticModelV37_1().Application;
        _module = _application.Modules[0];
        _feature = _module.Features[0];
        _slice = _feature.Slices.Single(slice => !slice.ReadModels.IsEmpty);
        _model = _slice.ReadModels.Single();
    }

    [Fact] void should_refuse_missing_property_identities() => Reject([_model.PropertyOrder[0]]);
    [Fact] void should_refuse_duplicate_property_identities() => Reject([.. Enumerable.Repeat(_model.PropertyOrder[0], _model.PropertyOrder.Length)]);
    [Fact] void should_refuse_foreign_property_identities() => Reject(_model.PropertyOrder.SetItem(0, _slice.Id));
    [Fact] void should_refuse_redundant_canonical_order() => Reject([.. _model.PropertyOrder.OrderBy(id => id.ToString(), StringComparer.Ordinal)]);

    [Theory]
    [InlineData("missing")]
    [InlineData("duplicate")]
    [InlineData("foreign")]
    [InlineData("partial")]
    [InlineData("earlier-version")]
    void should_refuse_an_invalid_PropertyOrder_contract(string violation)
    {
        var model = property_order_source.Compile(property_order_source.Source).Model;
        var module = model.Application.Modules.Single();
        var feature = module.Features.Single();
        var slice = feature.Slices.Single(value => value.Name == "Browse");
        var readModel = slice.ReadModels.Single();
        ImmutableArray<SemanticId> order = violation switch
        {
            "missing" => [readModel.PropertyOrder[0]],
            "duplicate" => readModel.PropertyOrder.SetItem(1, readModel.PropertyOrder[0]),
            "foreign" => readModel.PropertyOrder.SetItem(1, slice.Id),
            "partial" => [],
            _ => readModel.PropertyOrder
        };
        var changed = slice with { ReadModels = [readModel with { PropertyOrder = order }] };
        var application = model.Application with
        {
            Modules = [module with { Features = [feature with { Slices = feature.Slices.Replace(slice, changed) }] }]
        };
        var (language, semantic) = violation == "earlier-version"
            ? (LanguageVersion.V91, SemanticVersion.V91)
            : (LanguageVersion.V94, SemanticVersion.V94);
        Catch.Exception(() => ExecutableSemanticModel.Create(language, semantic, application)).ShouldBeOfExactType<InvalidSemanticContract>();
    }

    void Reject(ImmutableArray<SemanticId> order)
    {
        var slice = _slice with { ReadModels = [_model with { PropertyOrder = order }] };
        var feature = _feature with { Slices = _feature.Slices.Replace(_slice, slice) };
        var module = _module with { Features = _module.Features.Replace(_feature, feature) };
        var application = _application with { Modules = _application.Modules.Replace(_module, module) };
        Catch.Exception(() => ExecutableSemanticModel.Create(LanguageVersion.V37_1, SemanticVersion.V37_1, application)).ShouldBeOfExactType<InvalidSemanticContract>();
    }
}
