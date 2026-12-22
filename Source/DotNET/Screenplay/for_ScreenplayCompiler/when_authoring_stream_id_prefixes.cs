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
    [InlineData("prefix \"p:\"", "A stream id prefix requires a streamId and nonempty Unicode NFC text without control characters.", 4, 5)]
    [InlineData("streamId Season\n    prefix \"p:\"\n    prefix \"q:\"", "Declare at most one 'prefix \"<text>\"'.", 6, 5)]
    [InlineData("streamId Season\n    prefix \"p:\"\n      invalid child", "This directive cannot have children.", 6, 7)]
    [InlineData("streamId Season\n    prefix \"e\u0301\"", "A stream id prefix requires a streamId and nonempty Unicode NFC text without control characters.", 5, 5)]
    void should_report_the_exact_diagnostic_for_an_invalid_prefix(string stream, string message, int line, int column) =>
        _compiler.Compile(Source + stream).Diagnostics.Select(diagnostic =>
            (diagnostic.Code, diagnostic.Severity, diagnostic.Message, diagnostic.Location.Line, diagnostic.Location.Column))
            .ShouldEqual([("PLAY1269", DiagnosticSeverity.Error, message, line, column)]);

    [Theory]
    [InlineData("streamId Season\n    prefix \"\"")]
    [InlineData("streamId Season\n    prefix p")]
    [InlineData("streamId Season\n    prefix \"p:\" \"q:\"")]
    [InlineData("streamId Season\n    prefix \"\\t\"")]
    [InlineData("streamId Season\n    prefix \"\\n\"")]
    [InlineData("streamId Season\n    prefix \"\u0085\"")]
    void should_refuse_an_invalid_prefix(string stream) =>
        _compiler.Compile(Source + stream).Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Severity))
            .ShouldEqual([(DiagnosticCodes.InvalidStreamIdPrefix, DiagnosticSeverity.Error)]);

    [Theory]
    [InlineData("String", true)]
    [InlineData("Uuid", false)]
    [InlineData("Int", false)]
    void should_suggest_a_prefix_only_for_a_text_key(string primitive, bool suggestsPrefix)
    {
        var source = Source.Replace("Season : String", $"Season : {primitive}", StringComparison.Ordinal) + "streamId Season" +
            Command.Replace("streamId = season", "streamId = \"saltEpd:\" + season", StringComparison.Ordinal);
        var diagnostic = _compiler.Compile(source).Diagnostics.Single(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidCommandStream);
        diagnostic.Message.Contains("Declare 'prefix \"<text>\"'", StringComparison.Ordinal).ShouldEqual(suggestsPrefix);
    }

    [Theory]
    [InlineData("", "\"\u0301x\"", false)]
    [InlineData("\n    prefix \"e\"", "\"\u0301x\"", true)]
    void should_check_the_canonical_stored_form_of_a_command_literal(string prefix, string literal, bool refused)
    {
        var source = Source + "streamId Season" + prefix + Command.Replace("= season", $"= {literal}", StringComparison.Ordinal);
        _compiler.Compile(source).Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidCommandStream).ShouldEqual(refused);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("\n    prefix \"e\"", true)]
    void should_check_the_canonical_stored_form_of_a_specification_literal(string prefix, bool refused)
    {
        const string specification = "\n        id String identifier\n        produces event Recorded\n          for id\n      specification History\n        when append Recorded\n          for \"id\"\n          stream Epd.Seasons\n            streamId = \"\u0301x\"\n        then Recorded";
        _compiler.Compile(Source + "streamId Season" + prefix + Command + specification).Diagnostics
            .Any(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidSpecificationStreamRoute).ShouldEqual(refused);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("\n    prefix \"x:\"", true)]
    void should_check_each_literal_composite_part_after_escaping(string prefix, bool refused)
    {
        const string parts = "streamId\n      first String\n      second String";
        var command = Command.Replace("streamId = season", "streamId\n            second = \"|\u0301\"\n            first = \"a\"", StringComparison.Ordinal);
        _compiler.Compile(Source + parts + prefix + command).Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidCommandStream).ShouldEqual(refused);
    }

    [Fact]
    void should_round_trip_a_prefix_with_an_escaped_quote()
    {
        var application = _compiler.Compile(Source + "prefix \"p\\\"|%:/\"\n    streamId\n      number String\n      year Season").Value!;
        var printed = new ScreenplayPrinter().Print(application);
        SyntaxJson.StructurallyEqual(application, _compiler.Parse(printed).Value!).ShouldBeTrue();
    }
}
