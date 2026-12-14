// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
namespace Cratis.Screenplay.Semantics.Serialization.given;

public static partial class canonical_serialization_golden_vectors
{
    // Frozen goldens predate the declaring slice of a graph projection (v59).
    static ExecutableSemanticModel WithoutGraphProjectionDeclaringSlices(ExecutableSemanticModel model, LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        ExecutableSemanticModel.Create(languageVersion, semanticVersion, WithoutOperationIdentities(model.Application) with
        {
            GraphProjections = [.. model.Application.GraphProjections.Select(projection => projection with { DeclaringSlice = null })]
        });

    // Frozen goldens predate the operation identities of performed and graph queries (v79).
    static ExecutableSemanticModel WithoutOperationIdentities(ExecutableSemanticModel model, LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        ExecutableSemanticModel.Create(languageVersion, semanticVersion, WithoutOperationIdentities(model.Application));

    static SemanticApplication WithoutOperationIdentities(SemanticApplication application) =>
        application with
        {
            Modules = [.. application.Modules.Select(module => module with { Features = [.. module.Features.Select(WithoutOperationIdentities)] })],
            GraphQueries = [.. application.GraphQueries.Select(query => query with { Id = null, DeclaringSlice = null })]
        };

    static SemanticFeature WithoutOperationIdentities(SemanticFeature feature) =>
        feature with
        {
            Features = [.. feature.Features.Select(WithoutOperationIdentities)],
            Slices = [.. feature.Slices.Select(slice => slice with { PerformedQueries = [] })]
        };
}
#endif
