// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
namespace Cratis.Screenplay.Semantics.Serialization.given;

public static partial class canonical_serialization_golden_vectors
{
    public static byte[] EsmV36Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v36.json");

    public static ExecutableSemanticModel CreateSemanticModelV36() =>
        ExecutableSemanticModel.Create(LanguageVersion.V36, SemanticVersion.V36, CreateSemanticModelV76().Application);
}
#endif
