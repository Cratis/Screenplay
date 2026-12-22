// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Files;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_ScreenplayParser;

public class when_parsing_command_reads : Specification
{
    [Theory]
    [InlineData("command reads protected", CommandReadMode.Protected)]
    [InlineData("command  reads  protected // decision consistency", CommandReadMode.Protected)]
    [InlineData("command reads legacy", CommandReadMode.Legacy)]
    [InlineData("command  reads  legacy // explicit opt-out", CommandReadMode.Legacy)]
    public void should_parse_the_explicit_root_mode(string source, CommandReadMode mode)
    {
        var parsed = new ScreenplayCompiler().Parse(source);
        parsed.Success.ShouldBeTrue();
        parsed.Value!.CommandReadMode.ShouldEqual(mode);
    }

    [Theory]
    [InlineData("protected", "protected", CommandReadMode.Protected)]
    [InlineData("protected", "legacy", CommandReadMode.Protected)]
    [InlineData("legacy", "protected", CommandReadMode.Legacy)]
    [InlineData("legacy", "legacy", CommandReadMode.Legacy)]
    public void should_refuse_only_the_second_declaration(string first, string second, CommandReadMode mode)
    {
        var parsed = new ScreenplayCompiler().Parse($"command reads {first}\ncommand reads {second}");
        parsed.Success.ShouldBeFalse();
        var diagnostic = parsed.Diagnostics.Single();
        diagnostic.Code.ShouldEqual(DiagnosticCodes.InvalidCommandReadsDeclaration);
        diagnostic.Severity.ShouldEqual(DiagnosticSeverity.Error);
        diagnostic.Location.Line.ShouldEqual(2);
        diagnostic.Location.Column.ShouldEqual(1);
        parsed.Value!.CommandReadMode.ShouldEqual(mode);
    }

    [Theory]
    [InlineData("command reads unknown")]
    [InlineData("command reads protected extra")]
    [InlineData("command reads")]
    public void should_refuse_unknown_or_incomplete_modes(string source)
    {
        var parsed = new ScreenplayCompiler().Parse(source);
        parsed.Success.ShouldBeFalse();
        parsed.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidCommandReadsDeclaration);
    }

    [Theory]
    [InlineData("protected", "M")]
    [InlineData("protected", "M", "F")]
    [InlineData("legacy", "M")]
    [InlineData("legacy", "M", "F")]
    public void should_refuse_a_preamble_in_a_placed_document(string mode, params string[] scope)
    {
        var parsed = new ScreenplayCompiler().Parse($"command reads {mode}", "fragment.play", new PlayPlacement(scope));
        parsed.Success.ShouldBeFalse();
        parsed.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidCommandReadsDeclaration);
        parsed.Value!.CommandReadMode.ShouldBeNull();
    }

    [Theory]
    [InlineData("Submit")]
    [InlineData("reads")]
    public void should_not_mistake_an_ordinary_command_for_the_preamble(string name)
    {
        var parsed = new ScreenplayCompiler().Parse($"module M\n  feature F\n    slice StateChange S\n      command {name}\n        value String");
        parsed.Success.ShouldBeTrue();
        parsed.Value!.CommandReadMode.ShouldBeNull();
        parsed.Value.Modules.Single().Features.Single().Slices.Single().Commands.Single().Name.ShouldEqual(name);
    }

    [Fact]
    void should_bind_the_explicit_preamble_without_reads()
    {
        var syntax = new ScreenplayCompiler().Parse("command reads protected").Value!;
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("ProtectedReads"));
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument("single"), "single", "single.play", "command reads protected");
        var result = new SemanticModelBinder().Bind("ProtectedReads", syntax, SemanticDocumentSet.Create([document], catalog));
        result.Success.ShouldBeTrue();
        result.Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V25);
    }
}
