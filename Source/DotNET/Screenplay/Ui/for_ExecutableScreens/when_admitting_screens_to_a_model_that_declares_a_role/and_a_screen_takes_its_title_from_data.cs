// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Ui.for_UiContractBuilder.given;

namespace Cratis.Screenplay.Ui.for_ExecutableScreens.when_admitting_screens_to_a_model_that_declares_a_role;

public class and_a_screen_takes_its_title_from_data : given.a_model_that_declares_a_role
{
    void Establish() => _workspace = WorkspaceWithRole(a_lending_model_with_screens.Source.Replace("title \"Book\"", "title \"Book\" from data CatalogEntry.title", StringComparison.Ordinal));

    void Because() => _admitted = ExecutableScreens.Admit(_workspace);

    [Fact] void should_admit_the_screens() => _admitted.Refusals.ShouldBeEmpty();
    [Fact] void should_keep_the_version_the_role_needs() => RoundTrippedModel().SemanticVersion.ShouldEqual(SemanticVersion.V78);
    [Fact] void should_keep_the_role() => RoundTrippedModel().Application.Roles.Single().Name.ShouldEqual("Librarian");
    [Fact] void should_keep_the_title_binding() => UiContractBuilder.For(RoundTrippedModel()).Screens.Single(screen => screen.Name == "BookDetails").TitleFrom!.Property.ShouldEqual("title");
}
