// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Cratis.Screenplay.Diagnostics.for_DiagnosticGuidance;

/// <summary>
/// Holds guidance coverage for the error codes the editors surface: the codes without a hint or an example are pinned and
/// may only shrink. Giving one guidance requires removing it from the list; surfacing an unguided error fails.
/// </summary>
public partial class when_holding_surfaced_errors_to_guidance : Specification
{
    static readonly string[] _unguided =
    [
        "PLAY0043", "PLAY0145", "PLAY0146", "PLAY0147", "PLAY0163", "PLAY0198", "PLAY0341", "PLAY0342", "PLAY0343", "PLAY0344", "PLAY0391",
        "PLAY0453", "PLAY0465", "PLAY0472", "PLAY0473", "PLAY0474", "PLAY0475", "PLAY0476", "PLAY0477", "PLAY0480", "PLAY0481", "PLAY0482",
        "PLAY0484", "PLAY0485", "PLAY0487", "PLAY0488", "PLAY0489", "PLAY0496", "PLAY0497", "PLAY0498", "PLAY0499", "PLAY0500", "PLAY0501",
        "PLAY0502", "PLAY0506", "PLAY0518", "PLAY0519", "PLAY0538", "PLAY0539", "PLAY0541", "PLAY0542", "PLAY0543", "PLAY0544", "PLAY0545",
        "PLAY0548", "PLAY0551", "PLAY0607", "PLAY0608", "PLAY0609", "PLAY0611", "PLAY0612", "PLAY0613", "PLAY0614", "PLAY0615", "PLAY0616",
        "PLAY0617", "PLAY0618", "PLAY0619", "PLAY0620", "PLAY0687", "PLAY0700", "PLAY0701", "PLAY0817", "PLAY0840", "PLAY0841", "PLAY0842",
        "PLAY0844", "PLAY0846", "PLAY0847", "PLAY0848", "PLAY0851"
    ];

    [Fact]
    void should_leave_only_the_pinned_surfaced_errors_without_guidance()
    {
        var unguided = SurfacedErrorCodes().Where(code => DiagnosticGuidance.For(code) is null).Order(StringComparer.Ordinal).ToArray();
        unguided.ShouldEqual(_unguided);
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
