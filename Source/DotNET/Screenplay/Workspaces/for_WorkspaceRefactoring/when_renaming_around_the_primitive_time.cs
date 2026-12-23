// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_around_the_primitive_time : given.a_refactoring_workspace
{
    WorkspaceAuthoringResult _into;
    WorkspaceAuthoringResult _away;
    WorkspaceAuthoringResult _awayFromConceptBase;

    void Because()
    {
        Workspace = Model("opensAt Time\n        closesAt Moment", "Moment");
        _into = Workspace.ProposeRename(Rename<ConceptSyntax>("Moment", "Time"));
        Workspace = Model("closesAt Time", "Time");
        _away = Workspace.ProposeRename(Rename<ConceptSyntax>("Time", "Moment"));
        Workspace = Model("closesAt Opening", "Time", "concept Opening : Time");
        _awayFromConceptBase = Workspace.ProposeRename(Rename<ConceptSyntax>("Time", "Moment"));
    }

    [Fact] void should_refuse_capturing_uses_of_the_primitive() => _into.Accepted.ShouldBeFalse();
    [Fact] void should_say_what_would_be_captured() => _into.Conflicts.Single().Message.ShouldContain("primitive 'Time'");
    [Fact] void should_rename_a_declared_time_away() => _away.Accepted.ShouldBeTrue();

    [Fact] void should_refuse_freeing_a_concept_base_for_the_primitive() => _awayFromConceptBase.Accepted.ShouldBeFalse();
    [Fact] void should_name_the_concept_base() => _awayFromConceptBase.Conflicts.Single().Message.ShouldContain("concept base 'Time'");

    ScreenplayWorkspace Model(string members, string concept, string another = "") => ScreenplayWorkspace.Create("Shop",
        [Document("model", "application.play", $"""
            concept {concept} : String
            {another}
            module Shop
              feature Orders
                slice StateChange PlaceOrder
                  command PlaceOrder
                    orderId Uuid identifier
                    {members}
                    produces OrderPlaced
                      orderId = orderId
                  event OrderPlaced
                    orderId Uuid
            """)],
        SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Shop")));
}
