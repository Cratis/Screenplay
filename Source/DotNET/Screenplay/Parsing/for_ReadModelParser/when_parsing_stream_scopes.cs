// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_ReadModelParser;

public class when_parsing_stream_scopes : Specification
{
    const string Source = """
        command reads protected
        eventsource Ledger
          stream Accounts
            streamId
              year String
              month String
        module M
          feature F
            slice StateView Read
              readmodel View
                stream Ledger.Accounts
                id String key
            slice StateChange Write
              command Change
                id String identifier
                year String
                month String
                reads View
                  stream Ledger.Accounts
                    streamId
                      year = year
                      month = month
        """;

    [Fact]
    void should_parse_a_per_stream_model_and_a_composite_read_route()
    {
        var compiler = new ScreenplayCompiler();
        var result = compiler.Parse(Source);
        result.Success.ShouldBeTrue();
        var application = result.Value!;
        var route = Slices(application).SelectMany(slice => slice.Commands).Single().Reads!.Single().Stream;
        route.ShouldNotBeNull();
        route!.StreamIdParts.Select(part => part.Property).ShouldEqual(["year", "month"]);
        var model = Slices(application).SelectMany(slice => slice.ReadModels ?? []).Single();
        model.Stream!.Stream.ShouldEqual("Accounts");
        model.Properties.Single().Name.ShouldEqual("id");
    }

    [Theory]
    [InlineData("Ledger.Missing")]
    [InlineData("Ledger.Accounts\n        stream Ledger.Accounts")]
    void should_reject_an_unknown_stream_or_a_repeated_read_model_stream(string route)
    {
        var source = Source.Replace("stream Ledger.Accounts\n        id", $"stream {route}\n        id", StringComparison.Ordinal);
        new ScreenplayCompiler().Compile(source).Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidCommandStream);
    }

    [Fact]
    void should_keep_a_qualified_stream_property_whose_type_has_no_source()
    {
        var source = Source.Replace("stream Ledger.Accounts\n        id", "stream External.Accounts\n        id", StringComparison.Ordinal);
        var model = Slices(new ScreenplayCompiler().Parse(source).Value!).SelectMany(slice => slice.ReadModels ?? []).Single();
        model.Stream.ShouldBeNull();
        model.Properties.Single(property => property.Name == "stream").Type.Name.ShouldEqual("External.Accounts");
    }

    [Fact]
    void should_report_ambiguity_when_a_readmodel_stream_is_also_a_property_type()
    {
        var source = Source.Replace("eventsource Ledger", "import Ledger.Accounts\ntype Accounts\n  label String\neventsource Ledger", StringComparison.Ordinal);
        var parsed = new ScreenplayCompiler().Parse(source);
        parsed.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.AmbiguousCommandStream);
        var model = Slices(parsed.Value!).SelectMany(slice => slice.ReadModels ?? []).Single();
        model.Stream.ShouldBeNull();
        model.StreamCandidates.Single().PropertyCandidate!.Type.Name.ShouldEqual("Ledger.Accounts");
    }

    [Fact]
    void should_reject_a_repeated_read_stream()
    {
        var source = Source.Replace("reads View\n", "reads View\n          stream Ledger\n", StringComparison.Ordinal);
        new ScreenplayCompiler().Parse(source).Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidCommandStream);
    }

    static IEnumerable<SliceSyntax> Slices(ApplicationSyntax syntax) => syntax.Modules.Single().Features.Single().Slices;
}
