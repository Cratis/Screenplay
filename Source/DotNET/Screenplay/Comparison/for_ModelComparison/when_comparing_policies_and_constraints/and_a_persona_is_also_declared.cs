// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Comparison.for_ModelComparison.when_comparing_policies_and_constraints;

public class and_a_persona_is_also_declared : given.a_policy_and_constraint_model
{
    void Because()
    {
        var model = Model($"persona Registrar\n  description \"Registers projects\"\n{Source}");
        _result = ModelComparison.Compare(model, model);
    }

    [Fact] void should_not_report_an_address_keys_only_gap() => _result.Sections.SelectMany(section => section.Gaps).Any(gap => gap.Kind == ComparisonGapKind.AddressKeysOnly).ShouldBeFalse();
    [Fact] void should_not_report_declaration_changes() => _result.Declarations.ShouldBeEmpty();
}
