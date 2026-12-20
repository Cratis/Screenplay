// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.for_Documentation.given;

namespace Cratis.Screenplay.Mcp.for_Documentation;

public partial class when_naming_mcp_tools : Specification
{
    const string ToolName = "`(?<name>[a-z][a-z0-9]*(?:-[a-z0-9]+)+)`";
    readonly List<string> _unknownTools = [];

    void Because()
    {
        var names = McpContract.DescribeTools().Select(tool => tool!["name"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        var root = Path.Combine(DocumentationExamples.Root(), "screenplay", "mcp");
        foreach (var page in Directory.EnumerateFiles(root, "*.md").Order(StringComparer.Ordinal))
        {
            var inCodeFence = false;
            var inToolTable = false;
            var lineNumber = 0;
            foreach (var sourceLine in File.ReadLines(page))
            {
                lineNumber++;
                var line = sourceLine.TrimStart();
                if (line.StartsWith("```", StringComparison.Ordinal))
                {
                    inCodeFence = !inCodeFence;
                    inToolTable = false;
                    continue;
                }

                if (inCodeFence)
                {
                    continue;
                }

                inToolTable = line.StartsWith('|') && (inToolTable || ToolTableHeader().IsMatch(line));
                if (inToolTable && FirstTableCell().Match(line) is { Success: true } cell)
                {
                    CheckName(cell);
                }

                foreach (Match mention in ToolMention().Matches(line))
                {
                    CheckName(mention);
                }

                void CheckName(Match match)
                {
                    var name = match.Groups["name"].Value;
                    if (!names.Contains(name))
                    {
                        _unknownTools.Add($"{Path.GetFileName(page)}:{lineNumber}: {name}");
                    }
                }
            }
        }
    }

    [Fact] void should_only_reference_tools_in_the_catalog() => string.Join('\n', _unknownTools).ShouldEqual(string.Empty);

    [GeneratedRegex(@"^\|\s*Tool\s*\|", RegexOptions.None, 1000)]
    private static partial Regex ToolTableHeader();

    [GeneratedRegex(@"^\|\s*" + ToolName + @"\s*\|", RegexOptions.None, 1000)]
    private static partial Regex FirstTableCell();

    // Bare identifiers can also be workspace views or argument values.
    [GeneratedRegex(@"\b[Cc]all\s+" + ToolName + "|" + ToolName + @"\s+(?:tools?|exports)\b", RegexOptions.None, 1000)]
    private static partial Regex ToolMention();
}
