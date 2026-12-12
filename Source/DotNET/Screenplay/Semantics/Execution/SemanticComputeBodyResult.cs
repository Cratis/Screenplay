// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution;

/// <summary>
/// Result version 1 of a workflow <c>compute</c> body: the outlet it chose and the values it returned.
/// A missing outlet is allowed only when the node has a single <c>next</c> outlet. Any diagnostic makes the result unsupported.
/// </summary>
public sealed record SemanticComputeBodyResult
{
    /// <summary>Gets the chosen outlet, or null to take the single <c>next</c> outlet.</summary>
    public string? Outlet { get; init; }

    /// <summary>Gets the returned values by declared <c>returns</c> field name; default when absent.</summary>
    public ImmutableArray<SemanticAbilityFieldValue> Returned { get; init; }

    /// <summary>Gets an explicit Unsupported diagnostic, if supplied.</summary>
    public string? Diagnostic { get; init; }

    /// <summary>Answers an outlet and the returned values.</summary>
    /// <param name="outlet">The outlet, or null for the single <c>next</c> outlet.</param>
    /// <param name="returned">The returned values.</param>
    /// <returns>The result.</returns>
    public static SemanticComputeBodyResult Computed(string? outlet, ImmutableArray<SemanticAbilityFieldValue> returned) => new() { Outlet = outlet, Returned = returned };

    /// <summary>Declines execution explicitly.</summary>
    /// <param name="diagnostic">The host-owned explanation.</param>
    /// <returns>An unsupported result.</returns>
    public static SemanticComputeBodyResult Unsupported(string diagnostic) => new() { Diagnostic = diagnostic };
}
