// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool.for_FormatCommand;

public class when_holding_formatting_to_the_shared_fixtures : Specification
{
    const string InputSuffix = ".input.play";
    string _root;

    public static IEnumerable<TheoryDataRow<string>> Fixtures() =>
        Directory.EnumerateFiles(FixtureFolder(), $"*{InputSuffix}").Order(StringComparer.Ordinal).Select(path => new TheoryDataRow<string>(Path.GetFileName(path)));

    void Establish() => _root = SpecFixtureDirectory.Create("format-conformance");

    void Destroy() => SpecFixtureDirectory.Delete(_root);

    [Theory]
    [MemberData(nameof(Fixtures))]
    void should_match_the_shared_outcome(string name)
    {
        var input = Path.Combine(FixtureFolder(), name);
        var path = Path.Combine(_root, name);
        File.Copy(input, path);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = ToolCommands.Run(["format", path], output, error);

        if (name.EndsWith("-refusal.input.play", StringComparison.Ordinal))
        {
            new ScreenplayCompiler().Parse(File.ReadAllText(input), input).Success.ShouldBeTrue();
            exit.ShouldEqual(1);
            string.IsNullOrWhiteSpace(error.ToString()).ShouldBeFalse();
            File.ReadAllBytes(path).ShouldEqualInOrder(File.ReadAllBytes(input));
        }
        else
        {
            error.ToString().ShouldEqual(string.Empty);
            exit.ShouldEqual(0);
            var expected = Path.Combine(FixtureFolder(), $"{name[..^InputSuffix.Length]}.expected.play");
            File.ReadAllBytes(path).ShouldEqualInOrder(File.ReadAllBytes(expected));
        }
    }

    [Fact]
    void should_leave_every_sample_unchanged()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = ToolCommands.Run(["format", Path.Combine(Repository(), "Samples"), "--check"], output, error);

        error.ToString().ShouldEqual(string.Empty);
        output.ToString().ShouldEqual(string.Empty);
        exit.ShouldEqual(0);
    }

    static string FixtureFolder() => Path.Combine(Repository(), "Source", "Screenplay", "Compiler", "Conformance", "formatting");

    static string Repository()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Screenplay.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException($"No Screenplay repository found above '{AppContext.BaseDirectory}'");
    }
}
