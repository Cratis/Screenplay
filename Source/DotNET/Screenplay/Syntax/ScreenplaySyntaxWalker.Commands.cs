// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Traversal of commands - their properties, authorization, validation, concurrency and what they produce.
/// </summary>
public abstract partial class ScreenplaySyntaxWalker
{
    /// <summary>
    /// Visits a <see cref="CommandSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="CommandSyntax"/> to visit.</param>
    public virtual void VisitCommand(CommandSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var gate in syntax.Available) VisitAvailable(gate);

        foreach (var property in syntax.Properties)
        {
            VisitProperty(property);
        }

        foreach (var reads in syntax.Reads ?? [])
        {
            VisitReads(reads);
        }

        if (syntax.Authorize is not null)
        {
            VisitAuthorize(syntax.Authorize);
        }

        if (syntax.Approve is not null) VisitApprove(syntax.Approve);
        if (syntax.Stream is not null) VisitCommandStream(syntax.Stream);
        if (syntax.Calendar is not null) VisitCommandCalendar(syntax.Calendar);
        foreach (var candidate in syntax.StreamCandidates) VisitCommandStream(candidate);

        if (syntax.Concurrency is not null)
        {
            VisitConcurrency(syntax.Concurrency);
        }

        foreach (var validation in syntax.Validations)
        {
            VisitValidate(validation);
        }

        foreach (var produces in syntax.Produces)
        {
            VisitProduces(produces);
        }

        if (syntax.Handler is not null)
        {
            VisitHandler(syntax.Handler);
        }

