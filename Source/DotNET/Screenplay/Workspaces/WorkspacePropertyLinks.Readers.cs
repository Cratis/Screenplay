// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Indexing;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Screenplay.Workspaces;

internal sealed partial class WorkspacePropertyLinks
{
    static string? BindingPath(SyntaxNode node) => node switch
    {
        ScreenColumnSyntax column => column.Property,
        ScreenFieldSyntax field => field.Property,
        FormFieldSyntax field => field.Property,
        FormColumnSyntax column => column.Property,
        FormFieldPlacementSyntax placement => placement.Field,
        UiBindingSyntax { BindingKind: UiBindingKind.DataContext or UiBindingKind.QueryResult } binding => binding.Path,
        _ => null
    };

    static bool IncompleteBinding(AuthoredDeclaration[] owners, string path, string? from, AuthoredDeclaration[] sources) =>
        owners.Length != 1 || path.Contains('.') || (from is not null && sources.Length != 1);

    void IndexReaders()
    {
        foreach (var entry in _entries)
        {
            var path = ConditionPath(entry);
            if (path is not null)
            {
                var membershipRoot = entry.Node is ComparisonConditionSyntax { Operator: ComparisonOperator.Contains, LeftExpression: null } &&
                    path.Split('.') is [_, _] && Parents(entry).Any(parent => parent.Node is QueryParameterSyntax { Matching: not null });
                if (membershipRoot)
                {
                    var root = path.Split('.')[0];
                    Add(entry, "membership-root", new(root, SourceMembers(entry, root)));
                }
                else
                {
                    Add(entry, "condition", new(path, SourceMembers(entry, path), Incomplete: NestedSource(entry, path)));
                }
            }
            IndexComputedOperands(entry);
            IndexTypedReader(entry);
            IndexBinding(entry);
            IndexPicker(entry);
            IndexInvokedChoice(entry);
            IndexOpaque(entry);
        }
    }

    // A computed field reads its two operands as Date properties; the keyword `today` is not a property.
    void IndexComputedOperands(WorkspaceSyntaxEntry entry)
    {
        if (entry.Node is not QueryComputedFieldSyntax computed) return;
        foreach (var operand in new[] { computed.From, computed.To }.Distinct().Where(operand => operand != "today"))
        {
            Add(entry, "condition", new(operand, SourceMembers(entry, operand)));
        }
    }

    string? ConditionPath(WorkspaceSyntaxEntry entry) => entry.Node switch
    {
        ClockOffsetExpressionSyntax offset => offset.AmountPath,
        ComparisonConditionSyntax { LeftExpression: ArithmeticExpressionSyntax } => null,
        ComparisonConditionSyntax condition => condition.Left,
        ValidationRuleSyntax validation => validation.Property,
        PathExpressionSyntax when Parents(entry).Any(parent => parent.Node is QueryParameterSyntax { Matching: not null } or QueryToneCaseSyntax or QueryRowFilterSyntax) => null,
        PathExpressionSyntax expression when Parents(entry).Any(parent => parent.Node is ConditionSyntax or PolicyConditionSyntax) => expression.Path,
        _ => null
    };

    void IndexBinding(WorkspaceSyntaxEntry entry)
    {
        var path = BindingPath(entry.Node);
        if (string.IsNullOrEmpty(path)) return;
        var ancestors = Parents(entry).ToArray();
        var form = ancestors.Select(parent => parent.Node).OfType<FormSyntax>().FirstOrDefault();
        if (entry.Node is UiBindingSyntax && ancestors.FirstOrDefault()?.Node is ScreenTitleSyntax)
        {
            IndexTitleBinding(entry, ancestors, path);
            return;
        }

        var owners = form is not null ? Resolve(form.For, ["Command"], entry) : BindingOwners(entry, ancestors);
        var targets = Members(owners, path);
        var from = (entry.Node as FormFieldSyntax)?.From;
        var sources = BindingSources(entry, form, from);
        Add(entry, "screen-binding", new(path, targets, sources is [var source] ? source : null, IncompleteBinding(owners, path, from, sources)));
        if (from is not null)
        {
            Add(entry, "screen-binding", new(from, sources, targets is [var target] ? target : null, targets.Length != 1 || from.Contains('.')));
        }
    }

    void IndexTitleBinding(WorkspaceSyntaxEntry entry, WorkspaceSyntaxEntry[] ancestors, string path)
    {
        var screen = ancestors.Select(parent => parent.Node).OfType<ScreenSyntax>().FirstOrDefault();
        if (screen is null || ScreenTitleBinding.Sources(screen, path) is not [var source]) return;
        var owners = Resolve(source.Type.Name, ["ReadModel"], entry);
        var property = ScreenTitleBinding.Property(source, path);
        Add(entry, "screen-binding", new(property, Members(owners, property), Incomplete: IncompleteBinding(owners, property, null, [])));
    }

