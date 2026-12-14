// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Parsing.for_GroupParser;

public class when_parsing_a_group : Specification
{
    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Compile("group Finance\n  description \"Works in finance\"\n");

    [Fact] void should_accept_the_declaration() => _result.Diagnostics.ShouldBeEmpty();
    [Fact]
    void should_transport_its_name_and_description() => SyntaxJson.Serialize(_result.Value!).GetProperty("groups")[0].ShouldMatch(group =>
        group.GetProperty("name").GetString() == "Finance" && group.GetProperty("description").GetString() == "Works in finance");
}
