// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_a_performed_query_with_a_combined_anonymous_gate : given.a_semantic_binder
{
    const string Source =
        """
        policy Anyone
          require anonymous
        policy Staff
          require role "Staff"
        module Sales
          feature Invoices
            slice StateView Listing
              readmodel Invoice
                invoiceId Uuid key
              query ByPerformer => Invoice[]
                authorize Anyone
                performer
                  ```csharp
                  return [];
                  ```
        """;

    ExecutableSemanticModel _model;
    SemanticApplication _combined;
    CompilationResult<SemanticCompilation> _sourceBinding;

    void Establish()
    {
        _model = Bind(Source).Value!.Model;
        var module = _model.Application.Modules.Single();
        var feature = module.Features.Single();
        var slice = feature.Slices.Single();
        var query = slice.PerformedQueries.Single() with
        {
            Authorization = new SemanticLogicalAuthorization(new SemanticPolicyReference("Anyone"), SemanticLogicalOperator.And, new SemanticPolicyReference("Staff"))
        };
        _combined = _model.Application with
        {
            Modules = [module with { Features = [feature with { Slices = [slice with { PerformedQueries = [query] }] }] }]
        };
    }

    void Because() => _sourceBinding = Bind(Source.Replace("authorize Anyone", "authorize Anyone and Staff", StringComparison.Ordinal));

    [Fact]
    void should_refuse_it_when_binding_source()
    {
        _sourceBinding.Success.ShouldBeFalse();
        _sourceBinding.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.InvalidSemanticBinding);
    }

    [Fact] void should_count_it_as_a_composite() => AnonymousComposites.Uses(_combined).ShouldBeTrue();

    [Fact]
    void should_refuse_it_when_creating_a_model() =>
        Catch.Exception(() => ExecutableSemanticModel.Create(_model.LanguageVersion, _model.SemanticVersion, _combined))
            .ShouldBeOfExactType<InvalidSemanticContract>();

    [Fact]
    void should_refuse_it_when_deserializing()
    {
        var restricted = Source
            .Replace("require anonymous", "require authenticated", StringComparison.Ordinal)
            .Replace("authorize Anyone", "authorize Anyone and Staff", StringComparison.Ordinal);
        var json = Encoding.UTF8.GetString(SemanticModelSerializer.Serialize(Bind(restricted).Value!.Model));
        var combined = json.Replace("\"kind\":\"authenticated\"", "\"kind\":\"anonymous\"", StringComparison.Ordinal);

        combined.ShouldNotEqual(json);
        var exception = Catch.Exception(() => SemanticModelSerializer.Deserialize(Encoding.UTF8.GetBytes(combined)));
        exception.ShouldBeOfExactType<InvalidSemanticContract>();
        exception.Message.ShouldContain("An anonymous policy must be the whole effective authorization");
    }
}
