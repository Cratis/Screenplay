// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Extensions;

namespace Cratis.Screenplay.Tool.for_RestoreCommand;

[PerFactSpecificationLifecycle]
// The extension cache folder is process-wide state (an environment variable and the default cache), so these specs run one at a time.
[Collection("extension-cache")]
public class when_restoring_a_model_that_does_not_parse : for_ModelCheck.given.a_model
{
    string _source;
    string _cache;
    string _previousCache;
    string _lockPath;
    byte[] _lockBefore;
    int _exitCode;

    void Establish()
    {
        _source = Path.Combine(Root, "..", "source-" + Guid.NewGuid().ToString("N"));
        foreach (var name in new[] { "mail", "crm" })
        {
            var version = Path.Combine(_source, "ghcr.io", "cratis", $"extension-{name}", "2.1.0");
            Directory.CreateDirectory(version);
            File.WriteAllText(Path.Combine(version, "contract.play"), $"extension {name}\n  display name \"{name}\"\n  description \"{name}\"\n  icon \"i.svg\"\n");
        }

        _cache = Path.Combine(Root, "..", "cache-" + Guid.NewGuid().ToString("N"));
        _previousCache = Environment.GetEnvironmentVariable(ExtensionCache.EnvironmentVariable);
        Environment.SetEnvironmentVariable(ExtensionCache.EnvironmentVariable, _cache);
        File.WriteAllText(Path.Combine(Root, "application.play"), "system Mailer\n  extension \"cratis/mail\" version 2\nsystem Crm\n  extension \"cratis/crm\" version 2\n");
        ToolCommands.Run(["restore", Root, "--source", _source], new StringWriter(), Error).ShouldEqual(0);
        _lockPath = Path.Combine(Root, ExtensionLock.FileName);
        _lockBefore = File.ReadAllBytes(_lockPath);
    }


    void Destroy()
    {
        Environment.SetEnvironmentVariable(ExtensionCache.EnvironmentVariable, _previousCache);
        Directory.Delete(_source, recursive: true);
        if (Directory.Exists(_cache)) Directory.Delete(_cache, recursive: true);
    }

    [Theory]
    [InlineData("system Mailer\n  extension \"cratis/mail\" version 2\n  ??? broken\nsystem Crm\n  extension \"cratis/crm\" version 2\n")]
    [InlineData("system Mailer\n  extension \"cratis/mail\" version 2\nmodule\n system Crm\n  extension \"cratis/crm\" version 2\n")]
    void should_refuse_and_keep_every_pin_in_the_lock(string text)
    {
        File.WriteAllText(Path.Combine(Root, "application.play"), text);
        _exitCode = ToolCommands.Run(["restore", Root, "--source", _source], Output, Error);
        _exitCode.ShouldEqual(1);
        File.ReadAllBytes(_lockPath).ShouldEqual(_lockBefore);
    }
}
