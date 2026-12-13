// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.for_ScreenplayCompiler;

public class when_configuring_systems_for_a_rehearsal : given.a_compiler
{
    const string Source = """
        secret PartnerKey

        secret PartnerSandboxKey

        system PartnerApi
          setting baseUrl = "https://api.partner.com"
          setting baseUrl in Staging = "https://sandbox.partner.com"
          setting apiKey from secret PartnerKey
          setting apiKey in Staging from secret PartnerSandboxKey

        rehearsal Staging
        """;

    ApplicationSyntax _application;
    SystemSyntax _system;
    string _printed;

    // A rehearsal without access is reported as information only; these specifications are about its settings.
    static IEnumerable<Diagnostic> Problems(CompilationResult<ApplicationSyntax> result) => result.Diagnostics.Where(diagnostic => diagnostic.Severity != DiagnosticSeverity.Information);

    string[] Codes(string source) => [.. Problems(_compiler.Compile(source)).Select(diagnostic => diagnostic.Code)];

    void Because()
    {
        _application = _compiler.Compile(Source).Value!;
        _system = _application.Systems.Single();
        _printed = new ScreenplayPrinter().Print(_application);
    }

    [Fact] void should_report_nothing() => Problems(_compiler.Compile(Source)).ShouldBeEmpty();
    [Fact] void should_read_the_rehearsal_of_each_setting() => _system.Settings.Select(setting => setting.Rehearsal).ShouldEqual([null, "Staging", null, "Staging"]);
    [Fact] void should_read_the_rehearsal_literal() => _system.Settings.ElementAt(1).Value.ShouldEqual("https://sandbox.partner.com");
    [Fact] void should_read_the_rehearsal_secret() => _system.Settings.ElementAt(3).Secret.ShouldEqual("PartnerSandboxKey");
    [Fact] void should_print_the_rehearsal_back() => _printed.ShouldContain("setting apiKey in Staging from secret PartnerSandboxKey");
    [Fact] void should_round_trip() => Problems(_compiler.Compile(_printed)).ShouldBeEmpty();
    [Fact] void should_report_an_unknown_rehearsal() => Codes("system S\n  setting k in Staging = 1").ShouldContain(DiagnosticCodes.UnknownRehearsal);
    [Fact] void should_match_the_rehearsal_ignoring_case() => Codes("rehearsal Staging\nsystem S\n  setting k in staging = 1").ShouldBeEmpty();
    [Fact] void should_report_a_duplicate_mapping_in_one_rehearsal() => Codes("rehearsal Staging\nsystem S\n  setting k in Staging = 1\n  setting k in staging = 2").ShouldContain(DiagnosticCodes.DuplicateSystemSetting);
    [Fact] void should_refuse_a_rehearsal_without_a_value() => Codes("rehearsal Staging\nsystem S\n  setting k in Staging").ShouldContain(DiagnosticCodes.InvalidSystemDeclaration);
}
