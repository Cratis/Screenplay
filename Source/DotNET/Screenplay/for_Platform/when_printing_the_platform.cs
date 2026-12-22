// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.for_Platform;

public class when_printing_the_platform : given.a_platform_model
{
    [Theory]
    [InlineData("standard", PlatformPreset.Standard)]
    [InlineData("standard-oauth", PlatformPreset.StandardOAuth)]
    void should_round_trip_the_preset(string text, PlatformPreset preset)
    {
        var printer = new ScreenplayPrinter();
        var printed = printer.Print(Compiler.Parse($"platform {text}\n{Model}").Value!);
        var reparsed = Compiler.Parse(printed).Value!;
        reparsed.Platform!.Preset.ShouldEqual(preset);
        printer.Print(reparsed).ShouldEqual(printed);
    }
}
