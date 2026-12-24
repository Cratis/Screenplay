// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Semantics.Serialization.given;

public static partial class canonical_serialization_golden_vectors
{
    public static byte[] EsmV88Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v88.json");

    public static ExecutableSemanticModel CreateSemanticModelV88()
    {
        const string source = """
            module Notebook
              feature Notes
                slice StateChange Taking
                  command TakeNote
                    noteId String identifier
                    kind String
                    text String optional
                    dueOn Date optional
                    labels String[] optional
                    produces when text != null
                      NoteTaken
                        for noteId
                        text = text
                    produces when text == null
                      NoteLeftBlank
                        for noteId
                    produces when kind == "task" and dueOn != null
                      NoteScheduled
                        for noteId
                        dueOn = dueOn
                    produces when labels != null and kind == "task"
                      NoteLabelled
                        for noteId
                        labels = labels
                    produces when text == null or kind == "draft"
                      NoteSetAside
                        for noteId
                  event NoteTaken
                    text String
                  event NoteLeftBlank
                  event NoteScheduled
                    dueOn Date
                  event NoteLabelled
                    labels String[]
                  event NoteSetAside
                  specification EverythingIsSupplied
                    when TakeNote
                      noteId = "n-1"
                      kind = "task"
                      text = "Call the supplier"
                      dueOn = "2026-12-24"
                      labels
                        item "phone"
                    then NoteTaken
                      text = "Call the supplier"
                    then NoteScheduled
                      dueOn = "2026-12-24"
                    then NoteLabelled
                      labels
                        item "phone"
                  specification EmptyValuesAreSupplied
                    when TakeNote
                      noteId = "n-2"
                      kind = "task"
                      text = ""
                      labels none
                    then NoteTaken
                      text = ""
                    then NoteLabelled
                      labels none
                  specification NothingOptionalIsSupplied
                    when TakeNote
                      noteId = "n-3"
                      kind = "task"
                    then NoteLeftBlank
                    then NoteSetAside
            """;
        var workspace = ScreenplayWorkspace.Create("Notebook",
            [WorkspaceDocument.Create("model", PortablePlayPath.Parse("model.play"), Encoding.UTF8.GetBytes(source))],
            SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Notebook")));
        return workspace.Compilation.Value?.Model ?? throw new InvalidSemanticContract("The presence test golden did not bind.");
    }
}