        if (syntax.Response is not null)
        {
            VisitCommandResponse(syntax.Response);
        }
    }

    /// <summary>
    /// Visits a <see cref="ConcurrencySyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="ConcurrencySyntax"/> to visit.</param>
    public virtual void VisitConcurrency(ConcurrencySyntax syntax) => VisitNode(syntax);

    /// <summary>Visits an <see cref="ApproveSyntax"/> node.</summary>
    /// <param name="syntax">The approval clause to visit.</param>
    public virtual void VisitApprove(ApproveSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="ReadsSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="ReadsSyntax"/> to visit.</param>
    public virtual void VisitReads(ReadsSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var part in syntax.ByParts)
        {
            VisitPropertyMapping(part);
        }
        if (syntax.Stream is not null) VisitCommandStream(syntax.Stream);
    }

    /// <summary>
    /// Visits an <see cref="AuthorizeSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="AuthorizeSyntax"/> to visit.</param>
    public virtual void VisitAuthorize(AuthorizeSyntax syntax)
    {
        VisitNode(syntax);
        if (!syntax.References().Any(reference => reference.Mappings is not null))
        {
            foreach (var mapping in syntax.Mappings ?? []) VisitNode(mapping);
        }

        VisitPolicyRequirement(syntax.Requirement);
    }

    /// <summary>
    /// Visits a <see cref="PolicyRequirementSyntax"/> node by dispatching to the method for its kind.
    /// </summary>
    /// <param name="syntax">The <see cref="PolicyRequirementSyntax"/> to visit.</param>
    public virtual void VisitPolicyRequirement(PolicyRequirementSyntax syntax)
    {
        switch (syntax)
        {
            case PolicyReferenceSyntax reference:
                VisitPolicyReference(reference);
                break;
            case LogicalPolicyRequirementSyntax logical:
                VisitLogicalPolicyRequirement(logical);
                break;
            default:
                VisitNode(syntax);
                break;
        }
    }

    /// <summary>
    /// Visits a <see cref="LogicalPolicyRequirementSyntax"/> node and its operands.
    /// </summary>
    /// <param name="syntax">The <see cref="LogicalPolicyRequirementSyntax"/> to visit.</param>
    public virtual void VisitLogicalPolicyRequirement(LogicalPolicyRequirementSyntax syntax)
    {
        VisitNode(syntax);
        VisitPolicyRequirement(syntax.Left);
        VisitPolicyRequirement(syntax.Right);
    }

    /// <summary>
    /// Visits a <see cref="PolicyReferenceSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="PolicyReferenceSyntax"/> to visit.</param>
    public virtual void VisitPolicyReference(PolicyReferenceSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var mapping in syntax.Mappings ?? []) VisitNode(mapping);
    }

    /// <summary>
    /// Visits a <see cref="ValidateSyntax"/> node by dispatching to the method for its kind.
    /// </summary>
    /// <param name="syntax">The <see cref="ValidateSyntax"/> to visit.</param>
    /// <remarks>
    /// A validate kind this walker does not know is visited as a node and not descended into, so a kind
    /// added to the language later cannot break an existing walker.
    /// </remarks>
    public virtual void VisitValidate(ValidateSyntax syntax)
    {
        switch (syntax)
        {
            case DeclarativeValidateSyntax declarative:
                VisitDeclarativeValidate(declarative);
                break;
            case CodeValidateSyntax code:
                VisitCodeValidate(code);
                break;
            case FileValidateSyntax file:
                VisitFileValidate(file);
                break;
            default:
                VisitNode(syntax);
                break;
        }
    }

    /// <summary>
    /// Visits a <see cref="DeclarativeValidateSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="DeclarativeValidateSyntax"/> to visit.</param>
    public virtual void VisitDeclarativeValidate(DeclarativeValidateSyntax syntax)
    {
        VisitNode(syntax);

        foreach (var rule in syntax.Rules)
        {
            VisitValidationRule(rule);
        }

        foreach (var requirement in syntax.Requirements ?? [])
        {
            VisitRequirement(requirement);
        }
    }

    /// <summary>
    /// Visits a <see cref="RequirementSyntax"/> node and its condition.
    /// </summary>
    /// <param name="syntax">The <see cref="RequirementSyntax"/> to visit.</param>
    public virtual void VisitRequirement(RequirementSyntax syntax)
    {
        VisitNode(syntax);
        VisitCondition(syntax.Condition);
    }

    /// <summary>
    /// Visits a <see cref="CodeValidateSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="CodeValidateSyntax"/> to visit.</param>
    public virtual void VisitCodeValidate(CodeValidateSyntax syntax)
    {
        VisitNode(syntax);
        VisitCodeBlock(syntax.Code);
    }

    /// <summary>
    /// Visits a <see cref="FileValidateSyntax"/> node and its file reference.
    /// </summary>
    /// <param name="syntax">The <see cref="FileValidateSyntax"/> to visit.</param>
    public virtual void VisitFileValidate(FileValidateSyntax syntax)
    {
        VisitNode(syntax);
        VisitFileReference(syntax.File);
    }

    /// <summary>
    /// Visits a <see cref="ValidationRuleSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="ValidationRuleSyntax"/> to visit.</param>
    public virtual void VisitValidationRule(ValidationRuleSyntax syntax)
    {
        VisitNode(syntax);
        if (syntax.Implementation is not null) VisitImplementation(syntax.Implementation);

        if (syntax.Value is not null)
        {
            VisitExpression(syntax.Value);
        }

        if (syntax.File is not null)
        {
            VisitFileReference(syntax.File);
        }

        if (syntax.Code is not null)
        {
            VisitCodeBlock(syntax.Code);
        }
    }

    /// <summary>
    /// Visits a <see cref="ProducesSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="ProducesSyntax"/> to visit.</param>
    public virtual void VisitProduces(ProducesSyntax syntax)
    {
        VisitNode(syntax);
        if (syntax.Stream is not null) VisitCommandStream(syntax.Stream);

        if (syntax.InlineEvent is not null)
        {
            VisitEvent(syntax.InlineEvent);
        }

        if (syntax.InlineOperation is not null) VisitOperation(syntax.InlineOperation);

        if (syntax.When is not null)
        {
            VisitCondition(syntax.When);
        }

        foreach (var mapping in syntax.Mappings)
        {
            VisitPropertyMapping(mapping);
        }

        foreach (var tag in syntax.Tags ?? [])
        {
            VisitTag(tag);
        }

        if (syntax.For is not null)
        {
            VisitExpression(syntax.For);
        }
    }

    /// <summary>
    /// Visits an <see cref="InvokesSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="InvokesSyntax"/> to visit.</param>
    public virtual void VisitInvokes(InvokesSyntax syntax)
    {
        VisitNode(syntax);

        foreach (var mapping in syntax.Mappings)
        {
            VisitPropertyMapping(mapping);
        }

        foreach (var refusal in syntax.OnRefused) VisitInvocationRefusal(refusal);
        foreach (var branch in syntax.Branches) VisitInvocationBranch(branch);
    }

    /// <summary>
    /// Visits an invocation result branch and its event productions.
    /// </summary>
    /// <param name="syntax">The result branch.</param>
    public virtual void VisitInvocationBranch(InvocationBranchSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var produced in syntax.Produces) VisitProduces(produced);
    }

    /// <summary>
    /// Visits an invocation refusal branch and its event productions.
    /// </summary>
    /// <param name="syntax">The refusal branch.</param>
    public virtual void VisitInvocationRefusal(InvocationRefusalSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var produced in syntax.Produces) VisitProduces(produced);
    }

    /// <summary>
    /// Visits a <see cref="PropertyMappingSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="PropertyMappingSyntax"/> to visit.</param>
    public virtual void VisitPropertyMapping(PropertyMappingSyntax syntax)
    {
        VisitNode(syntax);
        VisitExpression(syntax.Source);
    }

    /// <summary>
    /// Visits a <see cref="HandlerSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="HandlerSyntax"/> to visit.</param>
    public virtual void VisitHandler(HandlerSyntax syntax)
    {
        VisitNode(syntax);
        if (syntax.PossibleEvents is not null) VisitPossibleEvents(syntax.PossibleEvents);
        if (syntax.Implementation is not null)
        {
            VisitImplementation(syntax.Implementation);
        }

        if (syntax.File is not null)
        {
            VisitFileReference(syntax.File);
        }

        if (syntax.Code is not null)
        {
            VisitCodeBlock(syntax.Code);
        }
    }

    /// <summary>Visits a handler's declared set of possible events.</summary>
    /// <param name="syntax">The set to visit.</param>
    public virtual void VisitPossibleEvents(PossibleEventsSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var entry in syntax.Events) VisitPossibleEvent(entry);
    }

    /// <summary>Visits a possible event and its route and tags.</summary>
    /// <param name="syntax">The entry to visit.</param>
    public virtual void VisitPossibleEvent(PossibleEventSyntax syntax)
    {
        VisitNode(syntax);
        if (syntax.Stream is not null) VisitCommandStream(syntax.Stream);
        foreach (var tag in syntax.Tags) VisitTag(tag);
    }

    /// <summary>
    /// Visits an implementation wrapper and its ordered hints.
    /// </summary>
    /// <param name="syntax">The wrapper to visit.</param>
    public virtual void VisitImplementation(ImplementationSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var hint in syntax.Hints) VisitImplementationHint(hint);
    }

    /// <summary>
    /// Visits one implementation hint.
    /// </summary>
    /// <param name="syntax">The hint to visit.</param>
    public virtual void VisitImplementationHint(ImplementationHintSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="ConditionSyntax"/> node by dispatching to the method for its kind.
    /// </summary>
    /// <param name="syntax">The <see cref="ConditionSyntax"/> to visit.</param>
    /// <remarks>
    /// A condition kind this walker does not know is visited as a node and not descended into, so a kind
    /// added to the language later cannot break an existing walker.
    /// </remarks>
    public virtual void VisitCondition(ConditionSyntax syntax)
    {
        switch (syntax)
        {
            case ComparisonConditionSyntax comparison:
                VisitComparisonCondition(comparison);
                break;
            case LogicalConditionSyntax logical:
                VisitLogicalCondition(logical);
                break;
            default:
                VisitNode(syntax);
                break;
        }
    }

    /// <summary>
    /// Visits a <see cref="CommandCalendarSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="CommandCalendarSyntax"/> to visit.</param>
    public virtual void VisitCommandCalendar(CommandCalendarSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="ComparisonConditionSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="ComparisonConditionSyntax"/> to visit.</param>
    public virtual void VisitComparisonCondition(ComparisonConditionSyntax syntax)
    {
        VisitNode(syntax);
        if (syntax.LeftExpression is not null) VisitExpression(syntax.LeftExpression);
        VisitExpression(syntax.Right);
    }

    /// <summary>
    /// Visits a <see cref="LogicalConditionSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="LogicalConditionSyntax"/> to visit.</param>
    public virtual void VisitLogicalCondition(LogicalConditionSyntax syntax)
    {
        VisitNode(syntax);
        VisitCondition(syntax.Left);
        VisitCondition(syntax.Right);
    }
}
