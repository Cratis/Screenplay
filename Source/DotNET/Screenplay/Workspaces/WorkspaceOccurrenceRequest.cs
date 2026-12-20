// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Workspaces;

/// <summary>Requests rename occurrences for a declaration handle or an exact source position.</summary>
public sealed record WorkspaceOccurrenceRequest
{
    /// <summary>Gets the revision of the saved workspace being inspected.</summary>
    public required WorkspaceRevision ExpectedRevision { get; init; }

    /// <summary>Gets the declaration handle, mutually exclusive with a source position.</summary>
    public WorkspaceNodeHandle? Target { get; init; }

    /// <summary>Gets the portable source document path for a position lookup.</summary>
    public PortablePlayPath? Path { get; init; }

    /// <summary>Gets the 1-based source line for a position lookup.</summary>
    public int? Line { get; init; }

    /// <summary>Gets the 1-based UTF-16 source column for a position lookup.</summary>
    public int? Column { get; init; }

    /// <summary>Gets the independently read release baseline, when one is configured.</summary>
    public ReleaseBaselineRead? ReleaseBaseline { get; init; }
}
