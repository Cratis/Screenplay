// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpSliceReadiness.given;

public class a_slice : for_McpConnection.given.a_connection
{
    internal const string Address = "Projects.Registration.RegisterProject";
    const string Scenario = """

              specification Registered
                when RegisterProject
                  projectId = "3fa85f64-5717-4562-b3fc-2c963f66afa6"
                  name = "First"
                then ProjectRegistered
                  projectId = "3fa85f64-5717-4562-b3fc-2c963f66afa6"
                  name = "First"
        """;

    internal static string Model => Source + "\n" + Scenario;

    void Establish()
    {
        File.WriteAllText(Path.Combine(RootPath, "application.play"), Model);
        Initialize();
        Call("open-workspace");
    }

    internal JsonElement Readiness(object? arguments = null) => Call("slice-readiness", arguments).GetProperty("result").GetProperty("structuredContent");

    internal static JsonElement Step(JsonElement report, string name) => report.GetProperty("page").GetProperty("items")[0]
        .GetProperty("steps").EnumerateArray().Single(step => step.GetProperty("step").GetString() == name);

    internal static string? Status(JsonElement report, string name) => Step(report, name).GetProperty("status").GetString();
}
