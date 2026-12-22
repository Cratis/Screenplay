// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.Execution;

namespace Cratis.Screenplay.Semantics.for_SemanticModelCompiler;

public class when_compiling_with_a_specification_number_beyond_the_decimal_range : given.a_specification_refusal_compiler
{
    CompilationResult<SemanticCompilation> _result;
    SemanticCompilation _baseline;

    void Because()
    {
        var decimalSource = Source.Replace("amount Int", "amount Decimal", StringComparison.Ordinal);
        _baseline = Compile(decimalSource).Value!;
        _result = Compile(decimalSource
            .Replace("when Record amount = 10", "when Record amount = 79228162514264337593543950333", StringComparison.Ordinal)
            .Replace("then Recorded amount = 10", "then Recorded amount = 79228162514264337593543950333", StringComparison.Ordinal));
    }

    [Fact] void should_fail_compilation() => (_result.Success || _result.Value is not null).ShouldBeFalse();

    [Fact]
    void should_report_the_decimal_range_refusal()
    {
        var errors = _result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        errors.ShouldNotBeEmpty();
        errors.ShouldEachConformTo(diagnostic => diagnostic.Code == DiagnosticCodes.UnsupportedSemanticSyntax);
        var whenLine = Source.Split('\n').ToList().FindIndex(line => line.Contains("when Record amount = 10", StringComparison.Ordinal)) + 1;
        errors.ShouldContain(diagnostic => diagnostic.Location.Line == whenLine);
    }

    [Fact] void should_offer_the_opt_in_compilation() => _result.SpecificationRefusedValue.ShouldNotBeNull();
    [Fact] void should_remove_the_broken_specification() => Recording(_result.SpecificationRefusedValue!).Specifications.ShouldBeEmpty();
    [Fact] void should_record_the_refusal_diagnostic() => _result.SpecificationRefusedValue!.RefusedSpecifications.Single().Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.UnsupportedSemanticSyntax);
    [Fact] void should_execute_the_healthy_specification() => new SemanticSpecificationRunner().Run(_result.SpecificationRefusedValue!, Confirming(_baseline).Specifications.Single().Id).Passed.ShouldBeTrue();
}
