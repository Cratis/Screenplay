// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization;
using Cratis.Screenplay.Ui;
using Cratis.Screenplay.Ui.for_UiContractBuilder.given;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Semantics.for_PropertyOrder;

public class when_admitting_screens : a_lending_model_with_screens
{
    SemanticCompilation _ordered;
    ExecutableScreensResult _admitted;

    void Because()
    {
        var workspace = ScreenplayWorkspace.Create(Workspace.ApplicationName, Workspace.Documents, Workspace.IdentityCatalog, property_order_source.Options);
        _ordered = workspace.Compilation.Value!;
        _admitted = ExecutableScreens.Admit(workspace);
    }

    [Fact]
    void should_retain_recorded_orders_when_adding_screens()
    {
        _admitted.Success.ShouldBeTrue();
        var compilation = _admitted.Compilation!;
        compilation.Options.ShouldEqual(_ordered.Options);
        var read = SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(compilation.Model));
        read.SemanticVersion.ShouldEqual(SemanticVersion.V94);
        property_order_source.Slices(read).SelectMany(slice => slice.Screens).ShouldNotBeEmpty();
        var expected = property_order_source.Slices(_ordered.Model).SelectMany(slice => slice.ReadModels).ToDictionary(model => model.Id);
        foreach (var readModel in property_order_source.Slices(read).SelectMany(slice => slice.ReadModels))
        {
            readModel.PropertyOrder.ToArray().ShouldEqual(expected[readModel.Id].PropertyOrder.ToArray());
        }
    }
}
