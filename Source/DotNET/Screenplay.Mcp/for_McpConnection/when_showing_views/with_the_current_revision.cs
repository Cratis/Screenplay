// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpConnection.when_showing_views;

public class with_the_current_revision : given.a_host_that_renders_views
{
    string _revision;
    JsonElement _result;

    void Establish() => _revision = Call("visualize-model").GetProperty("result").GetProperty("structuredContent").GetProperty("revision").GetString()!;

    void Because() => _result = Call("visualize-model", new { knownRevision = _revision }).GetProperty("result");

    JsonElement Structured => _result.GetProperty("structuredContent");

    [Fact] void should_succeed() => _result.GetProperty("isError").GetBoolean().ShouldBeFalse();
    [Fact] void should_report_the_model_is_unchanged() => Structured.GetProperty("unchanged").GetBoolean().ShouldBeTrue();
    [Fact] void should_not_resend_the_documents() => Structured.TryGetProperty("documents", out _).ShouldBeFalse();
}
