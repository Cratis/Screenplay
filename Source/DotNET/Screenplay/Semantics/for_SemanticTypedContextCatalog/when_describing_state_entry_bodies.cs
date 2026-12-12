// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.given;
using Cratis.Screenplay.Semantics.for_SemanticTypedContextCatalog.given;

namespace Cratis.Screenplay.Semantics.for_SemanticTypedContextCatalog;

public class when_describing_state_entry_bodies : a_semantic_binder
{
    CompilationResult<SemanticCompilation> _bound;
    CompilationResult<SemanticCompilation> _failed;
    CompilationResult<SemanticCompilation> _initialOnly;
    byte[] _sidecar = [];

    void Because()
    {
        _bound = Bind(a_state_entry_body_model.Source);
        _failed = Bind(a_state_entry_body_model.Source + "\nstatemachine Invalid\n  follows Missing\n  state Initial initial\n");
        _initialOnly = Bind(a_state_entry_body_model.Source.Replace("  state Packed final\n    entering\n      ```csharp\n      return;\n      ```", "  state Packed final", StringComparison.Ordinal));
        _sidecar = SemanticTypedContextSerializer.Serialize(_bound.TypedContextDescriptors);
    }

    internal static byte[] GoldenBytes()
    {
        var bound = new when_describing_state_entry_bodies().Bind(a_state_entry_body_model.Source);
        Assert.True(bound.Success, string.Join('\n', bound.Diagnostics.Select(diagnostic => diagnostic.Message)));
        return SemanticTypedContextSerializer.Serialize(bound.TypedContextDescriptors);
    }

    [Fact]
    void should_describe_each_entering_fact_but_not_initialization()
    {
        Assert.True(_bound.Success, string.Join('\n', _bound.Diagnostics.Select(diagnostic => diagnostic.Message)));
        var application = _bound.Value!.Model.Application;
        var parcel = application.Modules.Single().Features.Single().Slices.Single();
        var row = parcel.ReadModels.Single();
        var machine = application.StateMachines.Single();
        var entered = machine.States.Single(state => state.Name == "Packed");
        var requirementId = entered.Entering.Single().RequirementId;
        var requirement = _bound.ImplementationRequirements.Single(value => value.RequirementId == requirementId);
        (requirement.Role, requirement.ContextVersion, requirement.ResultVersion, requirement.RequiredCapability)
            .ShouldEqual((SemanticImplementationRole.StateEntryBody, 1u, 1u, "pure"));
        var enteringEvents = parcel.Events.Where(fact => fact.Name is "OrderPacked" or "PackingConfirmed").ToArray();
        Assert.Equal(2, enteringEvents.Length);
        Assert.Equal(2, _bound.TypedContextDescriptors.Length);

        foreach (var fact in enteringEvents)
        {
            var descriptor = _bound.TypedContextDescriptors.Single(value => value.OperationId == fact.Id);
            descriptor.RequirementId.ShouldEqual(requirementId);
            descriptor.Result.ShouldBeNull();
            Assert.Equal(new[] { "Machine", "State", "Row", "Fact", "Key", "Tenant", "Occurred", "SequenceNumber" }, descriptor.Members.Select(member => member.Name));
            var members = descriptor.Members;
            (members[0].Source.Kind, members[0].Source.ConstantValue, members[0].Type.RuntimeToken).ShouldEqual((SemanticContextSourceKinds.StateMachine, machine.Name, "Text"));
            (members[1].Source.Kind, members[1].Source.ConstantValue, members[1].Type.RuntimeToken).ShouldEqual((SemanticContextSourceKinds.MachineState, entered.Name, "Text"));
            (members[2].IsNullable, members[2].Source.Kind, members[2].Type.Shape).ShouldEqual((true, SemanticContextSourceKinds.ReadModel, (SemanticId?)row.Id));
            (members[3].IsNullable, members[3].Source.Kind, members[3].Source.EventRevision, members[3].Type.Shape)
                .ShouldEqual((false, SemanticContextSourceKinds.EnteringFact, (EventContractRevision?)fact.Revision, (SemanticId?)fact.Id));
            (members[4].Source.Kind, members[4].Source.SemanticId).ShouldEqual((SemanticContextSourceKinds.EventSourceId, (SemanticId?)fact.Id));
        }
    }

    [Fact]
    void should_publish_no_state_entry_context_after_a_failed_bind()
    {
        _failed.Success.ShouldBeFalse();
        _failed.ImplementationRequirements.Any(value => value.Role == SemanticImplementationRole.StateEntryBody).ShouldBeTrue();
        _failed.TypedContextDescriptors.ShouldBeEmpty();
    }

    [Fact]
    void should_only_raise_the_revision_when_there_is_a_state_entry_descriptor()
    {
        Assert.True(_initialOnly.Success, string.Join('\n', _initialOnly.Diagnostics.Select(diagnostic => diagnostic.Message)));
        _initialOnly.ImplementationRequirements.Single().Role.ShouldEqual(SemanticImplementationRole.StateEntryBody);
        _initialOnly.TypedContextDescriptors.ShouldBeEmpty();
        using var initial = JsonDocument.Parse(SemanticTypedContextSerializer.Serialize(_initialOnly.TypedContextDescriptors));
        using var entered = JsonDocument.Parse(_sidecar);
        initial.RootElement.GetProperty("contractRevision").GetUInt32().ShouldEqual(1u);
        entered.RootElement.GetProperty("contractRevision").GetUInt32().ShouldEqual(5u);
    }

    [Fact]
    void should_match_the_state_entry_context_vector()
    {
        using var stream = typeof(when_describing_state_entry_bodies).Assembly.GetManifestResourceStream("Cratis.Screenplay.Semantics.Serialization.Golden.state-entry-body-context-v5.json")!;
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        _sidecar.SequenceEqual(buffer.ToArray()).ShouldBeTrue();
    }
}
