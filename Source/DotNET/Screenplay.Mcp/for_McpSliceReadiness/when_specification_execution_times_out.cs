// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;

namespace Cratis.Screenplay.Mcp.for_McpSliceReadiness;

public class when_specification_execution_times_out : given.a_slice
{
    JsonElement _step;

    void Establish()
    {
        const string mapped = "          for projectId\n          projectId = projectId\n          name = name";
        const string handled = "          for projectId\n        handler\n          ```csharp\n          return payload;\n          ```";
        File.WriteAllText(Path.Combine(RootPath, "application.play"), Model.Replace(mapped, handled, StringComparison.Ordinal));
        Connection = new(new McpTools(Root, new timed_out_factory(), TestContext.Current.CancellationToken));
        Initialize();
        Call("open-workspace");
    }

    void Because() => _step = Step(Readiness(new { includeExecution = true }), "specs");

    [Fact] void should_report_unknown_instead_of_a_failure() => _step.GetProperty("status").GetString().ShouldEqual("unknown");
    [Fact] void should_preserve_the_timeout_outcome() => _step.GetProperty("evidence").GetProperty("outcome").GetString().ShouldEqual("timedOut");

    sealed class timed_out_factory : ISemanticBodyExecutionProviderFactory
    {
        public ValueTask<ISemanticBodyExecutionProvider> CreateAsync(SemanticApplication application, IReadOnlyDictionary<string, SemanticImplementationBody> bodies, CancellationToken cancellationToken) => new(new timed_out_handler());
    }

    sealed class timed_out_handler : ISemanticBodyExecutionProvider
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public ValueTask<SemanticBodyExecutionResult> EvaluateAsync(SemanticImplementationBody body, SemanticRuleContext context, CancellationToken cancellationToken) => throw new InvalidOperationException();

        public ValueTask<SemanticCommandBodyResult> HandleAsync(SemanticImplementationBody body, SemanticCommandContext context, CancellationToken cancellationToken) =>
            throw new SemanticCommandBodyFaultException("RegisterProject", SemanticCommandBodyFaultKind.TimedOut, new TimeoutException());
    }
}
