// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>Controls optional metadata recorded when compiling Screenplay source.</summary>
public sealed record SemanticCompilationOptions
{
    /// <summary>Gets whether to record the complete declared order of every read model with properties, using ESM v94 or later.</summary>
    public bool RecordReadModelPropertyOrder { get; init; }

    internal static SemanticCompilationOptions Default { get; } = new();
}
