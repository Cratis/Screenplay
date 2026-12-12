// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Extensions;

namespace Cratis.Screenplay.Tool.for_RestoreCommand;

// The extension cache folder is process-wide state (an environment variable and the default cache), so these specs run one at a time.
[Collection("extension-cache")]
public class when_two_systems_request_the_same_extension : for_ModelCheck.given.a_model
{
    string _source;
    string _lockPath;

    void Establish()
    {
        _source = SpecFixtureDirectory.Create("restore-source");
        var version = Path.Combine(_source, "ghcr.io", "cratis", "extension-mail", "2.1.0");
        Directory.CreateDirectory(version);
        File.WriteAllText(Path.Combine(version, "contract.play"), "extension Mail\n  display name \"Mail\"\n  description \"Mail\"\n  icon \"i.svg\"\n");
        File.WriteAllText(Path.Combine(Root, "application.play"), "system Mailer\n  extension \"cratis/mail\" version 2\n");
        _lockPath = Path.Combine(Root, ExtensionLock.FileName);
        File.WriteAllText(_lockPath, ExtensionLock.Empty.Format());
    }

    void Destroy() => SpecFixtureDirectory.Delete(_source);

    [Theory]
    [InlineData(false, "3")]
    [InlineData(true, "3")]
    [InlineData(false, "2.1")]
    void should_refuse_different_ranges_without_changing_the_lock_or_vendoring(bool locked, string range)
    {
        File.WriteAllText(Path.Combine(Root, "other.play"), $"system Notifications\n  extension \"cratis/mail\" version {range}\n");
        string[] args = ["restore", Root, "--source", _source, "--vendor"];
        var exitCode = ToolCommands.Run(locked ? [.. args, "--locked"] : args, Output, Error);
        exitCode.ShouldEqual(1);
        File.ReadAllText(_lockPath).ShouldEqual(ExtensionLock.Empty.Format());
        Directory.Exists(Path.Combine(Root, "extensions")).ShouldBeFalse();
        Error.ToString().ShouldContain("application.play:2:");
        Error.ToString().ShouldContain("other.play:2:");
    }

    [Fact]
    void should_restore_and_lock_equivalent_requests_together()
    {
        File.WriteAllText(Path.Combine(Root, "other.play"), "system Notifications\n  extension \"cratis/mail\" version \"2\"\n");
        ToolCommands.Run(["restore", Root, "--source", _source], Output, Error).ShouldEqual(0);
        var entries = ExtensionLock.Parse(File.ReadAllText(_lockPath)).Value!.Entries;
        entries.Single().Version.ShouldEqual("2.1.0");
        ToolCommands.Run(["restore", Root, "--source", _source, "--locked"], Output, Error).ShouldEqual(0);
    }
}
