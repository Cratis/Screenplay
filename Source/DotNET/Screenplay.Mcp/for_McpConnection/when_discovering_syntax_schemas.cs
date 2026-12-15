// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Mcp.for_McpConnection;

public class when_discovering_syntax_schemas : given.a_connection
{
    Dictionary<string, JsonElement> _results = null!;

    void Establish() => Initialize();

    void Because() => _results = SyntaxSchema.Kinds.ToDictionary(kind => kind, kind => Call("syntax-schema", new { kind }).GetProperty("result"));

    [Fact]
    void should_fit_every_kind_within_the_client_budget() => _results
        .Where(entry => entry.Value.GetProperty("isError").GetBoolean() || entry.Value.GetRawText().Length >= 40_000)
        .Select(entry => $"{entry.Key}: {entry.Value.GetRawText().Length} characters")
        .ShouldBeEmpty();

    [Fact]
    void should_describe_the_argument_and_literal_of_a_fixed_screen_data_filter()
    {
        var source = _results["ScreenDataSyntax"].GetProperty("structuredContent");
        var reference = source.GetProperty("properties").GetProperty("filters").GetProperty("items").GetProperty("oneOf")[0];
        reference.GetProperty("$ref").GetString().ShouldEqual("#/$defs/ScreenDataFilterSyntax");
        var filter = _results["ScreenDataFilterSyntax"].GetProperty("structuredContent").GetProperty("properties");
        filter.GetProperty("argument").GetProperty("type").GetString().ShouldEqual("string");
        filter.GetProperty("value").GetProperty("oneOf").GetArrayLength().ShouldBeGreaterThan(0);
    }

    [Fact]
    void should_expose_update_only_as_an_optional_from_flag()
    {
        var schema = _results["FromSyntax"].GetProperty("structuredContent");
        var flag = schema.GetProperty("properties").GetProperty("updateOnly");
        flag.GetProperty("type").GetString().ShouldEqual("boolean");
        flag.GetProperty("default").GetBoolean().ShouldBeFalse();
        schema.GetProperty("required").EnumerateArray().Select(member => member.GetString()).ShouldNotContain("updateOnly");
    }

    [Fact]
    void should_allow_a_caller_user_name_in_a_fixture()
    {
        var caller = _results["SpecificationCallerSyntax"].GetProperty("structuredContent");
        caller.GetProperty("properties").GetProperty("userName").GetProperty("anyOf").EnumerateArray()
            .Select(member => member.GetProperty("type").GetString()).ShouldContain("string");
        caller.GetProperty("required").EnumerateArray().Select(member => member.GetString()).ShouldNotContain("userName");
    }

    [Fact]
    void should_describe_a_referenced_child_kind_in_its_own_result()
    {
        var application = _results["ApplicationSyntax"].GetProperty("structuredContent");
        var moduleReference = application.GetProperty("properties").GetProperty("modules").GetProperty("items").GetProperty("oneOf")[0];
        moduleReference.GetProperty("$ref").GetString().ShouldEqual("#/$defs/ModuleSyntax");
        application.TryGetProperty("$defs", out _).ShouldBeFalse();
        var module = _results["ModuleSyntax"].GetProperty("structuredContent");
        module.GetProperty("properties").GetProperty("kind").GetProperty("const").GetString().ShouldEqual("ModuleSyntax");
    }
}
