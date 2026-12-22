// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.for_Platform;

public class when_declaring_an_invalid_platform : given.a_platform_model
{
    [Theory]
    [InlineData("platform", 1)]
    [InlineData("platform enterprise", 1)]
    [InlineData("platform standard extra", 1)]
    [InlineData("platform: standard", 1)]
    [InlineData("platform standard\n  unexpected", 1)]
    [InlineData("platform standard\nplatform standard", 2)]
    void should_report_the_invalid_line(string marker, int line)
    {
        var result = Compiler.Compile(marker + "\n" + Model);
        var error = result.Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        error.Code.ShouldEqual(DiagnosticCodes.InvalidPlatformDeclaration);
        error.Location.Line.ShouldEqual(line);
    }

    [Fact]
    void should_parse_but_refuse_the_reserved_oauth_preset()
    {
        var result = Compiler.Compile("platform standard-oauth\n" + Model);
        result.Value!.Platform!.Preset.ShouldEqual(PlatformPreset.StandardOAuth);
        var error = result.Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        error.Code.ShouldEqual(DiagnosticCodes.UnsupportedPlatformPreset);
        error.Location.Line.ShouldEqual(1);
    }
}
