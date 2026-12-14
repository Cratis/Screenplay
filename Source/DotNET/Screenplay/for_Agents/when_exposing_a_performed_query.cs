// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Agents;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.for_Agents;

public class when_exposing_a_performed_query : given.an_exposed_operation_identity_model
{
    CompilationResult<SemanticCompilation> _result;
    AgentCapabilityManifestEmission _emission;

    void Because()
    {
        _result = Bind(PerformedQueryModel + "\n" + Allowlist);
        _emission = AgentCapabilityManifest.From(_result);
    }

    [Fact] void should_compile_without_errors() => Assert.True(_result.Success, string.Join('\n', _result.Diagnostics.Select(diagnostic => diagnostic.Message)));
    [Fact] void should_select_esm_v79() => _result.Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V79);
    [Fact]
    void should_list_the_query_operation_with_its_slice_path()
    {
        var operation = _emission.Manifest!.Operations.Single(operation => operation.Kind == "query");
        operation.Operation.ShouldEqual("Sales.Invoices.Listing.All");
        operation.Module.ShouldEqual("Sales");
        operation.Features.SequenceEqual(["Invoices"]).ShouldBeTrue();
        operation.Slice.ShouldEqual("Listing");
    }

    [Fact]
    void should_round_trip_the_canonical_bytes()
    {
        var bytes = SemanticModelSerializer.Serialize(_result.Value!.Model);
        SemanticModelSerializer.Serialize(SemanticModelSerializer.Deserialize(bytes)).ShouldEqual(bytes);
    }
}
