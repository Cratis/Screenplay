// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Scaffolding;

/// <summary>
/// The text a scaffold writes and the declarations in it.
/// </summary>
/// <param name="Source">The Screenplay source, with Unix line endings.</param>
/// <param name="Declarations">The declarations the source adds.</param>
public sealed record RecordScaffoldSource(string Source, IReadOnlyList<ScaffoldedDeclaration> Declarations);
