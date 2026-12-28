// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.for_ScreenplayPrinter;

public class when_printing_comments_on_policy_input_mappings : given.a_printer
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_print_each_comment_once_and_keep_it_after_reparsing(bool repeated)
    {
        var source = """
            policy InRegion
              region String
              require authenticated
            module Directory
              feature Offices
                slice StateChange UpdateOffice
                  command UpdateOffice
                    homeRegion String
                    workRegion String
                    authorize InRegion
                      // Primary office
                      region = homeRegion // From the directory
            """ + (repeated ? "\n        authorize InRegion\n          region = workRegion // From the schedule" : "");

        var result = RoundTrip(source);

        result.Reparsed.Success.ShouldBeTrue();
        result.Printed.Split("// Primary office").Length.ShouldEqual(2);
        result.Printed.Split("// From the directory").Length.ShouldEqual(2);
        if (repeated) result.Printed.Split("// From the schedule").Length.ShouldEqual(2);
        result.PrintedAgain.ShouldEqual(result.Printed);
    }
}
