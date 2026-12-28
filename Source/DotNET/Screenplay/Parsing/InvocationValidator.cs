// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Validates every <c>invokes &lt;System&gt;.&lt;Ability&gt;</c> call site: reactions, workflow actions and approvals,
/// state machine entries and operation phases.
/// </summary>
internal sealed class InvocationValidator
{
    [ThreadStatic]
    static Dictionary<string, string>? _concepts;

    readonly Dictionary<string, AbilitySyntax> _abilities = new(StringComparer.Ordinal);
    readonly ParserContext _context;

    InvocationValidator(ApplicationSyntax application, ParserContext context)
    {
        _context = context;
        foreach (var system in application.Systems)
        {
            foreach (var ability in system.Abilities)
            {
                _abilities.TryAdd($"{system.Name}.{ability.Name}", ability);
            }
        }
    }

    internal static void Validate(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context)
    {
        _concepts = application.Concepts.GroupBy(concept => concept.Name, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First().Type, StringComparer.Ordinal);

        // A composite type or import named 'Time' holds no primitive literal to check.
        if (PrimitiveNames.Claims(application)) _concepts.TryAdd(PrimitiveNames.Time, string.Empty);
        new InvocationValidator(application, context).ValidateApplication(application, declarations);
    }

    static bool LiteralFits(ExpressionSyntax source, TypeRefSyntax type)
    {
        if (source is not LiteralExpressionSyntax { Value: { } value } || type.IsCollection)
        {
            return true;
        }

        return LiteralKinds.Fits(value, (_concepts ?? []).GetValueOrDefault(type.Name) ?? type.Name);
    }

    void ValidateApplication(ApplicationSyntax application, ConsistencyDeclarations declarations)
    {
        foreach (var (slice, _) in declarations.Slices)
        {
            ValidateSliceInvocations(slice);
        }

        foreach (var answer in declarations.Slices.SelectMany(entry => entry.Slice.Specifications).SelectMany(specification => specification.GivenAbilityAnswers))
        {
            ValidateAnswer(answer);
        }

        foreach (var machine in application.StateMachines)
        {
            ValidateStateEntries(machine);
        }

        foreach (var workflow in application.Workflows)
        {
            ValidateWorkflow(workflow);
            WorkflowDominance.Validate(workflow, _context);
        }

        new InvocationValueScopeWalker(_context).VisitApplication(application);
    }

    void ValidateSliceInvocations(SliceSyntax slice)
    {
        foreach (var trigger in slice.Reactions.SelectMany(reaction => reaction.Triggers))
        {
            foreach (var invocation in trigger.Invokes ?? [])
            {
                ValidateReactionInvocation(trigger, invocation);
            }
        }

        var phases = OperationDeclarations.In(slice).SelectMany(operation => new[] { operation.Execute, operation.Compensate }).OfType<OperationPhaseSyntax>();
        foreach (var invocation in phases.SelectMany(phase => phase.Invocations))
        {
            ValidateSite(invocation.Command, invocation.Mappings, invocation.Location);
        }
    }

    void ValidateStateEntries(StateMachineSyntax machine)
    {
        foreach (var entry in machine.States.SelectMany(state => state.Entering).Where(entry => entry.EntryKind == StateEntryKind.Invoke))
        {
            if (ValidateSite(entry.Target, entry.Mappings, entry.Location) is { AnswersLater: true })
            {
                _context.Error(DiagnosticCodes.AnswersLaterInStateMachine, $"'{entry.Target}' answers later; a state machine has no data to hold the answer - start a workflow instead.", entry.Location);
            }
        }
    }

    void ValidateAnswer(SpecificationAbilityAnswerSyntax answer)
    {
        if (!_abilities.TryGetValue(answer.Ability, out var ability))
        {
            _context.Error(DiagnosticCodes.UnknownInvocationTarget, $"'{answer.Ability}' is not a declared system ability.", answer.Location);
            return;
        }

        if (answer.Answer == "answers" && !ability.Outcomes.Any(outcome => outcome.Name == answer.Outcome))
        {
            _context.Error(DiagnosticCodes.UnknownInvocationOutcome, $"'{answer.Ability}' declares no outcome '{answer.Outcome}'.", answer.Location);
        }

        foreach (var value in answer.Values.Where(value => !ability.Returns.Any(field => field.Name == value.Property)))
        {
            _context.Error(DiagnosticCodes.InvalidAbilityAnswer, $"'{answer.Ability}' returns no '{value.Property}'.", value.Location);
        }
    }

