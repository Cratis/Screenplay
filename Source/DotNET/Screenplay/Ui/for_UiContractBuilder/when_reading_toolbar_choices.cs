// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Cratis.Screenplay.Ui.for_UiContractBuilder;

public class when_reading_toolbar_choices : Specification
{
    UiScreen _screen;

    void Because()
    {
        var compilation = new ScreenplayCompiler().Compile(Source());
        Assert.True(compilation.Success);
        var contract = UiContractBuilder.For(compilation.Value!, null, "Work");
        _screen = UiContractJson.Read(UiContractJson.Write(contract)).Screens.Single(screen => screen.Name == "Items");
    }

    [Fact] void should_supply_the_button_inputs_in_authored_order() => Assert.Equal<UiPropertyChoice>([
        new("related", "PickerRows", "name"), new("itemId", "PickerRows", "rowId")], _screen.Scene!.Toolbars.Single().Buttons.Single().Choices!);
    [Fact] void should_supply_the_action_item_input_on_that_invocation_only() => Assert.Equal<UiPropertyChoice?>([
        new("itemId", "PickerRows", "name"), null], _screen.Actions.Select(action => action.Choices?.Single()));
    [Fact] void should_keep_the_button_opening_its_command_screen() => _screen.Navigation.ShouldContainOnly([new UiNavigation("RetryDialog", "button") { Opens = "drawer" }]);

    static string Source([CallerFilePath] string path = "") => File.ReadAllText(Path.GetFullPath(Path.Combine(
        Path.GetDirectoryName(path)!, "../../../../Screenplay/Compiler/Conformance/property-choices.play")));
}
