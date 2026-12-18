// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Cratis.Screenplay.Diagnostics.for_DiagnosticGuidance;

/// <summary>
/// Holds guidance coverage for the error codes the editors surface: every one carries a hint or an example, so a new
/// surfaced error without guidance fails here.
/// </summary>
public partial class when_holding_surfaced_errors_to_guidance : Specification
{
    [Fact]
    void should_give_every_surfaced_error_guidance()
    {
        SurfacedErrorCodes().Where(code => DiagnosticGuidance.For(code) is null).Order(StringComparer.Ordinal).ShouldBeEmpty();
    }

    static IEnumerable<string> SurfacedErrorCodes()
    {
        var source = File.ReadAllText(SourcePath()).ReplaceLineEndings("\n");
        var block = source.Split("const surfacedCodes = new Set<string>([", 2)[1].Split("])", 2)[0];
        var values = typeof(DiagnosticCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .ToDictionary(field => field.Name, field => (string)field.GetRawConstantValue()!, StringComparer.Ordinal);
        var errors = CompilerContractCatalog.Diagnostics
            .Where(fact => fact.Severities.Contains(DiagnosticSeverity.Error) && !fact.Reserved && !fact.Retired)
            .Select(fact => fact.Code)
            .ToHashSet(StringComparer.Ordinal);
        return Names().Matches(block).Select(match => match.Groups[1].Value).Select(name => values[name]).Where(errors.Contains).Distinct(StringComparer.Ordinal);
    }

    static string SourcePath([CallerFilePath] string path = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "..", "..", "Screenplay", "VSCodeExtension", "WorkspaceApplication.ts"));

    [GeneratedRegex(@"DiagnosticCodes\.(\w+)")]
    private static partial Regex Names();
}
