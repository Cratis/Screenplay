// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Text.RegularExpressions;
using Cratis.Screenplay.for_Documentation.given;

namespace Cratis.Screenplay.Diagnostics.for_DiagnosticCodes;

/// <summary>
/// A code is the only part of a diagnostic a consumer may rely on, which is the whole reason message text is
/// free to be reworded. That guarantee only holds for codes the catalogue actually lists, and 58 of them once
/// did not - added with the screens, forms, contribution point, ui profile and theme work, each of which
/// updated <see cref="DiagnosticCodes"/> and not the page. Nothing compared the two, so nothing said so.
/// </summary>
public partial class when_holding_the_catalogue_against_the_documentation : Specification
{
    // Retired constants remain public API and must stay documented alongside the live codes.
    List<string> _declared;
    List<string> _documented;
    string _catalogue;

    void Establish()
    {
        _declared =
        [
            .. typeof(DiagnosticCodes)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.IsLiteral)
                .Select(field => (string)field.GetRawConstantValue()!)
        ];

        var catalogue = File.ReadAllText(Path.Combine(DocumentationExamples.Root(), "screenplay", "diagnostics.md"));
        _catalogue = catalogue;
        _documented = [.. CodeRegex().Matches(catalogue).Select(match => match.Groups[1].Value).Distinct(StringComparer.Ordinal)];
    }

    [Fact]
    void should_document_every_declared_code() =>
        Report("declared but absent from the catalogue", _declared.Except(_documented, StringComparer.Ordinal)).ShouldEqual(string.Empty);

    [Fact]
    void should_not_list_a_code_that_is_not_declared() =>
        Report("listed in the catalogue but declared nowhere", _documented.Except(_declared, StringComparer.Ordinal)).ShouldEqual(string.Empty);

    [Fact]
    void should_publish_one_anchor_for_each_catalogue_code()
    {
        // Starlight already emits lowercase IDs for the existing valid-form headings.
        var anchors = AnchorRegex().Matches(_catalogue)
            .Select(match => match.Groups[1].Success ? match.Groups[1].Value.ToLowerInvariant() : match.Groups[2].Value);
        anchors.Order(StringComparer.Ordinal).ShouldEqual(
            CompilerContractCatalog.Diagnostics.Select(fact => fact.Code.ToLowerInvariant()).Order(StringComparer.Ordinal));
    }

    [Fact]
    void should_document_every_argument_declaration()
    {
        var rows = CompilerContractCatalog.Diagnostics.SelectMany(fact => fact.Arguments.Select(argument =>
            $"| `{fact.Code}` | `{argument.Name}` | {argument.Kind} | {(argument.Optional ? "yes" : "no")} | {argument.Meaning} | {(argument.Values.Count == 0 ? "—" : string.Join(", ", argument.Values))} |"));
        foreach (var row in rows) _catalogue.ShouldContain(row);
        _catalogue.Split('\n')
            .SkipWhile(line => line != "| Code | Argument | Kind | Optional | Meaning | Keyword values |")
            .Skip(2)
            .TakeWhile(line => line.StartsWith('|'))
            .Count().ShouldEqual(rows.Count());
    }

    static string Report(string what, IEnumerable<string> codes)
    {
        var offenders = codes.Order(StringComparer.Ordinal).ToList();
        return offenders.Count == 0 ? string.Empty : $"{offenders.Count} code(s) {what}: {string.Join(", ", offenders)}";
    }

    [GeneratedRegex(@"`(PLAY\d{4})`", RegexOptions.None, 1000)]
    private static partial Regex CodeRegex();

    [GeneratedRegex("^### (PLAY[0-9]{4})\\r?$|<a id=\"(play[0-9]{4})\"></a>", RegexOptions.Multiline | RegexOptions.NonBacktracking)]
    private static partial Regex AnchorRegex();
}
