// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Tool.for_InitCommand;

public class when_initializing_a_model : Specification
{
    string _root;

    void Establish() => _root = SpecFixtureDirectory.Create("init");

    void Destroy() => SpecFixtureDirectory.Delete(_root);

    [Fact]
    void should_create_a_warning_free_and_formatted_model_in_a_new_folder()
    {
        var folder = Path.Combine(_root, "new model");
        using var output = new StringWriter();
        using var error = new StringWriter();

        ToolCommands.Run(["init", folder], output, error).ShouldEqual(0);
        output.ToString().ShouldContain("screenplay --warnaserror");
        output.ToString().ShouldContain(folder);
        ToolCommands.Run(["--warnaserror", folder], TextWriter.Null, error).ShouldEqual(0);
        ToolCommands.Run(["format", "--check", folder], TextWriter.Null, error).ShouldEqual(0);

        var source = File.ReadAllText(Path.Combine(folder, "application.play"));
        var model = new ScreenplayCompiler().Compile(source).Value!;
        model.ReactionProductionMode.ShouldEqual(ReactionProductionMode.Atomic);
        model.CommandReadMode.ShouldEqual(CommandReadMode.Protected);
        error.ToString().ShouldBeEmpty();
    }

    [Fact]
    void should_report_invalid_input_for_an_unknown_option() =>
        ToolCommands.Run(["init", "--unknown"], TextWriter.Null, TextWriter.Null).ShouldEqual(2);

    [Theory]
    [InlineData(false, "application.play")]
    [InlineData(true, "existing.PLAY")]
    void should_refuse_to_write_when_a_source_already_exists(bool nested, string name)
    {
        var folder = nested ? Directory.CreateDirectory(Path.Combine(_root, "nested")).FullName : _root;
        var path = Path.Combine(folder, name);
        const string source = "// Existing source\n";
        File.WriteAllText(path, source);
        using var error = new StringWriter();

        ToolCommands.Run(["init", _root], TextWriter.Null, error).ShouldEqual(1);
        error.ToString().ShouldContain(Path.GetRelativePath(_root, path));
        Directory.GetFiles(_root, "*", SearchOption.AllDirectories).ShouldEqual(new[] { path });
        File.ReadAllText(path).ShouldEqual(source);
    }

    [Fact]
    async Task should_default_to_the_current_directory()
    {
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            WorkingDirectory = _root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            ArgumentList = { typeof(ToolCommands).Assembly.Location, "init" }
        };
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await process.WaitForExitAsync(timeout.Token);

        process.ExitCode.ShouldEqual(0);
        (await error).ShouldBeEmpty();
        (await output).ShouldContain("application.play");
        File.Exists(Path.Combine(_root, "application.play")).ShouldBeTrue();
    }
}
