// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_round_tripping_workflow_identities : Specification
{
    [Fact]
    void should_round_trip_the_v76_golden_with_workflow_and_node_ids()
    {
        var bound = canonical_serialization_golden_vectors.CreateSemanticModelV76();
        var bytes = canonical_serialization_golden_vectors.EsmV76Bytes;
        var read = SemanticModelSerializer.Deserialize(bytes);
        var workflow = read.Application.Workflows.Single();
        var expected = bound.Application.Workflows.Single();

        read.SemanticVersion.ShouldEqual(SemanticVersion.V76);
        workflow.Id.ShouldEqual(expected.Id);
        workflow.Nodes.Select(node => node.Id).ShouldEqual(expected.Nodes.Select(node => node.Id));
        SemanticModelSerializer.Serialize(bound).ShouldEqual(bytes);
        SemanticModelSerializer.Serialize(read).ShouldEqual(bytes);
    }

    [Fact]
    void should_derive_ids_when_reading_a_v75_workflow_without_changing_its_bytes()
    {
        var bound = canonical_serialization_golden_vectors.CreateSemanticModelV76();
        var historical = ExecutableSemanticModel.Create(LanguageVersion.V75, SemanticVersion.V75, bound.Application);
        var bytes = SemanticModelSerializer.Serialize(historical);
        var read = SemanticModelSerializer.Deserialize(bytes);
        var workflow = read.Application.Workflows.Single();
        var expected = bound.Application.Workflows.Single();

        workflow.Id.ShouldEqual(expected.Id);
        workflow.Nodes.Select(node => node.Id).ShouldEqual(expected.Nodes.Select(node => node.Id));
        SemanticModelSerializer.Serialize(read).ShouldEqual(bytes);
    }

    [Fact]
    void should_keep_binding_and_serializing_the_workflow_free_v75_golden_byte_for_byte()
    {
        var model = canonical_serialization_golden_vectors.CreateSemanticModelV75();

        model.Application.Workflows.ShouldBeEmpty();
        model.SemanticVersion.ShouldEqual(SemanticVersion.V75);
        model.LanguageVersion.ShouldEqual(LanguageVersion.V75);
        SemanticModelSerializer.Serialize(model).ShouldEqual(canonical_serialization_golden_vectors.EsmV75Bytes);
    }
}
