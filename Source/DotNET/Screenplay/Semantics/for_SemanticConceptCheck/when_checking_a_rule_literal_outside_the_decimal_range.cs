// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticConceptCheck;

public class when_checking_a_rule_literal_outside_the_decimal_range : given.a_declaration
{
    SemanticConceptCheckResult _result;

    void Because() => _result = SemanticConceptCheck.Check(
        Concept("String", new("sequence", SourceLocation.Start) { Pattern = "ORD-#{7}" }, Rule(ValidationRuleKind.Min, 79228162514264337593543950336d)),
        2026);

    [Fact] void should_refuse_the_literal() => _result.Findings.ShouldContain(finding => finding.Code == DiagnosticCodes.UnsupportedSemanticSyntax && finding.Severity == DiagnosticSeverity.Error);
    [Fact] void should_not_return_a_placeholder_concept() => _result.Concept.ShouldBeNull();
    [Fact] void should_not_prove_any_rule() => _result.Proofs.ShouldBeEmpty();
}
