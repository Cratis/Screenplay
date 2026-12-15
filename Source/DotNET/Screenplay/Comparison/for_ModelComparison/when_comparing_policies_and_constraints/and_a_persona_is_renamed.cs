// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Comparison.for_ModelComparison.when_comparing_policies_and_constraints;

public class and_a_persona_is_renamed : given.a_policy_and_constraint_model
{
    const string Persona = "persona Registrar\n  description \"Registers projects\"\n";

    void Because() => _result = ModelComparison.Compare(
        ComparedModel.WithIdentities(Model(Persona + Source).Workspace),
        ComparedModel.WithIdentities(Model(Persona.Replace("Registrar", "Clerk", StringComparison.Ordinal) + Source).Workspace));

    [Fact] void should_report_only_removal_and_addition_for_the_persona() => _result.Declarations.Where(change => change.Declaration.Kind == "Persona").Select(change => change.Change).ShouldContainOnly(DeclarationChangeKind.Removed, DeclarationChangeKind.Added);
    [Fact] void should_report_a_semantic_change() => _result.HasSemanticChange.ShouldEqual(true);
}
