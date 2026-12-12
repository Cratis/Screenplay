// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Semantics.Execution;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Provides the rules of rehearsal names and part paths, and applies a rehearsal's availability preset.
/// </summary>
public static class SemanticRehearsals
{
    /// <summary>
    /// Gets whether a name can name a rehearsal: a letter followed by up to 31 letters, digits or hyphens, and not
    /// <c>Production</c> or <c>Main</c> in any casing.
    /// </summary>
    /// <param name="name">The name to check.</param>
    /// <returns><see langword="true"/> when the name can name a rehearsal.</returns>
    public static bool IsValidName(string name) => RehearsalParser.IsValidName(name) && !RehearsalParser.ReservedNames.Contains(name);

    /// <summary>
    /// Gets whether a text is a well-formed part path: one or more non-empty <c>/</c>-separated names.
    /// </summary>
    /// <param name="path">The path to check.</param>
    /// <returns><see langword="true"/> when the path is well-formed.</returns>
    public static bool IsPartPath(string? path) => !string.IsNullOrEmpty(path) && path.Split('/').All(segment => segment.Length > 0 && !segment.Any(char.IsWhiteSpace));

    /// <summary>
    /// Resolves a part path to the identity of the module, feature or slice it names.
    /// </summary>
    /// <param name="application">The <see cref="SemanticApplication"/> to resolve in.</param>
    /// <param name="path">The <c>/</c>-separated part path.</param>
    /// <returns>The <see cref="SemanticId"/> of the part, or <see langword="null"/> when the path names none.</returns>
    public static SemanticId? Resolve(SemanticApplication application, string path)
    {
        var segments = path.Split('/');
        var module = application.Modules.FirstOrDefault(candidate => candidate.Name == segments[0]);
        if (module is null) return null;
        if (segments.Length == 1) return module.Id;
        return Resolve(module.Features, [], segments[1..]);
    }

    /// <summary>
    /// Applies the preset of a rehearsal to the facts availability is decided from: the rehearsal's audiences are added to the
    /// caller's, and the parts it suspends are added to the suspended parts.
    /// </summary>
    /// <param name="application">The <see cref="SemanticApplication"/> that declares the rehearsal.</param>
    /// <param name="state">The <see cref="SemanticAvailabilityState"/> of production.</param>
    /// <param name="rehearsal">The name of the rehearsal, compared ignoring case.</param>
    /// <returns>The state in the rehearsal.</returns>
    /// <exception cref="InvalidSemanticContract">The application declares no such rehearsal.</exception>
    public static SemanticAvailabilityState Apply(SemanticApplication application, SemanticAvailabilityState state, string rehearsal)
    {
        var declared = (application.Rehearsals.IsDefault ? [] : application.Rehearsals)
            .FirstOrDefault(candidate => string.Equals(candidate.Name, rehearsal, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidSemanticContract($"The application declares no rehearsal '{rehearsal}'.");
        var suspended = declared.Suspends.Select(path => Resolve(application, path)).OfType<SemanticId>();
        return state with
        {
            Audiences = state.Audiences.Union(declared.Grants),
            Suspended = state.Suspended.Union(suspended)
        };
    }

    static SemanticId? Resolve(ImmutableArray<SemanticFeature> features, ImmutableArray<SemanticSlice> slices, string[] segments)
    {
        var name = segments[0];
        if (segments.Length == 1 && slices.FirstOrDefault(slice => slice.Name == name) is { } slice) return slice.Id;
        var feature = features.FirstOrDefault(candidate => candidate.Name == name);
        if (feature is null) return null;
        return segments.Length == 1 ? feature.Id : Resolve(feature.Features, feature.Slices, segments[1..]);
    }
}
