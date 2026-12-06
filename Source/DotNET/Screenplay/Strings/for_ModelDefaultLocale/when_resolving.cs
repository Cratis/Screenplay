// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Strings.for_ModelDefaultLocale;

public class when_resolving : Specification
{
    static readonly string[] Locales = ["en", "nb"];

    static ApplicationSyntax Model(string preamble) =>
        new ScreenplayCompiler().Parse($"// The shop\n{preamble}concept Title : String\n").Value!;

    [Theory]
    [InlineData(null)]
    [InlineData("nb")]
    [InlineData("NB")]
    public void should_let_the_declaration_decide(string? hostDefault)
    {
        var resolved = ModelDefaultLocale.Resolve(Model("default locale nb\n"), Locales, hostDefault);
        resolved.Success.ShouldBeTrue();
        resolved.Locale.ShouldEqual("nb");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("en")]
    [InlineData("fr")]
    public void should_leave_a_silent_model_to_the_host(string? hostDefault)
    {
        var resolved = ModelDefaultLocale.Resolve(Model(string.Empty), Locales, hostDefault);
        resolved.Success.ShouldBeTrue();
        resolved.Diagnostics.ShouldBeEmpty();
        resolved.Locale.ShouldEqual(hostDefault);
    }

    [Fact]
    void should_answer_the_spelling_the_strings_file_carries()
    {
        var files = new[] { new StringsFileReference("/model/shop.en.strings", "shop.en.strings"), new StringsFileReference("/model/shop.nb-NO.strings", "shop.nb-NO.strings") };
        ModelDefaultLocale.Resolve(Model("default locale nb-no\n"), files).Locale.ShouldEqual("nb-NO");
    }

    [Theory]
    [InlineData("nb-no", "nb-NO", "NB-no", "NB-no")]
    [InlineData("nb-no", "NB-no", "nb-NO", "NB-no")]
    [InlineData("nb-NO", "NB-no", "nb-NO", "nb-NO")]
    [InlineData("nb-NO", "nb-NO", "NB-no", "nb-NO")]
    public void should_prefer_an_exact_match_then_ordinal_spelling_in_either_order(string declared, string first, string second, string expected)
    {
        var resolved = ModelDefaultLocale.Resolve(Model($"default locale {declared}\n"), new[] { first, second });
        resolved.Success.ShouldBeTrue();
        resolved.Locale.ShouldEqual(expected);
    }

    [Theory]
    [InlineData("fr", null)]
    [InlineData("nb-NO", null)]
    [InlineData("fr", "fr")]
    public void should_refuse_a_declared_locale_no_strings_file_carries(string declared, string? hostDefault)
    {
        var resolved = ModelDefaultLocale.Resolve(Model($"default locale {declared}\n"), Locales, hostDefault);
        resolved.Success.ShouldBeFalse();
        resolved.Locale.ShouldBeNull();
        var refusal = resolved.Diagnostics.Single();
        refusal.Code.ShouldEqual(DiagnosticCodes.UnknownDefaultLocale);
        refusal.Location.Line.ShouldEqual(2);
    }

    [Fact]
    void should_refuse_a_host_default_that_disagrees_with_the_declaration()
    {
        var resolved = ModelDefaultLocale.Resolve(Model("default locale nb\n"), Locales, "en");
        resolved.Success.ShouldBeFalse();
        resolved.Locale.ShouldBeNull();
        var refusal = resolved.Diagnostics.Single();
        refusal.Code.ShouldEqual(DiagnosticCodes.ConflictingDefaultLocale);
        refusal.Severity.ShouldEqual(DiagnosticSeverity.Error);
        refusal.Location.Line.ShouldEqual(2);
    }
}
