// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool.for_ModelTest;

public class when_reporting_an_event_property_mismatch : given.a_model
{
    void Establish() => File.WriteAllText(Path.Combine(Root, "application.play"), """
        module M
          feature F
            slice Translate S
              capture Records
                source api
                  api LegacyApi
                  route /records
                key id
                append Registered
                  code = $.code
                  count = $.count
              event Registered
                code String
                count Int
              specification Wrong
                when capture Records
                  id = "root"
                  code = "3333"
                  count = 3
                then Registered
                  code = "4444"
                  count = 3
        """);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_show_only_the_difference_unless_verbose_is_requested(bool verbose)
    {
        ModelTest.Run(verbose ? [Root, "--verbose"] : [Root], Output, Error).ShouldEqual(1);
        var text = Output.ToString();
        text.ShouldContain("Registered");
        text.ShouldContain("code: expected \"4444\", actual \"3333\"");
        text.ShouldNotContain("SemanticTextValue");
        var lines = text.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        lines.Distinct(StringComparer.Ordinal).Count().ShouldEqual(lines.Length);
        if (verbose)
        {
            text.ShouldContain("Expected facts:");
            text.ShouldContain("Actual facts:");
            text.ShouldContain("count = 3");
            text.ShouldContain("Actual read models:");
        }
        else
        {
            text.Length.ShouldBeLessThanOrEqual(400);
            text.ShouldNotContain("count");
            text.ShouldNotContain("Expected facts:");
            text.ShouldNotContain("Actual ");
        }
    }
}
