// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.given;
using Cratis.Screenplay.Semantics.for_SemanticTypedContextCatalog.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticLifecycleRunner;

public class when_entering_a_state_with_a_body : a_semantic_binder
{
    string _waitingRequirementId = null!;
    string _packedRequirementId = null!;
    ImmutableArray<SemanticLifecycleSpecificationResult> _results;

    void Because()
    {
        var bound = Bind(a_state_entry_body_model.Source);
        Assert.True(bound.Success, string.Join('\n', bound.Diagnostics.Select(diagnostic => diagnostic.Message)));
        var model = bound.Value!.Model;
        var states = model.Application.StateMachines.Single().States;
        _waitingRequirementId = states.Single(state => state.Name == "Waiting").Entering.Single().RequirementId!;
        _packedRequirementId = states.Single(state => state.Name == "Packed").Entering.Single().RequirementId!;
        _results = SemanticLifecycleRunner.RunAll(model);
    }

    [Fact]
    void should_pass_and_report_the_activation_body_before_the_transition_body()
    {
        var result = _results.Single(value => value.Name == "PackingEntersPacked");
        result.Passed.ShouldBeTrue();
        result.Unevaluated.Length.ShouldEqual(2);
        result.Unevaluated[0].ShouldContain(_waitingRequirementId);
        result.Unevaluated[1].ShouldContain(_packedRequirementId);
    }

    [Fact]
    void should_not_report_a_body_from_history_if_the_appended_fact_does_not_enter_the_state()
    {
        var result = _results.Single(value => value.Name == "RepeatedPackingDoesNotReenter");
        result.Passed.ShouldBeTrue();
        result.Unevaluated.ShouldBeEmpty();
    }
}
