// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Mcp.for_McpDurableState;

public class when_finishing_an_operation_with_a_recovery_marker : given.a_durable_workspace
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_flush_the_marker_before_staging_and_changed_directories_before_retiring_it(bool rollBack)
    {
        var nested = Path.Combine(RootPath, "area", "detail");
        var destination = Path.Combine(nested, "renamed.play");
        var originalPath = Path.Combine(RootPath, "application.play");
        var marker = Files.PathFor(McpRecoveryJournal.FileName);
        var state = Files.PathFor(McpState.FileName);
        var markerDirectory = Path.GetDirectoryName(marker)!;
        var proposal = new McpProposal(Original, Original.Propose(new()
        {
            ExpectedRevision = Original.Revision,
            ExpectedCatalogRevision = Original.IdentityCatalog.Revision,
            Operations = [new MoveWorkspaceDocument { Document = Original.Documents[0].Id, Path = PortablePlayPath.Parse("area/detail/renamed.play") }]
        }));
        var staged = false;
        var markerWasFlushedBeforeStaging = false;
        var settledDirectories = new HashSet<string>(StringComparer.Ordinal);
        var result = new McpDisk(Root,
            move: (source, target) =>
            {
                if (rollBack && target == state) throw new IOException("Interrupted identity installation.");
                File.Move(source, target);
            },
            writeStage: (path, bytes) =>
            {
                staged = true;
                McpManagedFiles.WritePrivate(path, bytes);
            },
            syncDirectory: directory =>
            {
                if (!File.Exists(marker)) return;
                if (!staged && directory == markerDirectory && !Directory.Exists(nested)) markerWasFlushedBeforeStaging = true;
                if (staged && File.Exists(state) && File.Exists(originalPath) == rollBack && File.Exists(destination) != rollBack)
                {
                    settledDirectories.Add(directory);
                }
            }).Apply(proposal, new(OriginalState, McpState.Serialize(proposal.Workspace)));

        result.Success.ShouldEqual(!rollBack);
        if (rollBack) result.Status.ShouldEqual("RolledBack");
        markerWasFlushedBeforeStaging.ShouldBeTrue();
        settledDirectories.ShouldContain(nested);
        settledDirectories.ShouldContain(Path.GetDirectoryName(nested)!);
        settledDirectories.ShouldContain(RootPath);
        settledDirectories.ShouldContain(markerDirectory);
        File.Exists(marker).ShouldBeFalse();
    }
}
