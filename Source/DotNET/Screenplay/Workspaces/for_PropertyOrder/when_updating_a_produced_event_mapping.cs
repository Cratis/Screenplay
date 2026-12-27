// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using System.Text;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.for_PropertyOrder;
using Cratis.Screenplay.Workspaces.for_ScreenplayWorkspace.given;

namespace Cratis.Screenplay.Workspaces.for_PropertyOrder;

public class when_updating_a_produced_event_mapping : a_workspace_with_a_produced_mapping
{
    const string ConceptsAndView = """
        concept ProjectName : String
        module Views
          feature Names
            slice StateView Browse
              readmodel NameView
                name ProjectName key
                alias ProjectName
              query NameViews => NameView[]

        """;

    WorkspaceTransactionResult _result;

    void Because()
    {
        var concepts = WorkspaceDocument.Create("concepts", PortablePlayPath.Parse("application.play"), Encoding.UTF8.GetBytes(ConceptsAndView));
        _workspace = ScreenplayWorkspace.Create(
            "Projects",
            [_document, concepts],
            SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Projects")),
            property_order_source.Options);
        _result = _workspace.Propose(Request(_operation));
    }

    [Fact]
    void should_apply_the_mapping_and_keep_the_recorded_order()
    {
        _result.Conflicts.ShouldBeEmpty();
        _result.Success.ShouldBeTrue();
        _result.Workspace!.Compilation.Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V94);
    }
}
#endif
