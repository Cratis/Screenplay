// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    // Null in query tones and row filters is an older form and does not count.
    internal static bool UsesPresenceTests(SemanticApplication application) =>
        SlicesOf(application).SelectMany(slice => slice.Commands).SelectMany(command => command.Produces).Any(produced => SemanticPresence.ComparesNull(produced.When));

    static void ValidatePresenceTestVersion(SemanticApplication application, SemanticVersion version) =>
        ValidateFeatureVersion(
            UsesPresenceTests(application),
            version,
            EsmSchemaV88Support.Semantic,
            "An ESM v88 model must test whether an optional command property was supplied in a production condition.",
            "A production condition that tests whether an optional command property was supplied requires ESM v88.");
}
