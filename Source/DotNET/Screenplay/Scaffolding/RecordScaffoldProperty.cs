// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Scaffolding;

/// <summary>
/// A property of the record being scaffolded.
/// </summary>
/// <param name="Name">The camel-case property name.</param>
/// <param name="Type">A primitive type or the name of a concept already in the model.</param>
public sealed record RecordScaffoldProperty(string Name, string Type);
