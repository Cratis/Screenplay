// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Scaffolding;

/// <summary>
/// An existing record that a new record can choose from.
/// </summary>
/// <param name="Concept">The concept of the record's identifier.</param>
/// <param name="Query">The list query that returns the record.</param>
/// <param name="Show">The read model property that names a row in a picker.</param>
public sealed record RecordScaffoldReference(string Concept, string Query, string Show);
