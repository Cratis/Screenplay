// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Files;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Parsing.for_ScreenplayParser;

public class when_parsing_a_default_locale : Specification
{
    const string Model = "module M\n  feature F\n    slice StateChange S\n      command Submit\n        value String\n";

    [Theory]
    [InlineData("en")]
    [InlineData("nb")]
    [InlineData("nb-NO")]
    [InlineData("en-GB")]
    [InlineData("zh-Hant-TW")]
    [InlineData("en-US-u-ca-gregory")]
    [InlineData("de-CH-1996")]
    [InlineData("x-internal")]
    [InlineData("en-X-acme")]
    [InlineData("en-x-acme")]
    [InlineData("en-aaa-bbb-ccc-419-0-aa-x-a")]
    public void should_keep_the_declared_tag_as_written(string tag)
    {
        var parsed = new ScreenplayCompiler().Parse($"default locale {tag}\n{Model}");
        parsed.Diagnostics.ShouldBeEmpty();
        parsed.Value!.DefaultLocale!.Tag.ShouldEqual(tag);
    }

    [Fact]
    void should_leave_a_silent_model_without_a_default_locale()
    {
        var parsed = new ScreenplayCompiler().Parse(Model);
        parsed.Diagnostics.ShouldBeEmpty();
        parsed.Value!.DefaultLocale.ShouldBeNull();
        SyntaxJson.Serialize(parsed.Value!).TryGetProperty("defaultLocale", out _).ShouldBeFalse();
        new ScreenplayPrinter().Print(parsed.Value!).ShouldNotContain("default locale");
    }

    [Theory]
    [InlineData("default locale")]
    [InlineData("default locale \"nb\"")]
    [InlineData("default locale n")]
    [InlineData("default locale nb_NO")]
    [InlineData("default locale nb-")]
    [InlineData("default locale 12")]
    [InlineData("default locale nb en")]
    [InlineData("default locale en-US-GB")]
    [InlineData("default locale en--US")]
    [InlineData("default locale toolonglanguage")]
    [InlineData("default locale i-klingon")]
    [InlineData("default locale ZH-Min-nan")]
    [InlineData("default locale en-a")]
    [InlineData("default locale en-a-bb-a-cc")]
    [InlineData("default locale en-a-bb-A-cc")]
    [InlineData("default locale de-1996-1996")]
    [InlineData("default locale sl-rozaj-Rozaj")]
    [InlineData("default locale en-aaa-bbb-ccc-ddd")]
    [InlineData("default locale x")]
    [InlineData("default locale nb\ndefault locale en")]
    public void should_refuse_a_malformed_or_repeated_declaration_where_it_stands(string source)
    {
        var parsed = new ScreenplayCompiler().Parse(source);
        var refusal = parsed.Diagnostics.Single(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidDefaultLocaleDeclaration);
        refusal.Severity.ShouldEqual(DiagnosticSeverity.Error);
        refusal.Location.Line.ShouldEqual(source.Split('\n').Length);
        refusal.Location.Column.ShouldEqual(1);
    }

    [Theory]
    [InlineData("default\u0085locale nb")]
    [InlineData("default locale\u0085nb")]
    [InlineData("default\tlocale\tnb")]
    [InlineData("default locale nb\u0085")]
    public void should_accept_directive_whitespace(string source)
    {
        var parsed = new ScreenplayCompiler().Parse(source);
        parsed.Diagnostics.ShouldBeEmpty();
        parsed.Value!.DefaultLocale!.Tag.ShouldEqual("nb");
    }

    [Theory]
    [InlineData("default\uFEFFlocale nb", DiagnosticCodes.UnknownTopLevelConstruct)]
    [InlineData("default locale\uFEFFnb", DiagnosticCodes.UnknownTopLevelConstruct)]
    [InlineData("default locale nb\uFEFF", DiagnosticCodes.InvalidDefaultLocaleDeclaration)]
    public void should_not_treat_fe_ff_as_whitespace(string source, string code)
    {
        var parsed = new ScreenplayCompiler().Parse(source);
        parsed.Diagnostics.Single().Code.ShouldEqual(code);
        parsed.Value!.DefaultLocale.ShouldBeNull();
    }

    [Theory]
    [InlineData("  unexpected")]
    [InlineData("\u0085unexpected")]
    [InlineData(" \uFEFF")]
    public void should_refuse_an_indented_body_without_consuming_the_next_declaration(string body)
    {
        var parsed = new ScreenplayCompiler().Parse($"default locale nb\n{body}\nconcept Title : String\n");
        var diagnostic = parsed.Diagnostics.Single();
        diagnostic.Code.ShouldEqual(DiagnosticCodes.InvalidDefaultLocaleDeclaration);
        diagnostic.Location.Line.ShouldEqual(1);
        parsed.Value!.DefaultLocale.ShouldBeNull();
        parsed.Value.Concepts.Single().Name.ShouldEqual("Title");
    }

    [Fact]
    void should_refuse_a_default_locale_in_a_placed_document()
    {
        var parsed = new ScreenplayCompiler().Parse("default locale nb", "fragment.play", new PlayPlacement(["M"]));
        parsed.Diagnostics.Single().Code.ShouldEqual(DiagnosticCodes.UnexpectedInPlacedFile);
        parsed.Value!.DefaultLocale.ShouldBeNull();
    }

    [Fact]
    void should_round_trip_through_the_printer_and_the_syntax_json()
    {
        var compiler = new ScreenplayCompiler();
        var parsed = compiler.Parse($"default locale nb-NO\n{Model}").Value!;
        var printed = new ScreenplayPrinter().Print(parsed);
        var reparsed = compiler.Parse(printed);
        reparsed.Diagnostics.ShouldBeEmpty();
        reparsed.Value!.DefaultLocale!.Tag.ShouldEqual("nb-NO");
        new ScreenplayPrinter().Print(reparsed.Value!).ShouldEqual(printed);
        ((ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(parsed))).DefaultLocale!.Tag.ShouldEqual("nb-NO");
    }
}
