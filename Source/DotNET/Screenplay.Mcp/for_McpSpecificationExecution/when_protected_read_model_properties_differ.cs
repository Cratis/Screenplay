// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpSpecificationExecution;

public class when_protected_read_model_properties_differ : given.a_model
{
    [Theory]
    [InlineData("pii", false)]
    [InlineData("pii", true)]
    [InlineData("secret", false)]
    [InlineData("secret", true)]
    void should_withhold_keys_and_values_without_merging_distinct_rows(string protection, bool verbose)
    {
        File.WriteAllText(Path.Combine(RootPath, "application.play"), $$"""
            concept Protected : String {{protection}}
            module M
              feature F
                slice StateView Lookup
                  readmodel Summary
                    summaryId String
                    label Protected
                  query ById => Summary optional
                    by summaryId String
                  specification Wrong
                    given readmodel Summary
                      summaryId = "first"
                      label = "actual-first"
                    given readmodel Summary
                      summaryId = "second"
                      label = "actual-second"
                    then readmodel Summary
                      summaryId = "first"
                      label = "expected-first"
                    then readmodel Summary
                      summaryId = "second"
                      label = "expected-second"
            """);
        var report = Call("run-specifications", new { verbose }).GetProperty("result").GetProperty("structuredContent");
        report.GetProperty("outcome").GetString().ShouldEqual("failed");
        var failures = report.GetProperty("page").GetProperty("items")[0].GetProperty("failures").EnumerateArray().Select(value => value.GetString()!).ToArray();
        var rows = failures.Where(value => value.Contains("label: expected <withheld>, actual <withheld>", StringComparison.Ordinal)).ToArray();
        rows.Length.ShouldEqual(2);
        rows[0].ShouldContain("(1 of 2)");
        rows[1].ShouldContain("(2 of 2)");
        foreach (var row in rows)
        {
            row.ShouldContain("key <withheld>");
            row.ShouldNotContain("first");
            row.ShouldNotContain("second");
        }

        var output = report.GetRawText();
        foreach (var literal in new[] { "actual-first", "actual-second", "expected-first", "expected-second" })
        {
            output.ShouldNotContain(literal);
        }
    }
}
