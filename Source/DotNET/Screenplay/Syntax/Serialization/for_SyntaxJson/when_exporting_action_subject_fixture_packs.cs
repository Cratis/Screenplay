// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax.Serialization.for_SyntaxJson;

public class when_exporting_action_subject_fixture_packs : Specification
{
    static readonly JsonSerializerOptions _indented = new() { WriteIndented = true };
    static readonly HashSet<string> _relevantCodes = new(StringComparer.Ordinal)
    {
        DiagnosticCodes.InvalidInteractionArgument,
        DiagnosticCodes.UnknownActionSubjectField,
        DiagnosticCodes.UnresolvedActionSubject,
        DiagnosticCodes.InvalidActionSubjectClause,
        DiagnosticCodes.InferredActionSubject,
        DiagnosticCodes.ChangedActionSubject,
        DiagnosticCodes.AmbiguousActionInputBinding,
        DiagnosticCodes.UnsupportedActionSubjectContext
    };
    readonly Dictionary<string, JsonElement> _exports = [];
    ApplicationSyntax _raw;
    ApplicationSyntax _effective;
    IEnumerable<Diagnostic> _compiledDiagnostics;
    IEnumerable<Diagnostic> _resolvedDiagnostics;
    JsonElement _before;
    string _directory;

    void Establish()
    {
        _directory = Fixtures();
        var compiled = new ScreenplayCompiler().Compile(File.ReadAllText(Path.Combine(_directory, "source.play")));
        _raw = compiled.Value!;
        _compiledDiagnostics = compiled.Diagnostics;
        _before = SyntaxJson.Serialize(_raw);
        _exports["diagnostics"] = JsonSerializer.SerializeToElement(_compiledDiagnostics.Where(Relevant).Select(diagnostic => new
        {
            code = diagnostic.Code,
            severity = diagnostic.Severity.ToString().ToLowerInvariant(),
            message = diagnostic.Message,
            location = new { line = diagnostic.Location.Line, column = diagnostic.Location.Column }
        }));
    }

    void Because()
    {
        var resolved = ScreenActionSubjects.Resolve(_raw);
        _effective = resolved.Value!;
        _resolvedDiagnostics = resolved.Diagnostics;
        var locations = Locations(_raw, NodePath.Root).ToArray();
        _exports["raw.syntax"] = SyntaxJson.Serialize(_raw);
        _exports["effective.syntax"] = SyntaxJson.Serialize(_effective);
        _exports["manifest"] = JsonSerializer.SerializeToElement(new
        {
            protocol = "Cratis.ActionSubjects/1",
            authored = "source.play",
            rawSyntaxJson = "native.raw.syntax.json",
            effectiveSyntaxJson = "native.effective.syntax.json",
            diagnostics = "native.diagnostics.json",
            context = "native.context.json",
            cases = locations.Where(entry => entry.Node is ScreenSyntax).OrderBy(entry => entry.Node.Location.Line)
                .Select(entry => new { name = ((ScreenSyntax)entry.Node).Name, focusPath = entry.Path.Value })
        });
        _exports["context"] = JsonSerializer.SerializeToElement(new
        {
            source = "source.play",
            application = _before,
            subjects = Subjects(_before, NodePath.Root, new(null, null, [])).ToArray(),
            locations = locations.OrderBy(entry => entry.Path.Value, StringComparer.Ordinal).Select(entry => new
            {
                path = entry.Path.Value,
                kind = entry.Node.GetType().Name,
                location = new { line = entry.Node.Location.Line, column = entry.Node.Location.Column }
            })
        });
    }

    [Theory]
    [InlineData("InferredItem", "item.rowId")]
    [InlineData("SameName", "item.itemId")]
    [InlineData("CaseMismatch", "item.rowId")]
    [InlineData("QualifiedDeclarations", "item.rowId")]
    [InlineData("SlotScope", "item.rowId")]
    [InlineData("OutletScope", "item.itemId")]
    [InlineData("ApplicationSubject", "item.itemId")]
    [InlineData("ModuleSubject", "item.rowId")]
    [InlineData("FeatureSubject", "item.itemId")]
    [InlineData("NestedSubject", "item.rowId")]
    void should_resolve_declared_identity_in_each_scope(string screen, string binding)
    {
        var action = Actions(screen).Single();
        action.Subject.ShouldEqual(ScreenActionSubjectKind.Item);
        action.Inputs.Single(input => input.Name == "itemId").Binding.ShouldEqual(binding);
    }

