// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;

namespace Cratis.Screenplay.Ui.for_ExecutableScreens.when_admitting_screens_to_a_model_that_declares_a_role;

public class and_a_screen_fixes_a_data_filter : given.a_model_that_declares_a_role
{
    void Establish() => _workspace = WorkspaceWithRole("""
        module Projects
          feature Tracking
            slice StateView ListProjects
              readmodel ProjectView
                projectId Uuid key
                archived Bool
              query ListProjects => observable ProjectView[]
                filter archived Bool optional
              screen Projects
                data ProjectView[] via query ListProjects
                  filter archived = false
        """);

    void Because() => _admitted = ExecutableScreens.Admit(_workspace);

    [Fact] void should_admit_the_screens() => _admitted.Refusals.ShouldBeEmpty();
    [Fact] void should_keep_the_version_the_role_needs() => RoundTrippedModel().SemanticVersion.ShouldEqual(SemanticVersion.V78);
    [Fact] void should_keep_the_role() => RoundTrippedModel().Application.Roles.Single().Name.ShouldEqual("Librarian");
    [Fact] void should_keep_the_filter() => UiContractBuilder.For(RoundTrippedModel()).Screens.Single().Data.Single().Filters!.Single().Argument.ShouldEqual("archived");
}