    // A picker shows a property of the rows its query returns: 'choose from query <Query> show <property>'.
    void IndexPicker(WorkspaceSyntaxEntry entry)
    {
        if (entry.Node is not FormFieldChoicesSyntax choices || string.IsNullOrEmpty(choices.Show)) return;
        var view = QueryView(choices.Query, entry);
        Add(entry, "screen-binding", new(choices.Show, Members(view, choices.Show), Incomplete: view.Length != 1 || choices.Show.Contains('.')));
    }

    void IndexInvokedChoice(WorkspaceSyntaxEntry entry)
    {
        if (entry.Node is not PropertyChoiceSyntax choice) return;
        var view = QueryView(choice.Query, entry);
        Add(entry, "choice-display", new(choice.Show, Members(view, choice.Show), Incomplete: view.Length != 1 || choice.Show.Contains('.')));

        var commands = Parents(entry).FirstOrDefault()?.Node switch
        {
            ToolbarItemSyntax { Kind: ToolbarItemKind.Action } item => Resolve(item.Target, ["Command"], entry),
            ToolbarButtonSyntax { Slice: { } target } => ButtonCommands(target),
            _ => []
        };
        Add(entry, "choice-input", new(choice.Property, Members(commands, choice.Property), Incomplete: commands.Length != 1));
    }

    AuthoredDeclaration[] ButtonCommands(string target)
    {
        var suffix = target.Split('.');
        var slices = _index.Declarations.Where(declaration => declaration.Syntax is SliceSyntax &&
            declaration.Scope.Append(declaration.Name).TakeLast(suffix.Length).SequenceEqual(suffix, StringComparer.Ordinal)).ToArray();
        return slices is [{ Syntax: SliceSyntax { Type: SliceType.StateChange } } slice]
            ? [.. _index.Declarations.Where(declaration => declaration.Syntax is CommandSyntax && declaration.Scope.SequenceEqual(slice.Scope.Append(slice.Name)))]
            : [];
    }

    AuthoredDeclaration[] BindingSources(WorkspaceSyntaxEntry entry, FormSyntax? form, string? from) =>
        from is not null && form?.Populate is FormPopulateViaQuerySyntax query ? Members(QueryView(query.Query, entry), from) : [];

    AuthoredDeclaration[] BindingOwners(WorkspaceSyntaxEntry entry, WorkspaceSyntaxEntry[] ancestors)
    {
        if (entry.Node is UiBindingSyntax { BindingKind: UiBindingKind.QueryResult, Query: { } query }) return QueryView(query, entry);
        var target = ancestors.Select(parent => parent.Node).Select(node => node switch
        {
            ScreenTableSyntax table => table.Target,
            ScreenSummarySyntax summary => summary.Target,
            _ => null
        }).FirstOrDefault(name => name is not null);
        if (target is not null) return Resolve(target, ["ReadModel"], entry);
        var screen = ancestors.Select(parent => parent.Node).OfType<ScreenSyntax>().FirstOrDefault();
        var data = screen is null ? [] : _entries.Where(item => item.Node is ScreenDataSyntax && Parents(item).Any(parent => ReferenceEquals(parent.Node, screen)))
            .Select(item => (ScreenDataSyntax)item.Node).ToArray();
        return [.. data.SelectMany(source => Resolve(source.Type.Name, ["ReadModel"], entry)).Distinct()];
    }

    AuthoredDeclaration[] QueryView(string query, WorkspaceSyntaxEntry use) => Resolve(query, ["Query"], use) is [var declaration] && declaration.Syntax is QuerySyntax syntax
        ? ResolveAtOwner(syntax.ReturnType.Name, ["ReadModel"], declaration, use.Location) : [];

    void IndexOpaque(WorkspaceSyntaxEntry entry)
    {
        if (WorkspaceOpaqueText.Texts(entry.Node) is not { } texts) return;
        var owner = Owner(entry);
        if (owner is null) return;
        var context = ReaderContext(owner);
        var properties = context.SelectMany(declaration => _properties.GetValueOrDefault(declaration) ?? []).Distinct().ToArray();
        foreach (var group in properties.Where(property => NamesProperty(texts, property.Name)).GroupBy(property => property.Name))
        {
            Add(entry, "opaque", new(group.Key, [.. group]));
        }
    }
}
