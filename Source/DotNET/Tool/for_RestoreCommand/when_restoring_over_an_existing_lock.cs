// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Extensions;

namespace Cratis.Screenplay.Tool.for_RestoreCommand;

// The extension cache folder is process-wide state (an environment variable and the default cache), so these specs run one at a time.
[Collection("extension-cache")]
public class when_restoring_over_an_existing_lock : for_ModelCheck.given.a_model
{
    string _source;
    string _cache;
    string _previousCache;
    string _lockPath;
    string _seenByReader;
    int _exitCode;

    void Establish()
    {
        File.WriteAllText(Path.Combine(Root, "application.play"), "system Mailer\n  extension \"cratis/mail\" version 2\n");
        _source = Path.Combine(Root, "..", "source-" + Guid.NewGuid().ToString("N"));
        var version = Path.Combine(_source, "ghcr.io", "cratis", "extension-mail", "2.1.0");
        Directory.CreateDirectory(version);
        File.WriteAllText(Path.Combine(version, "contract.play"), "extension Mail\n  display name \"Mail\"\n  description \"Mail\"\n  icon \"i.svg\"\n");
        _cache = Path.Combine(Root, "..", "cache-" + Guid.NewGuid().ToString("N"));
        _previousCache = Environment.GetEnvironmentVariable(ExtensionCache.EnvironmentVariable);
        Environment.SetEnvironmentVariable(ExtensionCache.EnvironmentVariable, _cache);
        _lockPath = Path.Combine(Root, ExtensionLock.FileName);
        File.WriteAllText(_lockPath, ExtensionLock.Empty.Format());
    }

    void Because()
    {
        // A reader that already holds the old lock must keep seeing the old bytes: a rewrite in place would truncate them.
        using var reader = new FileStream(_lockPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        _exitCode = ToolCommands.Run(["restore", Root, "--source", _source], Output, Error);
        _seenByReader = new StreamReader(reader).ReadToEnd();
    }

    void Destroy()
    {
        Environment.SetEnvironmentVariable(ExtensionCache.EnvironmentVariable, _previousCache);
        Directory.Delete(_source, recursive: true);
        if (Directory.Exists(_cache)) Directory.Delete(_cache, recursive: true);
    }

    [Fact] void should_succeed() => _exitCode.ShouldEqual(0);
    [Fact] void should_replace_the_lock_rather_than_rewrite_it_in_place() => (OperatingSystem.IsWindows() || _seenByReader == ExtensionLock.Empty.Format()).ShouldBeTrue();
    [Fact] void should_leave_no_temporary_file() => Directory.GetFiles(Root, ".*.tmp").ShouldBeEmpty();
}
