// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics.for_SemanticConceptCheck;

public class when_checking_a_rule_literal_outside_the_decimal_range : given.a_declaration
{
    // The literal sits on the first rule's normalized line, so its refusal is a rule finding rather than a generation failure.
    static readonly SourceLocation _firstRuleLine = SourceLocation.Start with { Line = 2 };

    SemanticConceptCheckResult _result;

    void Because() => _result = SemanticConceptCheck.Check(
        Concept(
            "String",
            new("pattern", SourceLocation.Start) { Pattern = "ORD-#{7}" },
            new ValidationRuleSyntax(ValidationRuleSyntax.ConceptValue, ValidationRuleKind.Min, new LiteralExpressionSyntax(79228162514264337593543950336d, _firstRuleLine), null, SourceLocation.Start)),
        2026);

    [Fact] void should_refuse_the_literal_on_the_rule() => _result.Findings.ShouldContain(finding => finding.Code == DiagnosticCodes.UnsupportedSemanticSyntax && finding.Severity == DiagnosticSeverity.Error && finding.Target == SemanticConceptFindingTarget.Rule && finding.RuleIndex == 0);
    [Fact] void should_not_return_a_placeholder_concept() => _result.Concept.ShouldBeNull();
    [Fact] void should_not_prove_any_rule() => _result.Proofs.ShouldBeEmpty();
}
