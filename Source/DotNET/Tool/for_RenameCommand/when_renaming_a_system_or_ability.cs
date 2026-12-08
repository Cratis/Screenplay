// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool.for_RenameCommand;

public class when_renaming_a_system_or_ability : Tool.given.a_renderable_model
{
    const string Model = """
        system Remote
          ability Ping safe

        trigger Tick

        module Demo
          feature Sample
            slice Automation Call
              reaction R
                when Tick
                  invokes Remote.Ping
        """;

    void Establish() => Write(Root, Model);

    [Theory]
    [InlineData("Remote", "Replacement", "System")]
    [InlineData("Remote.Ping", "Pong", "Ability")]
    void should_refuse_and_identify_the_invocation(string address, string replacement, string kind)
    {
        var exitCode = ToolCommands.Run(["rename", address, replacement, Root, "--kind", kind], Output, Error);

        exitCode.ShouldNotEqual(0);
        Error.ToString().ShouldContain("invokes Remote.Ping");
        File.ReadAllText(Path.Combine(Root, "application.play")).ShouldEqual(Model);
    }
}
