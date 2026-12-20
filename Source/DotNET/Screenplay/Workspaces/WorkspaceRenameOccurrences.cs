// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Workspaces;

/// <summary>Reports the identifier edits of a safe rename and availability on the saved revision.</summary>
/// <param name="Target">The uniquely selected declaration, if any.</param>
/// <param name="Occurrences">The authored identifier spans a trivia-preserving rename would rewrite.</param>
/// <param name="Rename">Whether a probe rename could locate its edits, and the refusal reason otherwise.</param>
/// <param name="Candidates">The possible targets when there was no unique selection.</param>
public sealed record WorkspaceRenameOccurrences(
    WorkspaceOccurrenceTarget? Target,
    ImmutableArray<WorkspaceOccurrence> Occurrences,
    WorkspaceRenameAvailability Rename,
    ImmutableArray<WorkspaceOccurrenceTarget> Candidates);

/// <summary>Describes whether a rename can be planned without proposing a write.</summary>
/// <param name="Available">Whether planning and span location succeeded.</param>
/// <param name="Reason">The reason planning was refused, if any.</param>
public sealed record WorkspaceRenameAvailability(bool Available, string? Reason = null);
