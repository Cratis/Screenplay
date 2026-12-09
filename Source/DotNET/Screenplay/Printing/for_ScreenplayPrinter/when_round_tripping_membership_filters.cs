// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Execution.for_SemanticQueryRun;
using Cratis.Screenplay.Semantics.given;
using Cratis.Screenplay.Semantics.Serialization;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_membership_filters : Specification
{
    [Theory]
    [InlineData("labels.label")]
    [InlineData("tags")]
    void should_preserve_the_executable_predicate(string path)
    {
        var source = when_filtering_by_child_collection_membership.Source.Replace("FILTER", $"matching {path} contains label", StringComparison.Ordinal);
        var syntax = new ScreenplayCompiler().Compile(source).Value!;
        var printed = new ScreenplayPrinter().Print((ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(syntax)));

        var original = query_filter_source.Compile(source).Model;
        var roundTripped = query_filter_source.Compile(printed).Model;
        SemanticModelSerializer.Serialize(roundTripped).SequenceEqual(SemanticModelSerializer.Serialize(original)).ShouldBeTrue();
    }
}
