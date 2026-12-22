// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpDurableState;

public class when_recovering_during_multiple_source_installs : given.a_durable_workspace
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_restore_the_original_from_durable_stages(bool installAll)
    {
        var transaction = Original.Propose(new()
        {
            ExpectedRevision = Original.Revision,
            ExpectedCatalogRevision = Original.IdentityCatalog.Revision,
            Operations = McpLayout.Expand(Original)
        });
        var proposal = new McpProposal(Original, transaction);
        var operationId = Guid.NewGuid().ToString("N");
        var installed = 0;
        JsonElement recovered = default;
        _ = new McpDisk(Root, move: (source, destination) =>
        {
            var interrupt = installAll ? destination == Files.PathFor(McpState.FileName) : installed == 1 && destination.EndsWith(".play", StringComparison.Ordinal);
            if (interrupt)
            {
                recovered = Result(new McpWorkspaces(new McpRoot(RootPath)).Recover(Arguments(new { operationId })));
                throw new IOException("Interrupted after source installation.");
            }

            File.Move(source, destination);
            if (destination.EndsWith(".play", StringComparison.Ordinal)) installed++;
        }).Apply(proposal, operationId: operationId);

        installed.ShouldEqual(installAll ? proposal.Workspace.Documents.Length : 1);
        recovered.GetProperty("success").GetBoolean().ShouldBeTrue();
        Workspace().Revision.ShouldEqual(Original.Revision);
        Files.Read(McpState.FileName).ShouldEqual(OriginalState);
    }
}
