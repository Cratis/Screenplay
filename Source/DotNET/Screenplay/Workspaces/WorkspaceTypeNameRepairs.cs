// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces;

internal static class WorkspaceTypeNameRepairs
{
    internal static bool Handles(string code) =>
        code == DiagnosticCodes.UnknownPrimitiveType || code == DiagnosticCodes.UnknownType || code == DiagnosticCodes.InvalidSemanticBinding;

    internal static bool CanRetain(ApplicationSyntax application, Diagnostic diagnostic) =>
        diagnostic.Code == DiagnosticCodes.UnknownPrimitiveType && application.Concepts.Any(concept =>
            concept.Location == diagnostic.Location && NameSuggestions.Suggest(concept.Type, PrimitiveNames.In(application)) is not null);

    internal static ImmutableArray<WorkspaceDiagnosticRepair> Find(WorkspaceSyntaxIndex index, WorkspaceRevision revision, Diagnostic diagnostic, bool verify)
    {
        if (!Handles(diagnostic.Code)) return [];

        var subjects = index.Entries.Where(entry => entry.Handle.Revision == revision && Owns(entry, diagnostic)).Take(2).ToArray();
        if (subjects.Length != 1) return [];

        var subject = subjects[0];
        var (replacement, changed) = Replacement(index, subject.Node);
        if (replacement is null || changed is null)
        {
            return [];
        }
        var repair = new WorkspaceDiagnosticRepair(diagnostic.Code, subject.Handle, [new ReplaceWorkspaceNode(subject.Handle, subject.Node, changed)])
        {
            Title = $"Use type '{replacement}'"
        };
        return WorkspaceRepairVerification.Discover(index, repair, verify);
    }

    internal static bool Owns(WorkspaceSyntaxEntry entry, Diagnostic diagnostic) => diagnostic.Code == DiagnosticCodes.UnknownPrimitiveType
        ? entry.Node is ConceptSyntax && entry.Location == diagnostic.Location
        : Handles(diagnostic.Code) && entry.Node is PropertySyntax property &&
          (entry.Location == diagnostic.Location || property.Type.Location == diagnostic.Location);

    static (string?, SyntaxNode?) Replacement(WorkspaceSyntaxIndex index, SyntaxNode node) => node switch
    {
        ConceptSyntax concept when NameSuggestions.Suggest(concept.Type, Primitives(index)) is { } primitive =>
            (primitive, concept with { Type = primitive }),
        PropertySyntax property when NameSuggestions.Suggest(property.Type.Name, TypeNames(index)) is { } type =>
            (type, property with { Type = property.Type with { Name = type } }),
        _ => (null, null)
    };

    static IEnumerable<string> Primitives(WorkspaceSyntaxIndex index) =>
        PrimitiveNames.Claims(index.Entries.Select(entry => entry.Node)) ? PrimitiveNames.Reserved : ConceptSyntax.PrimitiveTypes;

    static IEnumerable<string> TypeNames(WorkspaceSyntaxIndex index) => ConceptSyntax.PrimitiveTypes.Concat(
        index.Entries.Select(entry => entry.Node).OfType<ApplicationSyntax>().SelectMany(application =>
            application.Concepts.Select(concept => concept.Name)
                .Concat((application.Types ?? []).Select(type => type.Name))
                .Concat(application.Imports.Select(import => import.Name))));
}
