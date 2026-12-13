// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces;

internal static partial class WorkspaceProductionRepairs
{
    internal static int TransactionCount(ScreenplayWorkspace workspace) => WorkspaceRepairVerification.TransactionCount(workspace);

    internal static ImmutableArray<WorkspaceDiagnosticRepair> Find(WorkspaceSyntaxIndex index, WorkspaceRevision revision, Diagnostic diagnostic, bool verifyRepair)
    {
        if (FindSubject(index, revision, diagnostic.Location) is not { } match) return [];
        var (subject, command, slice) = match;
        var produces = (ProducesSyntax)subject.Node;
        if (!index.Productions.IsEventProduction(produces, (SliceSyntax)slice.Node)) return [];

        var repair = diagnostic.Code == DiagnosticCodes.OmittedProductionDestination
            ? RouteToIdentifier(diagnostic.Code, subject, command)
            : DeclareEvent(index, diagnostic.Code, match);
        return repair is null ? [] : WorkspaceRepairVerification.Discover(index, repair, verifyRepair);
    }

    static (WorkspaceSyntaxEntry Subject, CommandSyntax Command, WorkspaceSyntaxEntry Slice)? FindSubject(
        WorkspaceSyntaxIndex index, WorkspaceRevision revision, SourceLocation location)
    {
        var subjects = index.Entries.Where(entry => entry.Handle.Revision == revision && entry.Node is ProducesSyntax && entry.Location == location).ToArray();
        if (subjects.Length != 1) return null;
        if (index.Find(subjects[0].Parent!) is not { Node: CommandSyntax command } commandEntry) return null;
        if (index.Find(commandEntry.Parent!) is not { Node: SliceSyntax } slice) return null;
        return (subjects[0], command, slice);
    }

    static WorkspaceDiagnosticRepair? RouteToIdentifier(string code, WorkspaceSyntaxEntry subject, CommandSyntax command)
    {
        var produces = (ProducesSyntax)subject.Node;
        var identifiers = command.Properties.Where(property => property.IsIdentifier && !property.Type.IsOptional && !property.Type.IsCollection).ToArray();
        if (produces.When is not null || produces.For is not null || identifiers.Length != 1) return null;

        return new(code, subject.Handle, [new ReplaceWorkspaceNode(subject.Handle, produces, produces with { For = new PathExpressionSyntax(identifiers[0].Name, produces.Location) })])
        {
            Title = $"Change routing to command identifier '{identifiers[0].Name}'",
            CanFixAll = false
        };
    }
}
