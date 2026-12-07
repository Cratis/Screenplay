// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_ProducesParser;

public class when_parsing_a_clock_mapping_source : Specification
{
    [Theory]
    [InlineData("today + 14 days", typeof(ClockOffsetExpressionSyntax))]
    [InlineData("date of now", typeof(DateOfExpressionSyntax))]
    [InlineData("today", typeof(PathExpressionSyntax))]
    public void should_parse_the_source_and_preserve_its_exact_span(string operand, Type syntaxType)
    {
        var source = $"module M\n  feature F\n    slice StateChange S\n      command C\n        produces Done\n          dueDate  =  {operand}  // the deadline\n";
        var result = new ScreenplayCompiler().Parse(source, "clock.play");
        Assert.True(result.Success);
        var mapping = result.Value!.Modules.Single().Features.Single().Slices.Single().Commands.Single().Produces.Single().Mappings.Single();
        Assert.IsType(syntaxType, mapping.Source);
        var location = mapping.SourceLocation!;
        location.Path.ShouldEqual("clock.play");
        source.Split('\n')[location.Line - 1].Substring(location.Column - 1, mapping.SourceLength!.Value).ShouldEqual(operand);
    }
}
