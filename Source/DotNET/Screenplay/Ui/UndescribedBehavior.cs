// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Ui;

/// <summary>
/// Identifies an attached behavior whose commands or navigation do not reach the UI contract.
/// </summary>
/// <param name="OwnerKind">The kind of structure holding the attachment.</param>
/// <param name="OwnerPath">The dotted path of the owner.</param>
/// <param name="Behavior">The name used at the attachment, or null for an inline behavior.</param>
/// <param name="Trigger">The trigger of the omitted binding.</param>
/// <param name="Commands">The command targets, in order of first use.</param>
/// <param name="Screens">The screen targets, in order of first use.</param>
/// <param name="Location">The source location of the attachment.</param>
[SuppressMessage("Usage", "MA0182", Justification = "Consumed by the friend Tool and MCP assemblies; this is not a public compiler contract.")]
internal sealed record UndescribedBehavior(
    string OwnerKind,
    string OwnerPath,
    string? Behavior,
    string Trigger,
    ImmutableArray<string> Commands,
    ImmutableArray<string> Screens,
    SourceLocation Location);