    void ValidateReactionInvocation(ReactionTriggerSyntax trigger, InvokesSyntax invocation)
    {
        if (!invocation.IsAbility)
        {
            ValidateReactionBranches(invocation, null);
            return;
        }

        if (ValidateSite(invocation.Command, invocation.Mappings, invocation.Location) is not { } ability)
        {
            return;
        }

        if (ability.AnswersLater)
        {
            _context.Error(DiagnosticCodes.AnswersLaterInReaction, $"'{invocation.Command}' answers later; a reaction has no place to wait - invoke it from a workflow.", invocation.Location);
        }

        if (trigger.Code is not null || trigger.File is not null)
        {
            _context.Error(DiagnosticCodes.InvocationWithAttachedBody, $"A trigger that invokes '{invocation.Command}' cannot also carry an attached body.", invocation.Location);
        }

        ValidateReactionBranches(invocation, ability);
    }

    void ValidateReactionBranches(InvokesSyntax invocation, AbilitySyntax? ability)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var branch in invocation.Branches)
        {
            if (!seen.Add(branch.Selector))
            {
                _context.Error(DiagnosticCodes.DuplicateInvocationBranch, $"'{invocation.Command}' handles 'on {branch.Selector}' more than once.", branch.Location);
            }
            else if (InvocationBranchScope.IsOutcome(branch.Selector) && ability?.Outcomes.Any(outcome => outcome.Name == branch.Selector) != true)
            {
                _context.Error(DiagnosticCodes.UnknownInvocationOutcome, $"'{invocation.Command}' declares no outcome '{branch.Selector}'.", branch.Location);
            }
        }
    }

    void ValidateWorkflow(WorkflowSyntax workflow)
    {
        foreach (var node in workflow.Nodes)
        {
            switch (node.NodeKind)
            {
                case WorkflowNodeKind.Action when node.Command?.Contains('.', StringComparison.Ordinal) == true:
                    ValidateAction(node);
                    break;
                case WorkflowNodeKind.Approval when node.Via is not null:
                    ValidateApproval(node);
                    break;
                case WorkflowNodeKind.Compute:
                    ValidateCompute(node);
                    break;
            }
        }
    }

    void ValidateAction(WorkflowNodeSyntax node)
    {
        if (ValidateSite(node.Command!, node.Mappings, node.Location) is not { } ability)
        {
            return;
        }

        if (node.Attempts > 1 && AbilityEffectClasses.Effective(ability.EffectClass) == AbilityEffectClasses.Once)
        {
            _context.Warning(DiagnosticCodes.OnceAbilityRetried, $"'{node.Command}' is a 'once' ability invoked with {node.Attempts} attempts; a repeated attempt can repeat its effect.", node.Location);
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var edge in node.Edges)
        {
            if (seen.Add(edge.Outlet))
            {
                ValidateActionOutlet(node, edge, ability);
            }
        }
    }

    void ValidateActionOutlet(WorkflowNodeSyntax node, WorkflowEdgeSyntax edge, AbilitySyntax ability)
    {
        if (edge.Outlet == "expired")
        {
            if (!ability.AnswersLater || node.ExpiresAfter is null)
            {
                _context.Error(DiagnosticCodes.UnreachableInvocationOutlet, $"Outlet 'expired' of '{node.Name}' is never taken: '{node.Command}' must answer later and the action must say 'expires after'.", edge.Location);
            }
        }
        else if (InvocationBranchScope.IsOutcome(edge.Outlet) && !InvocationBranchScope.Is(edge.Outlet, "next") && !ability.Outcomes.Any(outcome => outcome.Name == edge.Outlet))
        {
            _context.Error(DiagnosticCodes.UnknownInvocationOutcome, $"'{node.Command}' declares no outcome '{edge.Outlet}'.", edge.Location);
        }
    }

    void ValidateApproval(WorkflowNodeSyntax node)
    {
        if (!_abilities.TryGetValue(node.Via!, out var ability))
        {
            _context.Error(DiagnosticCodes.UnknownInvocationTarget, $"Approval '{node.Name}' is asked via '{node.Via}', which is not a declared ability.", node.Location);
            return;
        }

        var outcomes = ability.Outcomes.Select(outcome => outcome.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!ability.AnswersLater || !outcomes.Contains("approved") || !outcomes.Contains("rejected"))
        {
            _context.Error(DiagnosticCodes.ApprovalViaAbilityLacksOutcomes, $"'{node.Via}' must answer later with the outcomes 'approved' and 'rejected' to be used for approval '{node.Name}'.", node.Location);
        }
    }

    void ValidateCompute(WorkflowNodeSyntax node)
    {
        if (!node.Returns.Any())
        {
            _context.Error(DiagnosticCodes.InvalidComputeDeclaration, $"Compute '{node.Name}' declares no 'returns'.", node.Location);
        }

        if (node.Code is null && node.File is null)
        {
            _context.Error(DiagnosticCodes.InvalidComputeDeclaration, $"Compute '{node.Name}' has no body: add a tagged fence or a file.", node.Location);
        }

        var outlets = node.Edges.Select(edge => edge.Outlet).Distinct(StringComparer.Ordinal).ToList();
        var single = outlets.Count == 1 && outlets[0] == "next";
        var named = outlets.Count >= 2 && outlets.TrueForAll(outlet => !AbilityOutcomes.ReservedOutlets.Contains(outlet));
        if (!single && !named)
        {
            _context.Error(DiagnosticCodes.InvalidComputeDeclaration, $"Compute '{node.Name}' has either one 'next' outlet or two or more author-named outlets; reserved outlet names are not allowed.", node.Location);
        }
    }

    AbilitySyntax? ValidateSite(string target, IEnumerable<PropertyMappingSyntax> mappings, SourceLocation location)
    {
        if (!_abilities.TryGetValue(target, out var ability))
        {
            if (target.Contains('.', StringComparison.Ordinal))
            {
                _context.Error(DiagnosticCodes.UnknownInvocationTarget, $"'{target}' is not a declared system ability.", location);
            }

            return null;
        }

        ValidateInputs(target, mappings, location, ability);
        return ability;
    }

    void ValidateInputs(string target, IEnumerable<PropertyMappingSyntax> mappings, SourceLocation location, AbilitySyntax ability)
    {
        var supplied = new HashSet<string>(StringComparer.Ordinal);
        var inputs = ability.Inputs.ToDictionary(input => input.Name, StringComparer.Ordinal);
        foreach (var mapping in mappings)
        {
            ValidateMapping(target, mapping, inputs, supplied);
        }

        foreach (var input in inputs.Values.Where(input => !input.Type.IsOptional && !supplied.Contains(input.Name)))
        {
            _context.Error(DiagnosticCodes.MissingAbilityInput, $"'{target}' needs input '{input.Name}'.", location);
        }
    }

    void ValidateMapping(string target, PropertyMappingSyntax mapping, Dictionary<string, PropertySyntax> inputs, HashSet<string> supplied)
    {
        if (!inputs.TryGetValue(mapping.Property, out var input))
        {
            _context.Error(DiagnosticCodes.UnknownAbilityInput, $"'{target}' declares no input '{mapping.Property}'.", mapping.Location);
        }
        else if (!supplied.Add(mapping.Property))
        {
            _context.Error(DiagnosticCodes.UnknownAbilityInput, $"Input '{mapping.Property}' of '{target}' is mapped more than once.", mapping.Location);
        }
        else if (!LiteralFits(mapping.Source, input.Type))
        {
            _context.Error(DiagnosticCodes.IncompatibleAbilityInputMapping, $"The value mapped to '{mapping.Property}' cannot be a {input.Type.Name}.", mapping.Location);
        }
    }
}
