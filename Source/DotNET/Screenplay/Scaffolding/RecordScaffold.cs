// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Cratis.Screenplay.Scaffolding;

/// <summary>
/// Writes the standard slices for a record: add, edit, remove, a list with its projection and queries, and a screen.
/// The text is plain Screenplay with fixed two-space indentation; Screenplay's own authoring transaction validates it
/// and assigns identities, so this only has to produce what the grammar accepts.
/// </summary>
public static partial class RecordScaffold
{
    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex WordBoundary { get; }

    /// <summary>
    /// Finds what stops a request from being written against a model.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="facts">The facts of the model.</param>
    /// <returns>The problems; empty when the request can be written.</returns>
    public static IReadOnlyList<string> Check(RecordScaffoldRequest request, RecordScaffoldFacts facts)
    {
        var problems = new List<string>();
        foreach (var property in request.Properties)
        {
            if (RecordScaffoldRequest.Primitives.Contains(property.Type, StringComparer.Ordinal)) continue;
            if (!facts.Concepts.TryGetValue(property.Type, out var primitive)) problems.Add($"Property '{property.Name}' has type '{property.Type}', which is neither a primitive ({string.Join(", ", RecordScaffoldRequest.Primitives)}) nor a concept in the model.");
            else if (primitive.Length == 0) problems.Add($"Concept '{property.Type}' has validation rules or members the scaffold cannot sample; use its primitive type and add the concept by hand.");
        }

        foreach (var reference in request.References)
        {
            if (!facts.References.ContainsKey(reference)) problems.Add($"Reference '{reference}' needs an existing record with a key, an observable or list query and a read model named {reference}; scaffold it first.");
        }

        foreach (var (kind, name) in DeclaredNames(request))
        {
            if (facts.Names.TryGetValue(kind, out var existing) && existing.Contains(name)) problems.Add($"A {kind} named '{name}' already exists.");
        }

        return problems;
    }

    /// <summary>
    /// Writes the source for a request.
    /// </summary>
    /// <param name="request">The request, already checked.</param>
    /// <param name="facts">The facts of the model.</param>
    /// <param name="newRoot">Whether the source starts a new model and so declares the application-wide defaults.</param>
    /// <returns>The source and the declarations in it.</returns>
    public static RecordScaffoldSource Build(RecordScaffoldRequest request, RecordScaffoldFacts facts, bool newRoot)
    {
        var writer = new Writer(request, facts);
        return writer.Write(newRoot);
    }

    /// <summary>
    /// Resolves the relative path that will receive the scaffold.
    /// </summary>
    /// <param name="into">An explicit target, or <see langword="null"/> to use the default.</param>
    /// <param name="plural">The plural record name used to name a new document in an existing model.</param>
    /// <param name="hasModel">Whether the workspace already contains source documents.</param>
    /// <param name="path">The normalized relative path when valid.</param>
    /// <param name="error">The refusal message when the target is invalid.</param>
    /// <returns><see langword="true"/> when the target is valid.</returns>
    public static bool TargetPath(string? into, string plural, bool hasModel, out string path, out string error)
    {
        var file = into ?? (hasModel ? $"{plural}.play" : "application.play");
        var normalized = file.Replace('\\', '/');
        if (Path.IsPathRooted(file) || !normalized.EndsWith(".play", StringComparison.Ordinal) || normalized.Split('/').Any(segment => !IsRelativeSegment(segment)))
        {
            path = string.Empty;
            error = $"--into '{file}' must be a .play file inside the model folder.";
            return false;
        }

        path = normalized;
        error = string.Empty;
        return true;
    }

    /// <summary>
    /// Appends scaffolded declarations to an existing document, separating them with a blank line.
    /// </summary>
    /// <param name="existing">The current source.</param>
    /// <param name="scaffold">The source being appended.</param>
    /// <returns>The complete document source.</returns>
    public static string Append(string existing, string scaffold) => $"{existing}{(existing.EndsWith('\n') ? string.Empty : "\n")}\n{scaffold}";

    static bool IsRelativeSegment(string segment) =>
        segment.Length > 0 && !string.Equals(segment, ".", StringComparison.Ordinal) && !string.Equals(segment, "..", StringComparison.Ordinal);

    static IEnumerable<(string Kind, string Name)> DeclaredNames(RecordScaffoldRequest request)
    {
        var name = request.Name;
        yield return ("concept", $"{name}Id");
        yield return ("module", request.Module);
        yield return ("readmodel", name);
        yield return ("query", $"All{request.Plural}");
        yield return ("query", $"{name}ById");
        if (request.Search.Count > 0) yield return ("query", $"Search{request.Plural}");
        foreach (var slice in request.Slices.Where(slice => string.Equals(slice, "add", StringComparison.Ordinal) || string.Equals(slice, "edit", StringComparison.Ordinal) || string.Equals(slice, "remove", StringComparison.Ordinal)))
        {
            var verb = Verb(slice);
            yield return ("slice", $"{verb}{name}");
            yield return ("command", $"{verb}{name}");
            yield return ("event", $"{name}{Past(slice)}");
        }

        yield return ("slice", request.Plural);
        if (request.Slices.Contains("screen")) yield return ("screen", request.Plural);
        if (request.Slices.Contains("edit")) yield return ("form", $"Edit{name}Form");
        if (request.References.Count > 0) yield return ("form", $"Add{name}Form");
    }

    static string Verb(string slice) => slice switch { "add" => "Add", "edit" => "Edit", _ => "Remove" };

    static string Past(string slice) => slice switch { "add" => "Added", "edit" => "Edited", _ => "Removed" };

    static string Words(string name) => WordBoundary.Replace(name, " ").ToLowerInvariant();

    static string Sentence(string name) => Capital(Words(name));

    static string Capital(string text) => text.Length == 0 ? text : $"{char.ToUpperInvariant(text[0])}{text[1..]}";
}
