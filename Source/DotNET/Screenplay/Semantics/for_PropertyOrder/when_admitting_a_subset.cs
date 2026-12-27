// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_PropertyOrder;

public class when_admitting_a_subset : Specification
{
    const string Removed = "\n    slice StateView Removed\n      readmodel View\n        id String\n      query Scoped => View[]\n        scoped to identity";
    AdmissibleCompilationResult _result;

    void Because() => _result = new SemanticModelCompiler().CompileAdmissible(
        property_order_source.Name,
        property_order_source.Documents(property_order_source.Source + Removed),
        property_order_source.Options);

    [Fact]
    void should_record_order_after_excluding_the_refused_slice()
    {
        _result.Compilation.Success.ShouldBeTrue();
        _result.Exclusions.Select(exclusion => exclusion.Address).ShouldEqual(["Work/Tasks/Removed"]);
        var compilation = _result.Compilation.Value!;
        compilation.Options.ShouldEqual(property_order_source.Options);
        compilation.Model.SemanticVersion.ShouldEqual(SemanticVersion.V94);
        var models = property_order_source.Slices(compilation.Model).SelectMany(slice => slice.ReadModels).ToDictionary(model => model.Name);
        property_order_source.DeclaredNames(models["Task"]).ShouldEqual(["name", "dueOn"]);
        property_order_source.DeclaredNames(models["Label"]).ShouldEqual(["name"]);
    }
}
