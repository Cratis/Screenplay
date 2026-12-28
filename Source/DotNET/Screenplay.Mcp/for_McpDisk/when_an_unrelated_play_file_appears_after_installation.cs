// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpDisk;

public class when_an_unrelated_play_file_appears_after_installation : for_McpConnection.given.a_connection
{
    const string Unrelated = "module Other\n";
    McpDiskResult _result = null!;

    void Because()
    {
        var wrote = false;
        _result = new McpDisk(Root, (source, destination) =>
        {
            File.Move(source, destination);
            if (!wrote)
            {
                wrote = true;
                File.WriteAllText(Path.Combine(RootPath, "unrelated.play"), Unrelated);
            }
        }).Apply(Rename(Workspace()));
    }

    [Fact] void should_report_rollback() => _result.Status.ShouldEqual("RolledBack");
    [Fact] void should_report_disk_drift() => _result.FailureKind.ShouldEqual("DiskDrift");
    [Fact] void should_restore_the_exact_original_source() => File.ReadAllText(Path.Combine(RootPath, "application.play")).ShouldEqual(Source);
    [Fact] void should_remove_the_installed_document() => File.Exists(Path.Combine(RootPath, "renamed.play")).ShouldBeFalse();
    [Fact] void should_keep_the_unrelated_file() => File.ReadAllText(Path.Combine(RootPath, "unrelated.play")).ShouldEqual(Unrelated);
}
