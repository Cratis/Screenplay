// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Retains producer evidence, including unknown destinations and routes.
/// </summary>
/// <param name="Event"></param>
/// <param name="Scope"></param>
/// <param name="Kind"></param>
/// <param name="Type"></param>
/// <param name="Command"></param>
/// <param name="Route"></param>
/// <param name="RouteKnown"></param>
internal sealed record AuthoringProducer(
    EventSyntax Event,
    DeclarationScope Scope,
    AuthoringProducerKind Kind,
    TypeRefSyntax? Type = null,
    CommandSyntax? Command = null,
    CommandStreamSyntax? Route = null,
    bool RouteKnown = false)
{
    // Fixture source typing retains its legacy fallback; reducer identity needs actual destination evidence.
    internal TypeRefSyntax? IdentityType { get; init; } = Type;
}
