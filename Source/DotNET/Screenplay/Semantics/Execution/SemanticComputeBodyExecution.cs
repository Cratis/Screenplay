// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution;

internal sealed class SemanticComputeBodyExecution(ISemanticBodyExecutionProvider? provider, SemanticRuleBodyExecution? bodies)
{
    internal static readonly SemanticComputeBodyExecution None = new(null, null);

    internal bool HasProvider => provider is not null;

    internal static SemanticComputeBodyExecution For(ISemanticEvaluator? evaluator) => evaluator switch
    {
        SemanticEvaluator semantic => semantic.ComputeBodies,
        SemanticCancellationEvaluator scoped => For(scoped.Evaluator),
        _ => None
    };

    /// <summary>Starts a run with its own provider when the evaluator creates providers from a factory.</summary>
    /// <param name="evaluator">The evaluator the host supplied.</param>
    /// <param name="application">The application whose bodies run.</param>
    /// <param name="cancellationToken">The run cancellation.</param>
    /// <returns>The run to dispose, or null when the evaluator has no factory.</returns>
    internal static SemanticBodyExecutionRun? BeginRun(ISemanticEvaluator? evaluator, SemanticApplication application, CancellationToken cancellationToken) => evaluator switch
    {
        SemanticEvaluator semantic => semantic.BeginBodyRun(application, cancellationToken),
        SemanticCancellationEvaluator scoped => BeginRun(scoped.Evaluator, application, cancellationToken),
        _ => null
    };

    internal SemanticComputeBodyResult Compute(SemanticWorkflow workflow, SemanticWorkflowNode node, SemanticComputeContext context, CancellationToken cancellationToken)
    {
        var body = bodies?.FindBody(node.RequirementId, SemanticImplementationRole.WorkflowCompute);
        if (body is null || !IsVerified(body, workflow, node))
        {
            return SemanticComputeBodyResult.Unsupported("No resolved, content-verified result-v1 compute body is available.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        SemanticComputeBodyResult? result;
        try
        {
            result = Task.Run(async () => await provider!.ComputeAsync(body, context, cancellationToken).ConfigureAwait(false)).GetAwaiter().GetResult();
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return SemanticComputeBodyResult.Unsupported($"Provider threw {exception.GetType().Name}.");
        }

        return result is null ? SemanticComputeBodyResult.Unsupported("The provider returned no compute result.") : Validate(workflow, node, result);
    }

    static SemanticComputeBodyResult Validate(SemanticWorkflow workflow, SemanticWorkflowNode node, SemanticComputeBodyResult result)
    {
        if (result.Diagnostic is not null) return SemanticComputeBodyResult.Unsupported(SemanticRuleBodyExecution.Sanitize(result.Diagnostic));
        var outlets = workflow.Edges.Where(edge => edge.From == node.Name).Select(edge => edge.Outlet).Distinct(StringComparer.Ordinal).ToArray();
        var outlet = result.Outlet;
        if (outlet is null)
        {
            if (outlets.Length != 1 || outlets[0] != "next") return SemanticComputeBodyResult.Unsupported($"Compute '{node.Name}' has outlets [{string.Join(", ", outlets)}]; the body must choose one.");
            outlet = "next";
        }
        else if (!outlets.Contains(outlet, StringComparer.Ordinal))
        {
            return SemanticComputeBodyResult.Unsupported($"Compute '{node.Name}' returned outlet '{SemanticRuleBodyExecution.Sanitize(outlet)}', which it does not declare.");
        }

        if (result.Returned.IsDefault) return SemanticComputeBodyResult.Unsupported($"Compute '{node.Name}' returned no value list.");
        var names = result.Returned.Select(value => value.Name).ToArray();
        var declared = node.Returns.Select(field => field.Name).ToArray();
        if (names.Distinct(StringComparer.Ordinal).Count() != names.Length || !names.Order(StringComparer.Ordinal).SequenceEqual(declared.Order(StringComparer.Ordinal), StringComparer.Ordinal))
        {
            return SemanticComputeBodyResult.Unsupported($"Compute '{node.Name}' must return exactly [{string.Join(", ", declared)}].");
        }

        return result with { Outlet = outlet };
    }

    static bool IsVerified(SemanticImplementationBody body, SemanticWorkflow workflow, SemanticWorkflowNode node)
    {
        var requirement = body.Requirement;
        return !requirement.IsAmbiguous && !string.IsNullOrWhiteSpace(requirement.Language) &&
            requirement.AttachmentResolution == SemanticAttachmentResolution.Resolved && requirement.ContextVersion == 1 && requirement.ResultVersion == 1 &&
            requirement.Member == $"{workflow.Name}/{node.Name}" && requirement.RequirementId == node.RequirementId && SemanticRuleBodyExecution.MatchesHash(body);
    }
}
