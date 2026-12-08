// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.for_Documentation.given;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.given;

namespace Cratis.Screenplay.for_Documentation;

public class when_using_query_tones : a_semantic_binder
{
    [Fact]
    void should_require_a_clock_for_clock_dependent_tones()
    {
        var plan = Plan(Source().Replace("        given clock \"2026-11-14T10:00:00Z\"\n", "", StringComparison.Ordinal));
        var specification = plan.Specifications.Values.Single(candidate => candidate.Name == "ClassifyOpenInvoices");
        var outcome = new SemanticSpecificationRunner().Run(plan, specification.Id).Execution;
        Assert.Equal(SemanticRejectionCategory.Contract, Assert.IsType<SemanticRejected>(outcome).Category);
    }

    [Fact]
    void should_not_persist_derived_fields_in_the_read_model()
    {
        var plan = Plan(Source());
        var readModel = Assert.Single(plan.ReadModels.Values);
        Assert.DoesNotContain(readModel.Properties, property => property.Name.StartsWith("dueState", StringComparison.Ordinal));
        foreach (var specification in plan.Specifications.Values)
        {
            var run = new SemanticSpecificationRunner().Run(plan, specification.Id);
            Assert.True(run.Passed, string.Join('\n', run.Failures));
        }
    }

    static string Source() => File.ReadAllText(Path.Combine(Directory.GetParent(DocumentationExamples.Root())!.FullName,
        "Source", "Screenplay", "Compiler", "Conformance", "query-tones.play"));

    SemanticExecutionPlan Plan(string source)
    {
        var bound = Bind(source);
        Assert.True(bound.Success, string.Join('\n', bound.Diagnostics.Select(diagnostic => diagnostic.Code)));
        return SemanticExecutionPlan.Compile(bound.Value!.Model).Plan!;
    }
}
