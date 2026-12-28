// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.for_Documentation.given;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.given;

namespace Cratis.Screenplay.for_Documentation;

public class when_running_the_verify_your_model_example : a_semantic_binder
{
    // The page states two specifications and tells the reader to change this expected time.
    const int DocumentedSpecifications = 2;
    const string DocumentedExpectation = "borrowedAt = \"2026-03-01T09:00:00Z\"";
    const string MistakenExpectation = "borrowedAt = \"2026-03-02T09:00:00Z\"";

    string _source = string.Empty;
    string _bindingErrors = string.Empty;
    List<SemanticSpecificationRun> _runs = [];
    List<SemanticSpecificationRun> _mistakenRuns = [];

    void Because()
    {
        var text = File.ReadAllText(Path.Combine(DocumentationExamples.Root(), "screenplay", "verify-your-model.md"));
        _source = text.Split("```screenplay\n", StringSplitOptions.None)[1].Split("```", StringSplitOptions.None)[0];
        (_bindingErrors, _runs) = RunAll(_source);
        (_, _mistakenRuns) = RunAll(_source.Replace(DocumentedExpectation, MistakenExpectation, StringComparison.Ordinal));
    }

    [Fact] void should_bind_the_complete_model() => _bindingErrors.ShouldEqual(string.Empty);
    [Fact] void should_run_every_documented_specification() => _runs.Count.ShouldEqual(DocumentedSpecifications);
    [Fact] void should_pass_every_specification() => string.Join('\n', _runs.Where(run => !run.Passed).Select(run => run.Execution.ToString())).ShouldEqual(string.Empty);
    [Fact] void should_contain_the_text_the_reader_is_told_to_change() => _source.Contains(DocumentedExpectation, StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_still_run_every_specification_with_the_documented_mistake() => _mistakenRuns.Count.ShouldEqual(DocumentedSpecifications);
    [Fact] void should_not_pass_with_the_documented_mistake() => _mistakenRuns.Count(run => !run.Passed).ShouldEqual(1);

    (string BindingErrors, List<SemanticSpecificationRun> Runs) RunAll(string source)
    {
        var bound = Bind(source);
        var bindingErrors = string.Join('\n', bound.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}"));
        if (!bound.Success)
        {
            return (bindingErrors, []);
        }

        var plan = SemanticExecutionPlan.Compile(bound.Value!.Model).Plan!;
        var runner = new SemanticSpecificationRunner();
        return (bindingErrors, [.. plan.Specifications.Values.Select(specification => runner.Run(plan, specification.Id))]);
    }
}
