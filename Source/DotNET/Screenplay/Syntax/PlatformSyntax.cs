// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>Represents an application root <c>platform</c> declaration.</summary>
/// <param name="Preset">The profile recorded by the declaration.</param>
/// <param name="Location">The <see cref="SourceLocation"/> of the declaration.</param>
public record PlatformSyntax(PlatformPreset Preset, SourceLocation Location) : SyntaxNode(Location);
