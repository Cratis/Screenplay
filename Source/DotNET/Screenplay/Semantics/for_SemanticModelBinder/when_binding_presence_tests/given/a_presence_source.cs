// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_presence_tests.given;

// A command with optional input, whose production condition can test whether 'note' was supplied.
internal static class a_presence_source
{
    internal static string Create(string condition = "note != null", string type = "String", string target = "String", string destination = "id", string requirement = "status != \"\"") =>
        $$"""
        concept NoteText : String
        concept NoteKind : Enum
          plain
          urgent
        type Detail
          code String
        module Billing
          feature Invoices
            slice StateChange AddingNotes
              command AddNote
                id String identifier
                status String
                other String optional
                detail Detail optional
                note {{type}} optional
                validate
                  require {{requirement}}
                produces when {{condition}}
                  NoteAdded
                    for {{destination}}
                    note = note
              event NoteAdded
                note {{target}}
        """;

    internal static ExecutableSemanticModel Compile(string source)
    {
        const string key = "application-document";
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Billing"));
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument(key), key, "application.play", source);
        var result = new SemanticModelBinder(2026).Bind("Billing", new ScreenplayCompiler().Parse(source).Value!, SemanticDocumentSet.Create([document], catalog));
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Select(diagnostic => $"{diagnostic.Code} {diagnostic.Location.Line}: {diagnostic.Message}")));
        return result.Value!.Model;
    }

    internal static SemanticCommand Command(ExecutableSemanticModel model) =>
        model.Application.Modules.SelectMany(module => module.Features).SelectMany(feature => feature.Slices).SelectMany(slice => slice.Commands).Single(command => command.Name == "AddNote");

    internal static SemanticId Property(SemanticCommand command, string name) => command.Properties.Single(property => property.Name == name).Id;
}
