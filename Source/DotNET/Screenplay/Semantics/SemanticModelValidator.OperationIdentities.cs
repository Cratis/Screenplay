// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    // ESM v79 constructs: the identity a performed query or a graph query carries as an operation.
    internal static bool UsesOperationIdentities(SemanticApplication application) =>
        SlicesOf(application).Any(slice => !slice.PerformedQueries.IsDefaultOrEmpty) ||
        application.GraphQueries.Any(query => query.Id is not null || query.DeclaringSlice is not null);

    static void ValidateOperationIdentityVersion(SemanticApplication application, SemanticVersion version)
    {
        ValidateFeatureVersion(
            UsesOperationIdentities(application),
            version,
            SemanticVersion.V79,
            "An ESM v79 model must declare a performed query or a graph query with an operation identity.",
            "Operation identities for performed queries and graph queries require ESM v79.");
        if (!version.IsAtLeast(SemanticVersion.V79)) return;

        var slices = SlicesOf(application).ToDictionary(slice => slice.Id);
        var operations = new HashSet<SemanticId>(SlicesOf(application).SelectMany(slice => slice.Queries).Select(query => query.Id));
        foreach (var query in SlicesOf(application).SelectMany(slice => slice.PerformedQueries))
        {
            if (!operations.Add(query.Id)) throw new InvalidSemanticContract($"Performed query '{query.Name}' operation identity '{query.Id}' is not unique.");
            if (query.Arguments.Any(argument => argument.Type is null)) throw new InvalidSemanticContract($"Performed query '{query.Name}' has an argument without a resolved type.");
        }

        foreach (var query in application.GraphQueries)
        {
            if (query.Id is not { } id || query.DeclaringSlice is not { } declaringSlice)
            {
                throw new InvalidSemanticContract($"Graph query '{query.Name}' must have an operation identity and a declaring slice in ESM v79.");
            }

            if (!slices.ContainsKey(declaringSlice)) throw new InvalidSemanticContract($"Graph query '{query.Name}' declaring slice '{declaringSlice}' does not identify a slice.");
            if (!operations.Add(id)) throw new InvalidSemanticContract($"Graph query '{query.Name}' operation identity '{id}' is not unique.");
        }
    }
}