    [Theory]
    [InlineData("ForeignKey")]
    [InlineData("OptionalIdentifier")]
    [InlineData("GeneratedIdentifier")]
    [InlineData("PrimitiveIdentifier")]
    [InlineData("AmbiguousInferred")]
    [InlineData("MissingKey")]
    [InlineData("UnresolvedDeclaration")]
    void should_not_invent_identity(string screen)
    {
        var action = Actions(screen).Single();
        action.Subject.ShouldBeNull();
        action.Inputs.ShouldBeEmpty();
    }

    [Fact]
    void should_report_ambiguous_free_screen_input_once_at_the_authored_action()
    {
        var authored = Actions("AmbiguousFreeSubject", _raw).Single();
        Actions("AmbiguousFreeSubject").Single().Inputs.ShouldBeEmpty();
        var existing = Actions("AmbiguousKeys", _raw).Single();
        foreach (var diagnostics in new[] { _resolvedDiagnostics, _compiledDiagnostics })
        {
            diagnostics.Where(diagnostic => diagnostic.Code == DiagnosticCodes.AmbiguousActionInputBinding)
                .Select(diagnostic => diagnostic.Location).OrderBy(location => location.Line)
                .ShouldEqual([existing.Location, authored.Location]);
        }
    }

    IEnumerable<ScreenActionSyntax> Actions(string name, ApplicationSyntax? application = null)
    {
        var walker = new for_ScreenplaySyntaxWalker.given.a_counting_walker();
        walker.VisitScreen(Locations(application ?? _effective, NodePath.Root).Select(entry => entry.Node).OfType<ScreenSyntax>().Single(screen => screen.Name == name));
        return walker.Nodes.OfType<ScreenActionSyntax>();
    }

    [Fact] void should_leave_authored_syntax_unchanged() => SyntaxJson.StructurallyEqual(_raw, SyntaxJson.Deserialize(_before)).ShouldBeTrue();
    [Fact] void should_be_idempotent() => SyntaxJson.StructurallyEqual(_effective, ScreenActionSubjects.Resolve(_effective).Value!).ShouldBeTrue();

    [Fact]
    void should_retain_locations_of_every_authored_node()
    {
        var effective = Locations(_effective, NodePath.Root).ToDictionary(entry => entry.Path, entry => entry.Node.Location);
        foreach (var (path, node) in Locations(_raw, NodePath.Root)) effective[path].ShouldEqual(node.Location);
    }

    [Fact]
    void should_match_the_native_fixture_pack()
    {
        var regenerate = Environment.GetEnvironmentVariable("SCREENPLAY_REGENERATE_ACTION_SUBJECT_FIXTURES") == "1";
        foreach (var (name, value) in _exports)
        {
            var path = Path.Combine(_directory, $"native.{name}.json");
            if (regenerate) File.WriteAllText(path, JsonSerializer.Serialize(value, _indented) + "\n");
            else Assert.True(JsonElement.DeepEquals(value, JsonElement.Parse(File.ReadAllText(path))), path);
        }
        Assert.False(regenerate, "Fixture pack regenerated; review and rerun without SCREENPLAY_REGENERATE_ACTION_SUBJECT_FIXTURES");
    }

    [Fact]
    void should_agree_with_typescript_on_authored_and_effective_members()
    {
        var context = JsonElement.Parse(File.ReadAllText(Path.Combine(_directory, "typescript.context.json")));
        Assert.True(JsonElement.DeepEquals(context.GetProperty("subjects"), _exports["context"].GetProperty("subjects")));
        foreach (var name in new[] { "raw.syntax", "effective.syntax" })
        {
            var expected = JsonElement.Parse(File.ReadAllText(Path.Combine(_directory, $"typescript.{name}.json")));
            Compare(expected, _exports[name], NodePath.Root);
        }
    }

    readonly record struct NodePath(string Value)
    {
        internal static NodePath Root => new("$");

        internal NodePath At(int index) => new($"{Value}[{index}]");

        internal NodePath Member(string name) => new($"{Value}.{name}");
    }

