// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;

namespace Cratis.Screenplay.Workspaces;

/// <summary>The role of a source occurrence for rename.</summary>
public enum WorkspaceOccurrenceRole
{
    /// <summary>Introduces the selected name.</summary>
    Declaration,

    /// <summary>Refers to the selected name.</summary>
    Reference
}

/// <summary>One exact authored identifier site, measured in UTF-16 code units.</summary>
/// <param name="DocumentId">The stable identity of the source document.</param>
/// <param name="Path">The portable source document path.</param>
/// <param name="Line">The 1-based source line.</param>
/// <param name="Column">The 1-based source column.</param>
/// <param name="Length">The span length in UTF-16 code units.</param>
/// <param name="Role">Whether the span introduces or refers to the selected name.</param>
public sealed record WorkspaceOccurrence(DocumentId DocumentId, PortablePlayPath Path, int Line, int Column, int Length, WorkspaceOccurrenceRole Role);

/// <summary>The declaration a caller can provide to <see cref="ScreenplayWorkspace.ProposeRename"/>.</summary>
/// <param name="Handle">The revision-bound syntax handle.</param>
/// <param name="Name">The current expected name.</param>
/// <param name="Kind">The syntax kind.</param>
/// <param name="Address">The semantic address, when assigned to the syntax kind.</param>
public sealed record WorkspaceOccurrenceTarget(WorkspaceNodeHandle Handle, string Name, string Kind, SemanticAddress? Address);

sealed record WorkspaceLocatedIdentifier(string Path, WorkspaceSourceSpan Span);
