// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Parsing.for_PropertyChoices;

public class when_compiling_host_choices
{
    const string ItemChoice = "choose itemId from query PickerRows show name";
    const string ButtonChoice = "choose related from query PickerRows show name";

    [Fact]
    void should_round_trip_the_button_and_action_item_choices_through_the_shared_syntax()
    {
        var compiler = new ScreenplayCompiler();
        var parsed = compiler.Parse(Source());
        Assert.True(parsed.Success);
        var transported = (ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(parsed.Value!));
        var printed = new ScreenplayPrinter().Print(transported);
        var printedPath = Fixture("property-choices.printed.txt");
        var regenerating = Environment.GetEnvironmentVariable("SCREENPLAY_REGENERATE_PRINTED_PROPERTY_CHOICES") == "1";
        if (regenerating) File.WriteAllText(printedPath, printed);
        Assert.False(regenerating, "Review the canonical print and rerun without SCREENPLAY_REGENERATE_PRINTED_PROPERTY_CHOICES.");
        var reparsed = compiler.Parse(File.ReadAllText(printedPath));
        Assert.True(reparsed.Success);
        Assert.True(SyntaxJson.StructurallyEqual(parsed.Value!, reparsed.Value!));
        Assert.True(SyntaxJson.StructurallyEqual(parsed.Value!, compiler.Parse(printed).Value!));
    }

    [Fact]
    void should_keep_the_host_choice_instead_of_filling_the_input_from_a_nominal_row_key_without_warning()
    {
        var compiled = Compile(Source());
        var resolved = ScreenActionSubjects.Resolve(compiled.Value!);
        Assert.DoesNotContain(compiled.Diagnostics.Concat(resolved.Diagnostics), diagnostic => diagnostic.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning);
        var items = Toolbar(resolved.Value!).Items.ToArray();
        Assert.DoesNotContain(items[0].Parameters, parameter => parameter.Name == "itemId");
        Assert.Contains(items[1].Parameters, parameter => parameter.Name == "itemId" && parameter.Binding.Path == "item.rowId");
    }

    [Fact]
    void should_keep_the_host_query_explicit_in_effective_syntax_when_the_command_form_offers_a_different_query()
    {
        // Decision 0111's document-level default is not implemented. The command form is the shipped fallback.
        var resolved = ScreenActionSubjects.Resolve(Compile(Source()).Value!).Value!;
        Assert.Equal("FormRows", resolved.Modules.Single().Forms!.Single().Fields.Single().Choices!.Query);
        Assert.Equal("PickerRows", Toolbar(resolved).Items.First().Choices.Single().Query);
        Assert.Equal("PickerRows", Toolbar(resolved).Buttons.Single().Choices.Single(choice => choice.Property == "itemId").Query);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_transport_choices_only_on_hosts_that_declare_them(bool effective)
    {
        var authored = Compile(Source()).Value!;
        var application = effective ? ScreenActionSubjects.Resolve(authored).Value! : authored;
        var transport = SyntaxJson.Serialize(Toolbar(application));
        Assert.Equal(2, transport.GetProperty("buttons")[0].GetProperty("choices").GetArrayLength());
        Assert.Equal(1, transport.GetProperty("items")[0].GetProperty("choices").GetArrayLength());
        Assert.False(transport.GetProperty("items")[1].TryGetProperty("choices", out _));
    }

    [Theory]
    [InlineData(ButtonChoice, "choose related from query PickerRows", "PLAY0760")]
    [InlineData(ItemChoice, "choose itemId from query PickerRows", "PLAY0103")]
    [InlineData(ButtonChoice, ButtonChoice + "\n            " + ButtonChoice, "PLAY0760")]
    [InlineData(ItemChoice, ItemChoice + "\n            " + ItemChoice, "PLAY0103")]
    [InlineData("slice RetryItem opens drawer", "runs close", "PLAY0760")]
    [InlineData("action Retry for item", "navigate to Items", "PLAY0103")]
    [InlineData("action Retry for item", "dialog RetryDialog", "PLAY0103")]
    [InlineData(ButtonChoice, "choose missing from query PickerRows show name", "PLAY1228")]
    [InlineData(ItemChoice, "choose generatedId from query PickerRows show name", "PLAY1228")]
    [InlineData(ItemChoice, ItemChoice + "\n            parameter itemId from item.rowId", "PLAY1229")]
    [InlineData(ButtonChoice, "choose related from query Missing show name", "PLAY0196")]
    [InlineData("query PickerRows => Row[]", "query PickerRows => Row", "PLAY0913")]
    [InlineData(ButtonChoice, "choose related from query PickerRows show missing", "PLAY0913")]
    [InlineData("rowId ItemId key", "rowId ItemId", "PLAY0913")]
    [InlineData("rowId ItemId key", "rowId Uuid key", "PLAY0913")]
    [InlineData("rowId ItemId key", "rowId ItemId key\n        secondId ItemId key", "PLAY0913")]
    [InlineData("filter search String optional", "filter search String", "PLAY0913")]
    [InlineData("filter search String optional", "by search String", "PLAY0913")]
    void should_report_the_choice_error(string original, string replacement, string code)
    {
        var compiled = Compile(Source().Replace(original, replacement, StringComparison.Ordinal));
        Assert.Contains(compiled.Diagnostics, diagnostic => diagnostic.Code == code && diagnostic.Severity == DiagnosticSeverity.Error);
    }

    static CompilationResult<ApplicationSyntax> Compile(string source) => new ScreenplayCompiler().Compile(source);

    static ScreenToolbarSyntax Toolbar(ApplicationSyntax application) => application.Modules.Single().Features.Single().Slices.Last()
        .Screens.Single().Directives.OfType<ScreenToolbarSyntax>().Single();

    static string Source() => File.ReadAllText(Fixture("property-choices.play"));

    static string Fixture(string name, [CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "../../../../Screenplay/Compiler/Conformance", name));
}
