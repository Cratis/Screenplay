// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces;

/// <summary>
/// Defines the bounded changes <see cref="WorkspaceAuthoringFormatting.PreserveTrivia"/> can patch in place.
/// </summary>
enum WorkspaceTriviaChangeKind
{
    /// <summary>
    /// One identifier-valued member changes, patched through its proven identifier span.
    /// </summary>
    Identifier = 0,

    /// <summary>
    /// One literal's value changes, patched through the literal's parser-owned raw span.
    /// </summary>
    LiteralValue = 1,

    /// <summary>
    /// One property mapping's source expression changes, patched through the mapping's parser-owned source span.
    /// </summary>
    MappingSource = 2,

    /// <summary>
    /// One property mapping changes its target property, patched from the mapping start to the end of its source.
    /// </summary>
    Mapping = 3,

    /// <summary>
    /// An event identity pin is inserted or removed without reprinting the declaration.
    /// </summary>
    EventPin = 4,

    /// <summary>
    /// One decoded implementation hint changes within its original quoted source token.
    /// </summary>
    ImplementationHint = 5
}

/// <summary>
/// Represents one bounded change between an original and an intended typed AST.
/// </summary>
/// <param name="Path">The JSON pointer of the changed member or node.</param>
/// <param name="Kind">The <see cref="WorkspaceTriviaChangeKind"/>.</param>
/// <param name="Before">The original identifier text, for <see cref="WorkspaceTriviaChangeKind.Identifier"/> changes.</param>
/// <param name="After">The intended identifier text, for <see cref="WorkspaceTriviaChangeKind.Identifier"/> changes.</param>
sealed record WorkspaceTriviaChange(string Path, WorkspaceTriviaChangeKind Kind, string? Before = null, string? After = null);

/// <summary>
/// Finds the bounded changes between an original and an intended typed AST, rejecting any other structural change.
/// </summary>
/// <param name="entries">The original occurrences, carrying parser-owned source spans.</param>
sealed class WorkspaceTriviaChanges(IEnumerable<WorkspaceSyntaxEntry> entries)
{
    readonly Dictionary<string, SyntaxNode> _spanned = entries
        .Where(entry => entry.Node is LiteralExpressionSyntax { RawLocation: not null, RawLength: not null } or
            PropertyMappingSyntax { SourceLocation: not null, SourceLength: not null } or EventSyntax or ImplementationHintSyntax)
        .ToDictionary(entry => entry.Handle.Path, entry => entry.Node, StringComparer.Ordinal);

    /// <summary>
    /// Finds every bounded change.
    /// </summary>
    /// <param name="before">The original typed JSON.</param>
    /// <param name="after">The intended typed JSON.</param>
    /// <returns>The changes, in document traversal order.</returns>
    /// <exception cref="InvalidWorkspaceAuthoring">A change is structural and cannot be patched in place.</exception>
    internal IReadOnlyList<WorkspaceTriviaChange> Find(JsonNode? before, JsonNode? after)
    {
        var changes = new List<WorkspaceTriviaChange>();
        Differences(before, after, string.Empty, changes);
        return changes;
    }

    static bool HaveSameMembers(JsonObject before, JsonObject after) =>
        before.Count == after.Count && before.All(pair => after.ContainsKey(pair.Key));

    static bool EqualExcept(JsonObject before, JsonObject after, Func<string, bool> ignored) =>
        before.Count == after.Count && before.All(pair => after.ContainsKey(pair.Key) && (ignored(pair.Key) || JsonNode.DeepEquals(pair.Value, after[pair.Key])));

    static WorkspaceTriviaChange? IdentifierChange(JsonValue before, JsonValue after, string path) =>
        before.TryGetValue<string>(out var oldText) && after.TryGetValue<string>(out var newText)
            ? new(path, WorkspaceTriviaChangeKind.Identifier, oldText, newText)
            : null;

    void Differences(JsonNode? before, JsonNode? after, string path, List<WorkspaceTriviaChange> changes)
    {
        if (JsonNode.DeepEquals(before, after))
        {
            return;
        }

        if (Atomic(before, after, path) is { } atomic)
        {
            changes.Add(atomic);
            return;
        }

        switch (before, after)
        {
            case (JsonObject oldObject, JsonObject newObject) when HaveSameMembers(oldObject, newObject):
                ObjectDifferences(oldObject, newObject, path, changes);
                return;
            case (JsonArray oldArray, JsonArray newArray) when oldArray.Count == newArray.Count:
                ArrayDifferences(oldArray, newArray, path, changes);
                return;
            case (JsonValue oldValue, JsonValue newValue) when IdentifierChange(oldValue, newValue, path) is { } identifier:
                changes.Add(identifier);
                return;
            default:
                throw new InvalidWorkspaceAuthoring($"PreserveTrivia supports bounded identifier, literal value and property mapping changes, not structural change at '{path}'. Choose explicit CanonicalizeTouchedDocuments.");
        }
    }

    void ObjectDifferences(JsonObject before, JsonObject after, string path, List<WorkspaceTriviaChange> changes)
    {
        foreach (var pair in before)
        {
            Differences(pair.Value, after[pair.Key], $"{path}/{pair.Key}", changes);
        }
    }

    void ArrayDifferences(JsonArray before, JsonArray after, string path, List<WorkspaceTriviaChange> changes)
    {
        for (var index = 0; index < before.Count; index++)
        {
            Differences(before[index], after[index], $"{path}/{index}", changes);
        }
    }

    WorkspaceTriviaChange? Atomic(JsonNode? before, JsonNode? after, string path) => AtomicMember(path) ?? AtomicMapping(before, after, path);

    WorkspaceTriviaChange? AtomicMember(string path)
    {
        var separator = path.LastIndexOf('/');
        if (separator < 0)
        {
            return null;
        }

        var parent = path[..separator];
        return (path[(separator + 1)..], _spanned.GetValueOrDefault(parent)) switch
        {
            ("text", ImplementationHintSyntax) => new(parent, WorkspaceTriviaChangeKind.ImplementationHint),
            ("id", EventSyntax) => new(parent, WorkspaceTriviaChangeKind.EventPin),
            ("value", LiteralExpressionSyntax) => new(parent, WorkspaceTriviaChangeKind.LiteralValue),
            _ => null
        };
    }

    WorkspaceTriviaChange? AtomicMapping(JsonNode? before, JsonNode? after, string path)
    {
        if (_spanned.GetValueOrDefault(path) is not PropertyMappingSyntax || before is not JsonObject oldMapping || after is not JsonObject newMapping)
        {
            return null;
        }

        if (!EqualExcept(oldMapping, newMapping, static member => member == "property" || member == "source"))
        {
            return null;
        }

        if (!JsonNode.DeepEquals(oldMapping["property"], newMapping["property"]))
        {
            return new(path, WorkspaceTriviaChangeKind.Mapping);
        }

        // Only the source differs: a literal whose value alone changes keeps its own narrower value patch.
        return IsLiteralValueOnly(path, oldMapping["source"], newMapping["source"])
            ? null
            : new(path, WorkspaceTriviaChangeKind.MappingSource);
    }

    bool IsLiteralValueOnly(string path, JsonNode? before, JsonNode? after) =>
        _spanned.ContainsKey($"{path}/source") && before is JsonObject oldSource && after is JsonObject newSource &&
        EqualExcept(oldSource, newSource, static member => member == "value");
}
