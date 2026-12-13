// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Comparison.for_ModelComparison.when_comparing_policies_and_constraints;

public class and_a_policy_is_renamed : given.a_policy_and_constraint_model
{
    void Because() => _result = ModelComparison.Compare(
        ComparedModel.WithIdentities(Model().Workspace),
        ComparedModel.WithIdentities(Model(Source.Replace("Access", "CanRegister", StringComparison.Ordinal)).Workspace));

    [Fact] void should_report_only_removal_and_addition_for_the_policy() => _result.Declarations.Where(change => change.Declaration.Kind == "Policy").Select(change => change.Change).ShouldContainOnly(DeclarationChangeKind.Removed, DeclarationChangeKind.Added);
    [Fact] void should_report_a_semantic_change() => _result.HasSemanticChange.ShouldEqual(true);
}
