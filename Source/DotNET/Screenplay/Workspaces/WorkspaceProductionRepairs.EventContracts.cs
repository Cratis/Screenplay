// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;

namespace Cratis.Screenplay.Workspaces;

internal static partial class WorkspaceProductionRepairs
{
    static WorkspaceDiagnosticRepair? DeclareEvent(
        WorkspaceSyntaxIndex index, string code, (WorkspaceSyntaxEntry Subject, CommandSyntax Command, WorkspaceSyntaxEntry Slice) match)
    {
        var (subject, command, slice) = match;
        var produces = (ProducesSyntax)subject.Node;
        if (!CanInferContract(index, produces)) return null;
        var properties = Infer(index, command, produces);
        if (properties is null) return null;

        var producers = index.Entries.Where(entry => entry.Node is ProducesSyntax production && production.Event == produces.Event);
        if (!producers.All(other => AgreesWithContract(index, subject.Handle.Document, other, properties))) return null;

        return new(code, subject.Handle, [new AddWorkspaceNode(slice.Handle, slice.Node, "events", new EventSyntax(produces.Event, properties, produces.Location))]);
    }

    // Compilation includes partial ASTs, but editable entries do not. Never infer a contract
    // while another document's declarations or producers might be hidden by parser errors.
    // Declared/imported contracts cannot produce PLAY0166: names resolve application-wide.
    static bool CanInferContract(WorkspaceSyntaxIndex index, ProducesSyntax produces) =>
        !index.Diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error) &&
        !index.Entries.Any(entry => entry.Node is CaptureAppendSyntax append && append.Event == produces.Event);

    static bool AgreesWithContract(WorkspaceSyntaxIndex index, DocumentId document, WorkspaceSyntaxEntry other, PropertySyntax[] properties)
    {
        if (other.Handle.Document != document || index.Find(other.Parent!)?.Node is not CommandSyntax producer) return false;
        return Infer(index, producer, (ProducesSyntax)other.Node) is { } inferred && SameShape(properties, inferred);
    }

    static bool SameShape(PropertySyntax[] left, PropertySyntax[] right) => left.Length == right.Length && left.All(property =>
        right.Any(other => other.Name == property.Name && other.Type.Name == property.Type.Name &&
            other.Type.IsCollection == property.Type.IsCollection && other.Type.IsOptional == property.Type.IsOptional));
}
