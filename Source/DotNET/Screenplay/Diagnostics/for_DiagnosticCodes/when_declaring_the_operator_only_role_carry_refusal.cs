// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Diagnostics.for_DiagnosticCodes;

public class when_declaring_the_operator_only_role_carry_refusal : Specification
{
    CompilerContractCatalog.DiagnosticFact _descriptor;

    void Because() => _descriptor = CompilerContractCatalog.Diagnostics.Single(fact => fact.Code == DiagnosticCodes.AssignableRoleCarriesOperatorOnlyRole);

    [Fact] void should_have_its_own_stable_code() => _descriptor.Code.ShouldEqual("PLAY1258");
    [Fact] void should_report_an_error() => _descriptor.Severities.ShouldContainOnly(DiagnosticSeverity.Error);
}
