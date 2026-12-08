// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpSpecificationExecution;

public class when_only_one_read_model_is_asserted : given.a_model
{
    void Establish() => File.WriteAllText(Path.Combine(RootPath, "application.play"), """
        module M
          feature F
            slice StateView Lookup
              readmodel Summary
                summaryId String
                name String
              readmodel Unrelated
                unrelatedId String
                detail String
              query SummaryById => Summary optional
                by summaryId String
              query UnrelatedById => Unrelated optional
                by unrelatedId String
              specification Wrong
                given readmodel Summary
                  summaryId = "item"
                  name = "present"
                given readmodel Unrelated
                  unrelatedId = "other"
                  detail = "unrelated fixture content"
                then readmodel Summary
                  summaryId = "item"
                  name = "different"
        """);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_only_show_the_asserted_read_model_by_default(bool verbose)
    {
        var report = Call("run-specifications", new { verbose }).GetProperty("result").GetProperty("structuredContent");
        report.GetProperty("outcome").GetString().ShouldEqual("failed");
        var failures = report.GetProperty("page").GetProperty("items")[0].GetProperty("failures").EnumerateArray().Select(value => value.GetString()!).ToArray();
        failures[0].ShouldContain("Summary");
        failures[0].ShouldContain("name: expected \"different\", actual \"present\"");
        if (verbose)
        {
            failures.Single(value => value.StartsWith("Actual read models:", StringComparison.Ordinal)).ShouldContain("Unrelated");
        }
        else
        {
            failures.Single().ShouldNotContain("Unrelated");
        }
    }
}
