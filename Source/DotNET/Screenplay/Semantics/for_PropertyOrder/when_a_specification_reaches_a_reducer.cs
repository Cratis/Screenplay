// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Execution;

namespace Cratis.Screenplay.Semantics.for_PropertyOrder;

public class when_a_specification_reaches_a_reducer : Specification
{
    const string Source = """
        module Accounts
          feature Balances
            slice StateChange Deposits
              command Deposit
                account String identifier
                produces AmountDeposited
                  for account
                  account = account
              event AmountDeposited
                account String
              specification DepositOnlyAppends
                when Deposit
                  account = "Savings"
                then AmountDeposited
                  account = "Savings"
            slice StateView BalanceView
              readmodel Balance
                account String
              query BalanceByAccount => Balance?
                by account String
              reducer BalanceReducer => Balance
                on AmountDeposited
                  file Reducers/Deposited.cs
        """;

    SemanticSpecificationRun _without;
    SemanticSpecificationRun _recorded;

    void Because()
    {
        _without = Run(property_order_source.Compile(Source, record: false));
        _recorded = Run(property_order_source.Compile(Source));
    }

    [Fact] void should_pass_at_the_version_the_source_selects() => _without.Passed.ShouldBeTrue();
    [Fact] void should_need_a_body_provider_under_v94_rules() => (_recorded.Execution is SemanticUnsupported).ShouldBeTrue();

    static SemanticSpecificationRun Run(SemanticCompilation compilation) =>
        new SemanticSpecificationRunner().Run(
            SemanticExecutionPlan.Compile(compilation.Model).Plan!,
            property_order_source.Slices(compilation.Model).SelectMany(slice => slice.Specifications).Single().Id);
}
