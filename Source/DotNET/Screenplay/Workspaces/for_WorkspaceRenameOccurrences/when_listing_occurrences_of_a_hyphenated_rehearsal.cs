// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRenameOccurrences;

public class when_listing_occurrences_of_a_hyphenated_rehearsal
{
    const string Source = """
        rehearsal Dry-Run
          description "Against test systems"
        system PartnerApi
          setting baseUrl = "https://api.partner.com"
          setting baseUrl in dry-run = "https://sandbox.partner.com"
        module M
          feature F
            slice StateChange S
              command C
                produces E
              event E
        """;

    [Theory]
    [InlineData("rehearsal Dry-Run", 0)]
    [InlineData("rehearsal Dry-Run", 3)]
    [InlineData("rehearsal Dry-Run", 4)]
    [InlineData("rehearsal Dry-Run", 6)]
    [InlineData("in dry-run", 0)]
    [InlineData("in dry-run", 3)]
    [InlineData("in dry-run", 4)]
    [InlineData("in dry-run", 6)]
    public void should_select_the_whole_name_from_any_column(string anchor, int offset)
    {
        var workspace = for_WorkspaceRenameOccurrences.when_listing_rename_occurrences.Workspace(Source);
        var document = workspace.Documents.Single();
        var lines = document.Text.Split('\n');
        var line = Array.FindIndex(lines, line => line.Contains(anchor, StringComparison.Ordinal));
        var column = lines[line].IndexOf(anchor, StringComparison.Ordinal) + anchor.IndexOf("Dry-Run", StringComparison.OrdinalIgnoreCase) + offset + 1;

        var report = workspace.FindRenameOccurrences(new() { ExpectedRevision = workspace.Revision, Path = document.Path, Line = line + 1, Column = column });

        Assert.Equal("Dry-Run", report.Target?.Name);
        Assert.True(report.Rename.Available);
        Assert.Equal([7, 7], report.Occurrences.Select(occurrence => occurrence.Length));
        Assert.Equal(2, report.Occurrences.Select(occurrence => occurrence.Line).Distinct().Count());
    }
}
