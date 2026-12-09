// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Cratis.Screenplay.Semantics;

internal static partial class ProjectionTemplateAdmission
{
    // DateTime includes offset-bearing event-context values. Chronicle can normalize event timestamps
    // to local time before interpolation, so do not admit any timestamp until it has portable lowering.
    internal static bool AdmitsPrimitive(SemanticPrimitiveType primitive) => primitive is
        SemanticPrimitiveType.Text or SemanticPrimitiveType.Uuid or SemanticPrimitiveType.Boolean or
        SemanticPrimitiveType.WholeNumber or SemanticPrimitiveType.DecimalNumber or SemanticPrimitiveType.Date;

    internal static bool AdmitsText(string text) => !text.Contains('`') && !text.Contains("${", StringComparison.Ordinal);

    internal static bool AdmitsPathSegment(string name) => IdentifierPattern().IsMatch(name);

    [GeneratedRegex(@"\A[A-Za-z_]\w*\z", RegexOptions.NonBacktracking)]
    private static partial Regex IdentifierPattern();
}
