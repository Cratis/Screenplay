// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Execution;

namespace Cratis.Screenplay.Semantics.for_PropertyOrder;

public class when_running_v1_source_specifications : Specification
{
    const string Source = """
        module Work
          feature Tasks
            slice StateChange Log
              command Allocate
                name String
                validate
                  name not empty message "A name is required"
                produces Logged
                  name = name
              command Record
                name String identifier
                produces Logged
                  for name
                  name = name
              event Logged
                name String
              specification RefuseAnEmptyNameBeforeAllocating
                when Allocate
                  name = ""
                then error "A name is required"
              specification WithoutAnAllocatedSource
                when Allocate
                  name = "Task"
                then Logged
                  name = "Task"
              specification RecordOnAnExplicitSource
                when Record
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

    [Fact]
    void should_keep_the_source_specification_results_when_promoted_to_v94()
    {
        var legacy = property_order_source.Compile(Source, record: false);
        var ordered = property_order_source.Compile(Source);
        legacy.Model.SemanticVersion.ShouldEqual(SemanticVersion.V1);
        ordered.Model.SemanticVersion.ShouldEqual(SemanticVersion.V94);

        var without = Run(legacy);
        var recorded = Run(ordered);
        without["RefuseAnEmptyNameBeforeAllocating"].Passed.ShouldBeTrue();
        var unsupported = without["WithoutAnAllocatedSource"].Execution as SemanticUnsupported;
        unsupported.ShouldNotBeNull();
        unsupported!.Capability.ShouldEqual(SemanticExecutionCapability.IdentityAllocation);
        without["RecordOnAnExplicitSource"].Passed.ShouldBeTrue();
        foreach (var (name, result) in without)
        {
            recorded[name].Passed.ShouldEqual(result.Passed);
            recorded[name].Failures.ToArray().ShouldEqual(result.Failures.ToArray());
            recorded[name].Execution.GetType().ShouldEqual(result.Execution.GetType());
        }
    }

    static Dictionary<string, SemanticSpecificationRun> Run(SemanticCompilation compilation)
    {
        var runner = new SemanticSpecificationRunner();
        return property_order_source.Slices(compilation.Model).SelectMany(slice => slice.Specifications)
            .ToDictionary(specification => specification.Name, specification => runner.Run(compilation, specification.Id));
    }
}
