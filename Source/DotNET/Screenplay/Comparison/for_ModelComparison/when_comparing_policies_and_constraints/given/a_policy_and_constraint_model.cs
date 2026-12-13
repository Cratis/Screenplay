// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Comparison.for_ModelComparison.when_comparing_policies_and_constraints.given;

public class a_policy_and_constraint_model : Specification
{
    protected const string Source = """
        policy Access
          require authenticated
        module Projects
          authorize Access
          feature Registration
            slice StateChange Register
              event Registered
                name String
              constraint UniqueName
                unique name on Registered
                message "Name already registered"
        """;

    protected ModelDifference _result = null!;

    protected static ComparedModel Model(string source = Source) =>
        ComparedModel.FromSources("Projects", new Dictionary<string, string> { ["application.play"] = source });

    protected ComparisonSection Section(ComparisonSectionKind kind) => _result.Sections.Single(section => section.Section == kind);
}
