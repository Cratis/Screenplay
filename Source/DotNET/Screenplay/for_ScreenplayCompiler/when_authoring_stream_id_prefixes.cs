// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.for_ScreenplayCompiler;

public class when_authoring_stream_id_prefixes : given.a_compiler
{
    const string Source = "concept Season : String\neventsource Epd\n  stream Seasons\n    ";
    const string Command = "\nmodule M\n  feature F\n    slice StateChange S\n      command RecordSeason\n        season Season\n        stream Epd.Seasons\n          streamId = season";

    [Theory]
    [InlineData("streamId Season\n    prefix \"saltEpd:\"", "saltEpd:")]
    [InlineData("prefix \"saltEpd:\"\n    streamId Season", "saltEpd:")]
    [InlineData("streamId Season\n    prefix \" \"", " ")]
    void should_accept_a_fixed_prefix_with_a_typed_key(string stream, string prefix)
    {
        var result = _compiler.Compile(Source + stream + Command);
        result.Diagnostics.ShouldBeEmpty();
        result.Value!.EventSources.Single().Streams.Single().Prefix.ShouldEqual(prefix);
    }

    [Theory]
    [InlineData("prefix \"p:\"")]
    [InlineData("streamId Season\n    prefix \"\"")]
    [InlineData("streamId Season\n    prefix p")]
    [InlineData("streamId Season\n    prefix \"p:\" \"q:\"")]
    [InlineData("streamId Season\n    prefix \"p:\"\n    prefix \"q:\"")]
    [InlineData("streamId Season\n    prefix \"p:\"\n      invalid child")]
    [InlineData("streamId Season\n    prefix \"e\u0301\"")]
    [InlineData("streamId Season\n    prefix \"\\t\"")]
    [InlineData("streamId Season\n    prefix \"\\n\"")]
    [InlineData("streamId Season\n    prefix \"\u0085\"")]
    void should_refuse_an_invalid_prefix(string stream) =>
        _compiler.Compile(Source + stream).Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Severity))
            .ShouldEqual([(DiagnosticCodes.InvalidStreamIdPrefix, DiagnosticSeverity.Error)]);

    [Fact]
    void should_round_trip_a_prefix_with_an_escaped_quote()
    {
        var application = _compiler.Compile(Source + "prefix \"p\\\"|%:/\"\n    streamId\n      number String\n      year Season").Value!;
        var printed = new ScreenplayPrinter().Print(application);
        SyntaxJson.StructurallyEqual(application, _compiler.Parse(printed).Value!).ShouldBeTrue();
    }
}
