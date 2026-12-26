// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Comparison;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_lifecycles.given;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_ExecutableSemanticModelScope;

// Versions before v76 write a workflow without its identities instead of refusing it.
public class when_selecting_a_module_beside_a_workflow : Specification
{
    const string ComputedQuery = """
        module Work
          feature Tasks
            slice StateView Late
              readmodel LateTask
                name String key
                dueOn Date
              query LateTasks => LateTask[]
                calendar "Europe/Oslo"
                compute daysLate = days from dueOn to today
        """;

    ExecutableSemanticModel _model;
    ExecutableSemanticModel _scoped;

    void Because()
    {
        _model = ComparedModel.FromSources("Scopes", new Dictionary<string, string> { ["application.play"] = $"{a_lifecycle_source.Source}\n{ComputedQuery}\n" }).Workspace.Compilation.Value!.Model!;
        _scoped = SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(ExecutableSemanticModelScope.Select(_model, "Billing")));
    }

    [Fact] void should_leave_the_version_that_carries_computed_fields() => _scoped.SemanticVersion.IsAtLeast(SemanticVersion.V91).ShouldBeFalse();
    [Fact] void should_keep_a_version_that_carries_workflow_identities() => _scoped.SemanticVersion.IsAtLeast(SemanticVersion.V76).ShouldBeTrue();
    [Fact] void should_keep_the_workflow_identities() => _scoped.Application.Workflows.Select(workflow => workflow.Id).ShouldContainOnly(_model.Application.Workflows.Select(workflow => workflow.Id));
}
