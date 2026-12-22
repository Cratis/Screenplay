// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_unmatched_join_fallback : Specification
{
    const string Source = """
        projection Audit => AuditModel
          all
            include unmatched joins // Keep counting when a join misses.
            count eventCount
        """;

    readonly ScreenplayCompiler _compiler = new();
    ProjectionSyntax _projection;
    string _printed;
    CompilationResult<ProjectionSyntax> _roundTrip;

    void Establish() => _projection = _compiler.CompileProjection(Source).Value!;

    void Because()
    {
        _printed = new ScreenplayPrinter().Print(_projection);
        _roundTrip = _compiler.CompileProjection(_printed);
    }

    [Fact] void should_parse_the_directive() => _projection.Blocks.OfType<AllSyntax>().Single().IncludeUnmatchedJoins.ShouldBeTrue();
    [Fact] void should_keep_the_directive() => _roundTrip.Value!.Blocks.OfType<AllSyntax>().Single().IncludeUnmatchedJoins.ShouldBeTrue();
    [Fact] void should_keep_the_comment_with_the_directive_after_the_mappings() => _printed.ReplaceLineEndings("\n").ShouldContain("count eventCount\n    include unmatched joins // Keep counting when a join misses.");
}
