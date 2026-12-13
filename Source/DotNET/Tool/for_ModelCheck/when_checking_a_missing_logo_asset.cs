// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Tool.for_ModelCheck;

public class when_checking_a_missing_logo_asset : given.a_model
{
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    void should_report_the_warning_and_honor_warnings_as_errors(bool warningsAsErrors, int expectedExitCode)
    {
        var path = Path.Combine(Root, "application.play");
        File.WriteAllText(path, "layout Shell\n  category application\n  outlet brand of navigation\n    logo image \"/assets/missing.svg\" title \"Brand\"");
        string[] arguments = warningsAsErrors ? [path, "--warnaserror"] : [path];
        ModelCheck.Run(arguments, Output, Error).ShouldEqual(expectedExitCode);
        Output.ToString().ShouldContain(DiagnosticCodes.NavigationLogoAssetUnavailable);
    }
}
