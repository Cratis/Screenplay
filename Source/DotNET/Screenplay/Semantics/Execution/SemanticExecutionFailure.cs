// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution;

sealed record SemanticExecutionFailure(string Details)
{
    internal ImmutableArray<string> Members { get; init; } = [];

    internal static SemanticExecutionFailure From(InvalidSemanticContract exception) => new(exception.Message) { Members = exception.Members };

    internal SemanticRejected Rejected(SemanticWorld world) =>
        new(world, SemanticRejectionCategory.Contract, null, Details)
        {
            Members = Members,
            ValidationFailures = Members.IsEmpty ? [] : [new(Details, SemanticValidationSeverity.Error) { Members = Members }]
        };

    internal SemanticUnsupported Unsupported(SemanticWorld world, SemanticExecutionCapability capability) =>
        new(world, capability, Details) { Members = Members };
}
