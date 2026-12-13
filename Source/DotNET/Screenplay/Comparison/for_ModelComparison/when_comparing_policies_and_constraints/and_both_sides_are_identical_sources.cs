// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Comparison.for_ModelComparison.when_comparing_policies_and_constraints;

public class and_both_sides_are_identical_sources : given.a_policy_and_constraint_model
{
    void Because() => _result = ModelComparison.Compare(Model(), Model());

    [Fact] void should_compare_declarations_completely() => Section(ComparisonSectionKind.Declarations).Complete.ShouldBeTrue();
    [Fact] void should_compare_members_completely() => Section(ComparisonSectionKind.Members).Complete.ShouldBeTrue();
    [Fact] void should_not_report_an_address_keys_only_gap() => _result.Sections.SelectMany(section => section.Gaps).Any(gap => gap.Kind == ComparisonGapKind.AddressKeysOnly).ShouldBeFalse();
    [Fact] void should_not_report_declaration_changes() => _result.Declarations.ShouldBeEmpty();
    [Fact] void should_not_report_member_changes() => _result.Members.ShouldBeEmpty();
}
