// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool.for_ExportCommand;

[PerFactSpecificationLifecycle]
public class when_exporting_to_an_output_the_command_must_not_replace : Tool.given.a_renderable_model
{
    string SourcePath => Path.Combine(Root, "application.play");

    [Theory]
    [InlineData("esm")]
    [InlineData("openapi")]
    [InlineData("ui")]
    [InlineData("capability-manifest")]
    void should_refuse_a_model_file_as_the_output_and_leave_it_untouched(string format)
    {
        var before = File.ReadAllBytes(SourcePath);
        ExportCommand.Run(["--format", format, "--output", SourcePath, Root], Output, Error).ShouldEqual(2);
        File.ReadAllBytes(SourcePath).ShouldEqual(before);
    }

    [Fact]
    void should_refuse_a_model_file_beside_the_named_one_as_the_output()
    {
        var other = Path.Combine(Root, "other.play");
        File.WriteAllText(other, "module Other\n");
        ExportCommand.Run(["--format", "capability-manifest", "--output", other, Root], Output, Error).ShouldEqual(2);
        File.Exists(other).ShouldBeTrue();
    }

    [Fact]
    void should_refuse_a_directory_as_the_output()
    {
        var directory = Path.Combine(Root, "out");
        Directory.CreateDirectory(directory);
        ExportCommand.Run(["--output", directory, Root], Output, Error).ShouldEqual(2);
        Directory.Exists(directory).ShouldBeTrue();
    }

    [Fact]
    void should_not_remove_an_existing_output_after_an_argument_error()
    {
        var existing = Path.Combine(Root, "capabilities.json");
        File.WriteAllText(existing, "kept");
        ExportCommand.Run(["--format", "capability-manifest", "--scope", "Projects", "--output", existing, Root], Output, Error).ShouldEqual(2);
        File.ReadAllText(existing).ShouldEqual("kept");
    }
}
