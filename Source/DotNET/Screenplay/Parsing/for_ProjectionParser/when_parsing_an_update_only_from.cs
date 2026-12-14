// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Parsing.for_ProjectionParser;

public class when_parsing_an_update_only_from
{
    const string Root = "projection InvoiceBalance\n";
    const string Header = "  from PaymentRecorded key invoiceId";
    const string Mapping = "\n    paid = amount\n";

    [Fact]
    void should_round_trip_the_update_only_handler()
    {
        var compiler = new ScreenplayCompiler();
        var compiled = compiler.CompileProjection(Root + Header + " update only" + Mapping);
        compiled.Diagnostics.ShouldBeEmpty();
        var projection = compiled.Value!;
        var from = projection.Blocks.OfType<FromSyntax>().Single();
        SyntaxJson.Serialize(from).GetProperty("updateOnly").GetBoolean().ShouldBeTrue();
        var printed = new ScreenplayPrinter().Print(projection);
        var reparsed = compiler.CompileProjection(printed);
        reparsed.Diagnostics.ShouldBeEmpty();
        SyntaxJson.StructurallyEqual(projection, reparsed.Value!).ShouldBeTrue();
    }

    [Fact]
    void should_omit_the_flag_from_an_ordinary_handler()
    {
        var compiled = new ScreenplayCompiler().CompileProjection(Root + Header + Mapping);
        compiled.Diagnostics.ShouldBeEmpty();
        var from = compiled.Value!.Blocks.OfType<FromSyntax>().Single();
        SyntaxJson.Serialize(from).TryGetProperty("updateOnly", out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("  from PaymentRecorded, PaymentReversed key invoiceId update only\n    paid = amount")]
    [InlineData("  from PaymentRecorded update only\n    paid = amount")]
    [InlineData(Header + " update only\n    key invoiceId\n    paid = amount")]
    [InlineData(Header + " update only\n    parent $eventSourceId\n    paid = amount")]
    [InlineData("  from PaymentRecorded key $eventSourceId update only\n    paid = amount")]
    [InlineData("  from PaymentRecorded key $eventContext.eventSourceId update only\n    paid = amount")]
    [InlineData("  from PaymentRecorded key $causedBy update only\n    paid = amount")]
    void should_require_a_single_event_with_only_an_inline_payload_key(string body) =>
        new ScreenplayCompiler().CompileProjection(Root + body).Diagnostics.Select(diagnostic => diagnostic.Code).ShouldEqual(["PLAY1238"]);

    [Fact]
    void should_refuse_two_from_handlers_for_one_event_in_the_same_scope() =>
        new ScreenplayCompiler().CompileProjection(Root + Header + " update only" + Mapping + Header + Mapping).Diagnostics
            .Select(diagnostic => diagnostic.Code).ShouldEqual(["PLAY0801"]);

    [Theory]
    [InlineData("children payments identified by invoiceId")]
    [InlineData("nested balance")]
    void should_refuse_the_handler_in_a_non_root_projection_scope(string scope) =>
        new ScreenplayCompiler().CompileProjection(Root + $"  {scope}\n  {Header} update only\n      paid = amount").Diagnostics
            .Select(diagnostic => diagnostic.Code).ShouldEqual(["PLAY1239"]);
}
