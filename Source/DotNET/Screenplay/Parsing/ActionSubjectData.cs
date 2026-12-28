// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// A query-backed data binding or a data need that can supply an action subject.
/// </summary>
/// <param name="Type">The row or record type.</param>
/// <param name="Name">The table target and diagnostic name, including a need's alias.</param>
/// <param name="QueryData">The authored source if this is query-backed data; null for a need.</param>
internal sealed record ActionSubjectData(TypeRefSyntax Type, string Name, ScreenDataSyntax? QueryData);
