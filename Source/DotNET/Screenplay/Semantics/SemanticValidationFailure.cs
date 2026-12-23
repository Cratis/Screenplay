// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    internal sealed record SemanticValidationFailure(ImmutableArray<SemanticId> Subjects, string Message, object? Source = null)
    {
        internal SemanticTypeReference? RejectedNumericType { get; init; }
    }
}
