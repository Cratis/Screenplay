// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Represents the <c>external &lt;Service&gt;</c> block of a <see cref="SinkSyntax">sink</see>: the external service that
/// stores the read models of the sink and the operations it uses.
/// </summary>
/// <param name="Service">The name of the <see cref="ServiceSyntax">service</see>.</param>
/// <param name="Upsert">The name of the operation that writes state, or <see langword="null"/> when none is named.</param>
/// <param name="Remove">The name of the operation that removes state, or <see langword="null"/> when removals are refused.</param>
/// <param name="Read">The name of the operation that reads state back, or <see langword="null"/> when none is named.</param>
/// <param name="Replay">The <see cref="SinkReplay"/> setting, or <see langword="null"/> when the block does not say.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ExternalSinkSyntax(
    string Service,
    string? Upsert,
    string? Remove,
    string? Read,
    SinkReplay? Replay,
    SourceLocation Location) : SyntaxNode(Location);
