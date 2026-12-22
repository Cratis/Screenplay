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
    WorkspaceAuthoringResult _result = null!;

    void Establish() => Workspace = ScreenplayWorkspace.Create("Records", [Document("records", "application.play", Source)], SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Records")));

    void Because()
    {
        var document = Workspace.Documents.Single();
        var lines = document.Text.Split('\n');
        var line = Array.FindIndex(lines, text => text.Contains("in dry-run", StringComparison.Ordinal));
        var occurrences = Workspace.FindRenameOccurrences(new()
        {
            ExpectedRevision = Workspace.Revision,
            Path = document.Path,
            Line = line + 1,
            Column = lines[line].IndexOf("dry-run", StringComparison.Ordinal) + 1
        });
        _result = Workspace.ProposeRename(new()
        {
            ExpectedRevision = Workspace.Revision,
            ExpectedCatalogRevision = Workspace.IdentityCatalog.Revision,
            Target = occurrences.Target!.Handle,
            ExpectedName = occurrences.Target.Name,
            NewName = "Load-Test"
        });
    }

    [Fact] void should_accept() => _result.Accepted.ShouldBeTrue();
    [Fact]
    void should_rename_the_declaration_and_every_setting_in_it() => _result.Workspace.Documents.Single().Text.ShouldEqual(Source
        .Replace("rehearsal Dry-Run", "rehearsal Load-Test", StringComparison.Ordinal)
        .Replace("in dry-run", "in Load-Test", StringComparison.Ordinal));
}
