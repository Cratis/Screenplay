// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.for_PropertyOrder;
using Cratis.Screenplay.Workspaces.for_ScreenplayWorkspace.given;

namespace Cratis.Screenplay.Workspaces.for_PropertyOrder;

public class when_replacing_a_document : a_valid_workspace
{
    const string Reordered = "        dueOn Date\n        name String key";
    WorkspaceTransactionResult _result;
    SemanticRevision _before;

    void Because()
    {
        var document = Document("work", "Work.play", property_order_source.Source);
        Workspace = ScreenplayWorkspace.Create(property_order_source.Name, [document], property_order_source.Catalog, property_order_source.Options);
        _before = Workspace.Compilation.Value!.Model.Revision;
        _result = Workspace.Propose(Request(new ReplaceWorkspaceDocument
        {
            Document = document.Id,
            Bytes = Bytes(property_order_source.Source.Replace("        name String key\n        dueOn Date", Reordered, StringComparison.Ordinal))
        }));
    }

    [Fact]
    void should_recompile_the_new_order_with_the_same_options()
    {
        _result.Success.ShouldBeTrue();
        var workspace = _result.Workspace!;
        workspace.Options.ShouldEqual(property_order_source.Options);
        var compilation = workspace.Compilation.Value!;
        compilation.Options.ShouldEqual(workspace.Options);
        compilation.Model.Revision.ShouldNotEqual(_before);
        compilation.Model.SemanticVersion.ShouldEqual(SemanticVersion.V94);
        var task = property_order_source.Slices(compilation.Model).Single(slice => slice.Name == "Browse").ReadModels.Single();
        property_order_source.DeclaredNames(task).ShouldEqual(["dueOn", "name"]);
    }
}
