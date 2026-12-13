// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces;

static class WorkspacePropertyChoiceRepairs
{
    internal static ImmutableArray<WorkspaceDiagnosticRepair> Find(WorkspaceSyntaxIndex index, WorkspaceRevision revision, Diagnostic diagnostic, bool verifyRepair)
    {
        var choices = index.Entries.Where(entry => entry.Handle.Revision == revision && entry.Location == diagnostic.Location && entry.Node is PropertyChoiceSyntax).ToArray();
        if (choices is not [var choice] || MatchingBinding(index, choice) is not { } binding) return [];

        // Use the line being removed as the subject so each alternative can be selected and cached independently.
        return WorkspaceRepairVerification.Discover(index, Remove(diagnostic.Code, choice, "Remove the choice and keep the parameter binding"), verifyRepair)
            .AddRange(WorkspaceRepairVerification.Discover(index, Remove(diagnostic.Code, binding, "Remove the parameter binding and keep the choice"), verifyRepair));
    }

    internal static bool OwnsBinding(WorkspaceSyntaxEntry entry, Diagnostic diagnostic) =>
        (diagnostic.Code, entry.Node) is (DiagnosticCodes.ConflictingInputChoice, ScreenNavigationParameterSyntax) && entry.Location.Path == diagnostic.Location.Path;

    static WorkspaceSyntaxEntry? MatchingBinding(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry choice)
    {
        if (choice.Parent is not { } parent || index.Find(parent)?.Node is not ToolbarItemSyntax) return null;
        var property = ((PropertyChoiceSyntax)choice.Node).Property;
        var bindings = index.Entries.Where(entry => entry.Parent == parent && entry.Node is ScreenNavigationParameterSyntax parameter && parameter.Name == property).ToArray();
        return bindings is [var binding] ? binding : null;
    }

    static WorkspaceDiagnosticRepair Remove(string code, WorkspaceSyntaxEntry subject, string title) =>
        new(code, subject.Handle, [new RemoveWorkspaceNode(subject.Handle, subject.Node)]) { Title = title, CanFixAll = false };
}
