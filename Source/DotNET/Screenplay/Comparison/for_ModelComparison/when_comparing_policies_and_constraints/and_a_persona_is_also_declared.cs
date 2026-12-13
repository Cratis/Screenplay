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

    [Fact] void should_report_the_address_keys_only_gap() => Section(ComparisonSectionKind.Declarations).Gaps.Select(gap => gap.Kind).ShouldContainOnly(ComparisonGapKind.AddressKeysOnly);
}
