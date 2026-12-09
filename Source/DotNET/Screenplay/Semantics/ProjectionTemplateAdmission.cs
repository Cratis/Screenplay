// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

static class ProjectionTemplateAdmission
{
    // DateTime includes offset-bearing event-context values. Chronicle can normalize event timestamps
    // to local time before interpolation, so do not admit any timestamp until it has portable lowering.
    internal static bool AdmitsPrimitive(SemanticPrimitiveType primitive) => primitive is
        SemanticPrimitiveType.Text or SemanticPrimitiveType.Uuid or SemanticPrimitiveType.Boolean or
        SemanticPrimitiveType.WholeNumber or SemanticPrimitiveType.DecimalNumber or SemanticPrimitiveType.Date;

    internal static bool AdmitsText(string text) => !text.Contains('`') && !text.Contains("${", StringComparison.Ordinal);
}
