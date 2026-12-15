// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    static void ValidateCallerQueryKeysVersion(SemanticApplication application, SemanticVersion version) => ValidateFeatureVersion(
        EsmSchemaV83Support.UsesCallerQueryKeys(application),
        version,
        SemanticVersion.V83,
        "An ESM v83 model must use caller-sourced query keys, a caller user name or graph query authorization fixtures.",
        "Caller-sourced query keys, caller user names and graph query authorization fixtures require ESM v83.");

    private sealed partial class ValidationContext
    {
        void ValidateCallerSource(SemanticQueryArgumentSource? source, SemanticTypeReference type)
        {
            if (source is { } value && !SemanticCallerQueryKeys.Fits(value, type, id => _concepts.GetValueOrDefault(id) is { Primitive: SemanticPrimitiveType.Text, Values.IsEmpty: true }))
            {
                throw new InvalidSemanticContract("Caller-sourced query parts require String or a String concept.");
            }
        }
    }
}
