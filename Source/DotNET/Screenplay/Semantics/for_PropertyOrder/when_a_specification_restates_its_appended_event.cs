// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Execution;

namespace Cratis.Screenplay.Semantics.for_PropertyOrder;

public class when_a_specification_restates_its_appended_event : Specification
{
    const string Source = """
        module Work
          feature Tasks
            slice StateChange Log
              command Record
                name String identifier
                produces Logged
                  for name
                  name = name
              event Logged
                name String
              specification RestatesTheAppendedEvent
                when append Logged
                  name = "Task"
                then Logged
                  name = "Task"
            slice StateView Browse
              readmodel Task
                name String
              query TaskByName => Task?
                by name String
              projection Tasks => Task
                from Logged key name
        """;

    SemanticSpecificationRun _without;
    SemanticSpecificationRun _recorded;

    void Because()
    {
        _without = Run(property_order_source.Compile(Source, record: false));
        _recorded = Run(property_order_source.Compile(Source));
    }

    [Fact] void should_pass_at_the_version_the_source_selects() => _without.Passed.ShouldBeTrue();
    [Fact] void should_only_compare_following_events_under_v94_rules() => _recorded.Failures.ToArray().ShouldEqual(["Expected 1 fact(s), got 0."]);

    static SemanticSpecificationRun Run(SemanticCompilation compilation) =>
        new SemanticSpecificationRunner().Run(
            SemanticExecutionPlan.Compile(compilation.Model).Plan!,
            property_order_source.Slices(compilation.Model).SelectMany(slice => slice.Specifications).Single().Id);
}
