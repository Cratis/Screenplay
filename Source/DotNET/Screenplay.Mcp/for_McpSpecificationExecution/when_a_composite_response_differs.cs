// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpSpecificationExecution;

public class when_a_composite_response_differs : given.a_model
{
    void Establish() => File.WriteAllText(Path.Combine(RootPath, "application.play"), """
        type Detail
          count Int
          tags String[]
          active Bool
          note String optional
        module M
          feature F
            slice StateChange Comparison
              command Echo
                detail Detail
                returns detail
              specification Wrong
                when Echo
                  detail
                    count = 3
                    tags
                      item "one"
                      item "two"
                    active = true
                then returns value
                  count = 4
                  tags
                    item "other"
                  active = false
                  note = null
        """);

    [Fact]
    void should_render_nested_values_in_plain_form()
    {
        var report = Call("run-specifications").GetProperty("result").GetProperty("structuredContent");
        var failure = report.GetProperty("page").GetProperty("items")[0].GetProperty("failures").EnumerateArray().Single().GetString()!;
        failure.ShouldContain("{count = 4, tags = [\"other\"], active = false, note = null}");
        failure.ShouldContain("{count = 3, tags = [\"one\", \"two\"], active = true}");
    }
}