    sealed record SubjectScope(string? Screen, string? Slice, string[] Data);

    static IEnumerable<object> Subjects(JsonElement value, NodePath path, SubjectScope inherited)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            return value.EnumerateArray().SelectMany((child, index) => Subjects(child, path.At(index), inherited));
        }
        if (value.ValueKind != JsonValueKind.Object) return [];
        var kind = value.TryGetProperty("kind", out var tag) ? tag.GetString() : null;
        var scope = kind switch
        {
            "SliceSyntax" => inherited with { Slice = path.Value },
            "ScreenSyntax" => inherited with { Screen = path.Value, Data = [] },
            "ScreenContributionSyntax" => inherited with { Data = [] },
            _ => inherited
        };
        if (value.TryGetProperty("directives", out var directives))
        {
            var local = directives.EnumerateArray().Select((node, index) => (node, index)).Where(entry => entry.node.GetProperty("kind").GetString() == "ScreenDataSyntax").Select(entry => path.Member("directives").At(entry.index).Value).ToArray();
            if (local.Length > 0) scope = scope with { Data = local };
        }
        var children = value.EnumerateObject().SelectMany(property => Subjects(property.Value, path.Member(property.Name), scope));
        return (string.Equals(kind, "ScreenActionSyntax", StringComparison.Ordinal) || string.Equals(kind, "ScreenGuardedActionSyntax", StringComparison.Ordinal) || string.Equals(kind, "ToolbarItemSyntax", StringComparison.Ordinal))
            ? new object[] { new { path = path.Value, screen = scope.Screen, slice = scope.Slice, data = scope.Data } }.Concat(children)
            : children;
    }

    static bool Relevant(Diagnostic diagnostic) => _relevantCodes.Contains(diagnostic.Code);

    static IEnumerable<(NodePath Path, SyntaxNode Node)> Locations(SyntaxNode node, NodePath path)
    {
        yield return (path, node);
        foreach (var member in SyntaxKinds.For(node.GetType()).Members)
        {
            foreach (var entry in MemberLocations(member.Property.GetValue(node), path.Member(member.Name))) yield return entry;
        }
    }

    static IEnumerable<(NodePath Path, SyntaxNode Node)> MemberLocations(object? value, NodePath path) => value switch
    {
        SyntaxNode child => Locations(child, path),
        string => [],
        IEnumerable items => ElementLocations(items, path),
        _ => []
    };

    static IEnumerable<(NodePath Path, SyntaxNode Node)> ElementLocations(IEnumerable items, NodePath path) =>
        items.Cast<object?>().Select((item, index) => (Item: item, Index: index))
            .Where(entry => entry.Item is SyntaxNode)
            .SelectMany(entry => Locations((SyntaxNode)entry.Item!, path.At(entry.Index)));

    static void Compare(JsonElement expected, JsonElement actual, NodePath path)
    {
        Assert.True(actual.ValueKind == expected.ValueKind, path.Value);
        if (expected.ValueKind == JsonValueKind.Object)
        {
            CompareProperties(expected, actual, path);
        }
        else if (expected.ValueKind == JsonValueKind.Array)
        {
            CompareElements(expected, actual, path);
        }
        else
        {
            Assert.True(JsonElement.DeepEquals(expected, actual), path.Value);
        }
    }

    static void CompareProperties(JsonElement expected, JsonElement actual, NodePath path)
    {
        foreach (var property in expected.EnumerateObject())
        {
            Assert.True(actual.TryGetProperty(property.Name, out var value), $"{path.Value}.{property.Name}");
            Compare(property.Value, value, path.Member(property.Name));
        }
    }

    static void CompareElements(JsonElement expected, JsonElement actual, NodePath path)
    {
        Assert.True(actual.GetArrayLength() == expected.GetArrayLength(), path.Value);
        for (var index = 0; index < expected.GetArrayLength(); index++) Compare(expected[index], actual[index], path.At(index));
    }

    static string Fixtures([CallerFilePath] string path = "")
    {
        var directory = Directory.GetParent(path);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "Documentation"))) directory = directory.Parent;
        return Path.Combine(directory!.FullName, "Source", "Screenplay", "Compiler", "Conformance", "action-subjects");
    }
}
