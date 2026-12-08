// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Files;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Scaffolding;

/// <summary>
/// The parts of a model that decide what a scaffold may write and how, read before anything is proposed.
/// </summary>
/// <param name="ReadsProtected">Whether commands read the state they change, which makes edit and remove refuse unknown identifiers.</param>
/// <param name="Concepts">The concepts of the model, keyed by name, each with the primitive it wraps; an empty value marks a concept the scaffold cannot sample.</param>
/// <param name="Names">The declared names of the model, by kind.</param>
/// <param name="References">The records a new record may point at, keyed by name.</param>
public sealed record RecordScaffoldFacts(
    bool ReadsProtected,
    IReadOnlyDictionary<string, string> Concepts,
    IReadOnlyDictionary<string, IReadOnlySet<string>> Names,
    IReadOnlyDictionary<string, RecordScaffoldReference> References)
{
    /// <summary>
    /// Gets facts for a folder with no model yet.
    /// </summary>
    public static RecordScaffoldFacts Empty { get; } = new(
        true,
        new Dictionary<string, string>(StringComparer.Ordinal),
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal),
        new Dictionary<string, RecordScaffoldReference>(StringComparer.Ordinal));

    /// <summary>
    /// Compiles workspace documents to find existing declarations, concepts and references.
    /// </summary>
    /// <param name="documents">The documents in the guarded workspace snapshot.</param>
    /// <returns>The facts of the model.</returns>
    /// <exception cref="RecordScaffoldRefused">The source does not compile.</exception>
    public static RecordScaffoldFacts Read(IEnumerable<WorkspaceDocument> documents)
    {
        var result = new PlayFileCompiler().CompileFolder(documents.Select(document => new PlayFileContent(document.Path.Value, document.Text))).Result;
        if (!result.Success || result.Value is null)
        {
            var errors = result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Take(3).Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}");
            throw new RecordScaffoldRefused($"The model does not compile, so nothing can be added to it. {string.Join(' ', errors)}".Trim());
        }

        var application = result.Value;
        var names = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        void Name(string kind, string name)
        {
            if (!names.TryGetValue(kind, out var set)) names[kind] = set = new HashSet<string>(StringComparer.Ordinal);
            set.Add(name);
        }

        var concepts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var concept in application.Concepts ?? [])
        {
            Name("concept", concept.Name);
            concepts[concept.Name] = concept.IsEnum || (concept.Validations?.Any() ?? false) ? string.Empty : concept.Type;
        }

        var readModels = new Dictionary<string, ReadModelSyntax>(StringComparer.Ordinal);
        var lists = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var module in application.Modules ?? [])
        {
            Name("module", module.Name);
            foreach (var form in module.Forms ?? []) Name("form", form.Name);
            foreach (var screen in module.Screens ?? []) Name("screen", screen.Name);
            foreach (var feature in module.Features ?? []) Visit(feature);
        }

        foreach (var screen in application.Screens ?? []) Name("screen", screen.Name);
        var references = readModels
            .Where(pair => lists.ContainsKey(pair.Key) && pair.Value.Properties.Any(property => property.IsKey))
            .ToDictionary(
                pair => pair.Key,
                pair => new RecordScaffoldReference(
                    pair.Value.Properties.First(property => property.IsKey).Type.Name,
                    lists[pair.Key],
                    pair.Value.Properties.Where(property => !property.IsKey && string.Equals(property.Type.Name, "String", StringComparison.Ordinal)).Select(property => property.Name).FirstOrDefault() ?? pair.Value.Properties.First(property => property.IsKey).Name),
                StringComparer.Ordinal);
        return new(application.CommandReadMode == CommandReadMode.Protected, concepts, names.ToDictionary(pair => pair.Key, pair => (IReadOnlySet<string>)pair.Value, StringComparer.Ordinal), references);

        void Visit(FeatureSyntax feature)
        {
            foreach (var child in feature.Features ?? []) Visit(child);
            foreach (var screen in feature.Screens ?? []) Name("screen", screen.Name);
            foreach (var slice in feature.Slices ?? [])
            {
                Name("slice", slice.Name);
                foreach (var command in slice.Commands ?? []) Name("command", command.Name);
                foreach (var @event in slice.Events ?? []) Name("event", @event.Name);
                foreach (var readModel in slice.ReadModels ?? [])
                {
                    Name("readmodel", readModel.Name);
                    readModels[readModel.Name] = readModel;
                }

                foreach (var screen in slice.Screens ?? []) Name("screen", screen.Name);
                foreach (var query in slice.Queries ?? [])
                {
                    Name("query", query.Name);
                    if (query.ReturnType.IsCollection && query.By is null) lists.TryAdd(query.ReturnType.Name, query.Name);
                }
            }
        }
    }
}
