// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Extensions;

namespace Cratis.Screenplay.Tool.for_ToolCommands;

// The extension cache folder is process-wide state (an environment variable and the default cache), so these specs run one at a time.
[Collection("extension-cache")]
public class when_choosing_the_extension_lock_root : for_ModelCheck.given.a_model
{
    string _source;
    string _cache;
    string _previousCache;
    string _elsewhere;
    string _output;
    string _model;
    int _exitCode;

    void Establish()
    {
        _model = Path.Combine(Root, "model");
        Directory.CreateDirectory(_model);
        File.WriteAllText(Path.Combine(_model, "application.play"), "system Mailer\n  extension \"cratis/mail\" version 2\n");
        _source = Path.Combine(Root, "source");
        var version = Path.Combine(_source, "ghcr.io", "cratis", "extension-mail", "2.1.0");
        Directory.CreateDirectory(version);
        File.WriteAllText(Path.Combine(version, "contract.play"), "extension Mail\n  display name \"Mail\"\n  description \"Mail\"\n  icon \"i.svg\"\n");
        _cache = Path.Combine(Root, "cache");
        _previousCache = Environment.GetEnvironmentVariable(ExtensionCache.EnvironmentVariable);
        Environment.SetEnvironmentVariable(ExtensionCache.EnvironmentVariable, _cache);
        ToolCommands.Run(["restore", _model, "--source", _source], new StringWriter(), Error).ShouldEqual(0);
        _elsewhere = Path.Combine(Root, "elsewhere");
        Directory.CreateDirectory(_elsewhere);
        _output = Path.Combine(_elsewhere, "model.json");
        File.WriteAllText(_output, "{}");
        File.WriteAllText(Path.Combine(_elsewhere, ExtensionLock.FileName), "lock 1\n");
    }

    void Because() => _exitCode = ToolCommands.Run(["export", "--output", _output, _model], Output, Error);

    void Destroy()
    {
        Environment.SetEnvironmentVariable(ExtensionCache.EnvironmentVariable, _previousCache);
        ExtensionContractResolver.Current = new(ExtensionCache.Default);
    }

    [Fact] void should_read_the_lock_beside_the_model_not_beside_the_output() => Error.ToString().ShouldNotContain("PLAY1107");
}
