// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution;

readonly record struct SemanticCalendarContext(
    DateTimeOffset? Occurred,
    string? ConfiguredTimeZone,
    string? ScenarioTimeZone,
    string? ContextTimeZone,
    ImmutableDictionary<string, string>? ContextTimeZones)
{
    internal static SemanticCalendarContext From(SemanticExecutionRequest request) =>
        new(request.Occurrence?.Timestamp, request.ConfiguredTimeZone, request.ScenarioTimeZone, request.ContextTimeZone, request.ContextTimeZones);
}
