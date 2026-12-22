// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpConnection;

public class when_paging_find_declaration_content : given.a_connection
{
    const int MatchCount = 16;
    readonly string _description = string.Join('\n', Enumerable.Repeat(new string('x', 640), 64));
    readonly List<string> _addresses = [];

    void Establish()
    {
        var fenced = _description.Replace("\n", "\n      ", StringComparison.Ordinal);
        var source = string.Concat(Enumerable.Range(0, MatchCount).Select(index =>
            $"module Projects{index:D2}\n  feature Registration\n    description\n      ```text\n      {fenced}\n      ```\n"));
        File.WriteAllText(Path.Combine(RootPath, "application.play"), source);
        Initialize();
    }

    void Because()
    {
        var page = ReadPage(new { name = "Registration", kind = "Feature", includeContent = true });
        var revision = page.GetProperty("sourceRevision").GetString();
        var next = page.GetProperty("nextOffset");
        next.ValueKind.ShouldEqual(JsonValueKind.Number);
        while (next.ValueKind == JsonValueKind.Number)
        {
            var offset = next.GetInt32();
            offset.ShouldEqual(_addresses.Count);
            offset.ShouldBeLessThan(MatchCount);
            page = ReadPage(new { name = "Registration", kind = "Feature", includeContent = true, offset, expectedSourceRevision = revision });
            next = page.GetProperty("nextOffset");
        }

        next.ValueKind.ShouldEqual(JsonValueKind.Null);
    }

    [Fact]
    void should_return_every_whole_match_once_across_the_pages() =>
        _addresses.Order(StringComparer.Ordinal).ToArray().ShouldEqual([.. Enumerable.Range(0, MatchCount).Select(index => $"Projects{index:D2}.Registration")]);

    JsonElement ReadPage(object arguments)
    {
        var result = Call("find-declaration", arguments).GetProperty("result");
        result.GetProperty("isError").GetBoolean().ShouldBeFalse();
        var page = result.GetProperty("structuredContent");
        var matches = page.GetProperty("matches");
        matches.GetArrayLength().ShouldBeGreaterThan(0);
        foreach (var match in matches.EnumerateArray())
        {
            (match.GetProperty("syntax").GetProperty("description").GetString() == _description).ShouldBeTrue();
            _addresses.Add(match.GetProperty("address").GetString()!);
        }

        return page;
    }
}
