// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;

namespace Cratis.Screenplay.Workspaces;

sealed class WorkspacePropertyReaders(
    WorkspaceSyntaxIndex index,
    string? newName,
    Action<WorkspacePropertyMutation> apply,
    Action<WorkspaceNodeHandle> synchronizeArithmeticLeft)
{
    internal void Rewrite(WorkspaceSyntaxEntry occurrence, WorkspacePropertyLink link)
    {
        if (link.Reference.Role == "membership-root" && occurrence.Node is ComparisonConditionSyntax comparison)
        {
            apply(new(occurrence.Handle, "left", newName + comparison.Left[comparison.Left.IndexOf('.')..]));
            return;
        }

        var expressions = Expressions(occurrence, link).ToArray();
        if (expressions.Length > 0)
        {
            foreach (var expression in expressions) RewriteExpression(expression);
            return;
        }
        if (RewriteCollection(occurrence, link)) return;
        var member = ReaderMember(occurrence.Node) ?? throw new InvalidWorkspaceAuthoring($"UnsupportedPropertySpan: {occurrence.Kind} at {link.Reference.Location} cannot be rewritten safely.");
        apply(new(occurrence.Handle, member, RenamedPath(link.Reference.Name)));
    }

    static string? SourcePath(SyntaxNode node) => node switch
    {
        PathExpressionSyntax expression => expression.Path,
        ContextExpressionSyntax expression when expression.Path.StartsWith("command.", StringComparison.Ordinal) => expression.Path[8..],
        SourceItemExpressionSyntax expression => $"$.{expression.Path}",
        IdentityExpressionSyntax expression => $"$identity.{expression.Path}",
        _ => null
    };

    static string ExpressionPath(SyntaxNode node) => node switch
    {
        PathExpressionSyntax value => value.Path,
        ContextExpressionSyntax value => value.Path,
        SourceItemExpressionSyntax value => value.Path,
        IdentityExpressionSyntax value => value.Path,
        _ => string.Empty
    };

    static string? ReaderMember(SyntaxNode node) => node switch
    {
        ClockOffsetExpressionSyntax => "amountPath",
        ComparisonConditionSyntax => "left",
        ValidationRuleSyntax or PropertyResponseSourceSyntax or UniquePropertyConstraintSyntax => "property",
        QueryParameterSyntax => "name",
        CaptureSyntax => "key",
        _ => null
    };

    IEnumerable<WorkspaceSyntaxEntry> Expressions(WorkspaceSyntaxEntry occurrence, WorkspacePropertyLink link) => index.Entries.Where(entry => SourcePath(entry.Node) == link.Reference.Name &&
        (entry.Handle == occurrence.Handle || WorkspacePropertyPlan.Parents(entry, index).Any(parent => parent.Handle == occurrence.Handle)));

    void RewriteExpression(WorkspaceSyntaxEntry expression)
    {
        apply(new(expression.Handle, "path", RenamedPath(ExpressionPath(expression.Node))));
        var comparison = WorkspacePropertyPlan.Parents(expression, index)
            .FirstOrDefault(parent => parent.Node is ComparisonConditionSyntax { LeftExpression: ArithmeticExpressionSyntax });
        if (comparison is not null && expression.Handle.Path.StartsWith($"{comparison.Handle.Path}/leftExpression/", StringComparison.Ordinal))
        {
            synchronizeArithmeticLeft(comparison.Handle);
        }
    }

    bool RewriteCollection(WorkspaceSyntaxEntry occurrence, WorkspacePropertyLink link)
    {
        switch (occurrence.Node)
        {
            case QueryComputedFieldSyntax computed:
                if (computed.From == link.Reference.Name) apply(new(occurrence.Handle, "from", newName!));
                if (computed.To == link.Reference.Name) apply(new(occurrence.Handle, "to", newName!));
                return true;
            case CaptureWhenSyntax capture:
                RewriteNames(new(occurrence.Handle, "properties", capture.Properties, link.Reference.Name));
                return true;
            case IntervalConstraintSyntax interval:
                if (interval.Start == link.Reference.Name) apply(new(occurrence.Handle, "start", newName!));
                if (interval.End == link.Reference.Name) apply(new(occurrence.Handle, "end", newName!));
                if (interval.LengthProperty == link.Reference.Name) apply(new(occurrence.Handle, "lengthProperty", newName!));
                if (interval.Scope.Contains(link.Reference.Name)) RewriteNames(new(occurrence.Handle, "scope", interval.Scope, link.Reference.Name));
                return true;
            case UniquePropertyConstraintSyntax constraint when constraint.Property != link.Reference.Name:
                RewriteNames(new(occurrence.Handle, "additionalProperties", constraint.AdditionalProperties, link.Reference.Name));
                return true;
            default:
                return false;
        }
    }

    string RenamedPath(string path) => path[..(path.LastIndexOf('.') + 1)] + newName;

    void RewriteNames(NameCollection collection)
    {
        foreach (var (_, ordinal) in collection.Names.Select((name, ordinal) => (name, ordinal)).Where(value => value.name == collection.Expected))
        {
            apply(new(collection.Target, $"{collection.Member}/{ordinal}", newName!));
        }
    }

    sealed record NameCollection(WorkspaceNodeHandle Target, string Member, IEnumerable<string> Names, string Expected);
}

internal sealed record WorkspacePropertyMutation(WorkspaceNodeHandle Target, string Member, string Value);
