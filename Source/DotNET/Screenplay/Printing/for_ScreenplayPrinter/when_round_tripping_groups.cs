// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_groups : Specification
{
    const string Source =
        """
        group Finance
          description "Works in finance"

        group Payroll

        policy FinanceOrAuditor
          require group "Finance" or role "Auditor"

        policy OutsidePayroll
          require not group "Payroll"
        """;

    string _printed;
    CompilationResult<ApplicationSyntax> _reparsed;

    void Because()
    {
        var compiler = new ScreenplayCompiler();
        var transported = (ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(compiler.Parse(Source).Value!));
        _printed = new ScreenplayPrinter().Print(transported);
        _reparsed = compiler.Compile(_printed);
    }

    [Fact] void should_print_the_declarations_and_conditions_in_canonical_form() => _printed.TrimEnd().ShouldEqual(Source);
    [Fact] void should_compile_what_it_prints() => _reparsed.Diagnostics.ShouldBeEmpty();
}
