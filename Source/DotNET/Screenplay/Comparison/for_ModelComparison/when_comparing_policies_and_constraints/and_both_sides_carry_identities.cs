// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Comparison.for_ModelComparison.when_comparing_policies_and_constraints;

public class and_both_sides_carry_identities : given.a_policy_and_constraint_model
{
    void Because() => _result = ModelComparison.Compare(ComparedModel.WithIdentities(Model().Workspace), ComparedModel.WithIdentities(Model().Workspace));

    [Fact] void should_be_complete() => _result.Complete.ShouldBeTrue();
}
