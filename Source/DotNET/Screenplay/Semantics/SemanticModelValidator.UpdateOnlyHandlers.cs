// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    static void ValidateUpdateOnlyVersion(SemanticApplication application, SemanticVersion version) =>
        ValidateFeatureVersion(
            EsmSchemaV82Support.UsesUpdateOnlyHandlers(application),
            version,
            SemanticVersion.V82,
            "An ESM v82 model must contain an update-only projection handler.",
            "Update-only projection handlers require ESM v82.");

    private sealed partial class ValidationContext
    {
        static void ValidateUpdateOnlyHandler(SemanticProjectionFrom from, ProjectionLevelKind level)
        {
            if (from.UpdateOnly && (level != ProjectionLevelKind.Root || from.ParentKey is not null ||
                from.Key is not SemanticProjectionValueKey { Kind: SemanticProjectionKeyKind.Value, Value: SemanticProjectionEventProperty }))
            {
                throw new InvalidSemanticContract("An update-only projection handler requires a root event payload key and no parent key.");
            }
        }
    }
}
