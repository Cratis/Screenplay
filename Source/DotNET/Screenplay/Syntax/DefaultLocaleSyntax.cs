// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Represents an application root <c>default locale &lt;tag&gt;</c> declaration (decision 0172).
/// </summary>
/// <param name="Tag">The BCP 47 language tag as written, such as <c>nb</c> or <c>en-GB</c>.</param>
/// <param name="Location">The <see cref="SourceLocation"/> of the declaration.</param>
public record DefaultLocaleSyntax(string Tag, SourceLocation Location) : SyntaxNode(Location);
