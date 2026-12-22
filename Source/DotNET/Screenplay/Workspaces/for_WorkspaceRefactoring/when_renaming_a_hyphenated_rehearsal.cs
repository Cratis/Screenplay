// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_a_hyphenated_rehearsal : given.a_refactoring_workspace
{
    const string Source = """
        rehearsal Dry-Run
          description "Against partners' test systems"
        rehearsal Demo-Day
        system PartnerApi
          setting baseUrl = "https://api.partner.com"
          setting baseUrl in dry-run = "https://sandbox.partner.com"
          setting baseUrl in demo-day = "https://demo.partner.com"
        module M
          feature F
            slice StateChange S
              command C
                produces E
              event E
        """;
    [Theory]
    [InlineData("Load-Test")]
    [InlineData("DRY-RUN")]
    void should_rename_the_declaration_and_every_setting_in_it(string newName)
    {
        var workspace = ScreenplayWorkspace.Create("Records", [Document("records", "application.play", Source)], SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Records")));
        var document = workspace.Documents.Single();
        var lines = document.Text.Split('\n');
        var line = Array.FindIndex(lines, text => text.Contains("in dry-run", StringComparison.Ordinal));
        var occurrences = workspace.FindRenameOccurrences(new()
        {
            ExpectedRevision = workspace.Revision,
            Path = document.Path,
            Line = line + 1,
            Column = lines[line].IndexOf("dry-run", StringComparison.Ordinal) + 1
        });
        var result = workspace.ProposeRename(new()
        {
            ExpectedRevision = workspace.Revision,
            ExpectedCatalogRevision = workspace.IdentityCatalog.Revision,
            Target = occurrences.Target!.Handle,
            ExpectedName = occurrences.Target.Name,
            NewName = newName
        });

        result.Accepted.ShouldBeTrue();
        result.Workspace.Documents.Single().Text.ShouldEqual(Source
            .Replace("rehearsal Dry-Run", $"rehearsal {newName}", StringComparison.Ordinal)
            .Replace("in dry-run", $"in {newName}", StringComparison.Ordinal));
    }
}
