// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpConnection.when_showing_views;

public class with_a_revision_from_before_an_edit : given.a_multifile_model
{
    string _revision;
    JsonElement _result;
    const string EditedSlice = """
        slice StateChange RegisterProject
          command RegisterProject
            produces ProjectCreated
          event ProjectCreated
        """;

    void Establish()
    {
        _revision = Call("visualize-model").GetProperty("result").GetProperty("structuredContent").GetProperty("revision").GetString()!;
        Write(SlicePath, EditedSlice);
    }

    void Because() => _result = Call("visualize-model", new { knownRevision = _revision }).GetProperty("result").GetProperty("structuredContent");

    [Fact] void should_return_a_new_revision() => _result.GetProperty("revision").GetString().ShouldNotEqual(_revision);

    [Fact]
    void should_return_the_edited_document() => _result.GetProperty("documents").EnumerateArray()
        .Single(document => document.GetProperty("path").GetString() == SlicePath)
        .GetProperty("source").GetString().ShouldEqual(EditedSlice);
}
