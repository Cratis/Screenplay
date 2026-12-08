// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool.for_ExportCommand;

[PerFactSpecificationLifecycle]
public class when_exporting_over_an_existing_file : Tool.given.a_renderable_model
{
    [Theory]
    [InlineData("esm")]
    [InlineData("openapi")]
    [InlineData("ui")]
    void should_replace_the_file_rather_than_rewrite_it_in_place(string format)
    {
        if (OperatingSystem.IsWindows()) return;
        var target = Path.Combine(Root, "out.json");
        File.WriteAllText(target, "previous");

        // A reader that already holds the old file must keep seeing the old bytes: a rewrite in place would truncate them.
        using var reader = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        ExportCommand.Run(["--format", format, "--output", target, Root], Output, Error).ShouldEqual(0);

        new StreamReader(reader).ReadToEnd().ShouldEqual("previous");
        File.ReadAllText(target).ShouldNotEqual("previous");
        Directory.GetFiles(Root, ".*.tmp").ShouldBeEmpty();
    }
}
