// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpDisk;

public class when_rollback_meets_an_unrelated_play_file : for_McpConnection.given.a_connection
{
    const string Unrelated = "module Other\n";
    static readonly byte[] _invalidUtf8 = [0xff];
    McpDiskResult _result = null!;

    void Because()
    {
        var workspace = Workspace();
        var transaction = workspace.Propose(new()
        {
            ExpectedRevision = workspace.Revision,
            ExpectedCatalogRevision = workspace.IdentityCatalog.Revision,
            Operations = McpLayout.Expand(workspace)
        });
        transaction.Success.ShouldBeTrue();
        var moves = 0;
        _result = new McpDisk(Root, (source, destination) =>
        {
            if (++moves == 3)
            {
                File.WriteAllText(Path.Combine(RootPath, "unrelated.play"), Unrelated);
                File.WriteAllBytes(Path.Combine(RootPath, "invalid-utf8.play"), _invalidUtf8);
                using var oversized = File.Create(Path.Combine(RootPath, "oversized.play"));
                oversized.SetLength(McpRoot.MaximumFileBytes + 1);
                throw new McpFailure("Injected failure after installing one expanded document.");
            }

            File.Move(source, destination);
        }).Apply(new McpProposal(workspace, transaction));
    }

    [Fact] void should_report_rollback() => _result.Status.ShouldEqual("RolledBack");
    [Fact] void should_not_report_success() => _result.Success.ShouldBeFalse();
    [Fact] void should_restore_the_exact_original_source() => File.ReadAllText(Path.Combine(RootPath, "application.play")).ShouldEqual(Source);
    [Fact] void should_keep_only_the_original_and_the_unrelated_documents() => Directory.EnumerateFiles(RootPath, "*.play", SearchOption.AllDirectories).Select(Path.GetFileName).Order().ShouldEqual(["application.play", "invalid-utf8.play", "oversized.play", "unrelated.play"]);
    [Fact] void should_leave_the_unrelated_file_untouched() => File.ReadAllText(Path.Combine(RootPath, "unrelated.play")).ShouldEqual(Unrelated);
    [Fact] void should_leave_the_invalid_utf8_file_untouched() => File.ReadAllBytes(Path.Combine(RootPath, "invalid-utf8.play")).ShouldEqual(_invalidUtf8);
    [Fact] void should_leave_the_oversized_file_untouched() => new FileInfo(Path.Combine(RootPath, "oversized.play")).Length.ShouldEqual(McpRoot.MaximumFileBytes + 1L);
    [Fact] void should_remove_the_recovery_marker() => File.Exists(Path.Combine(RootPath, ".screenplay", "pending.json")).ShouldBeFalse();
    [Fact] void should_leave_no_scratch_files() => Directory.EnumerateFiles(RootPath, "*", SearchOption.AllDirectories).Count(file => file.EndsWith(".backup", StringComparison.Ordinal) || file.EndsWith(".stage", StringComparison.Ordinal)).ShouldEqual(0);
}
