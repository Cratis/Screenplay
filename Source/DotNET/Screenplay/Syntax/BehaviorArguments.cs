// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Substitutes a named behavior's action targets at its attachment site.
/// </summary>
/// <param name="behavior">The named behavior.</param>
/// <param name="uses">The attachment supplying its arguments.</param>
/// <param name="requireUniqueArguments">Whether to reject duplicate arguments instead of leaving their targets unresolved.</param>
internal sealed class BehaviorArguments(BehaviorSyntax behavior, UsesBehaviorSyntax uses, bool requireUniqueArguments = true)
{
    readonly Dictionary<string, string> _arguments = requireUniqueArguments
        ? uses.Arguments.ToDictionary(argument => argument.Name, argument => argument.Value, StringComparer.Ordinal)
        : uses.Arguments.GroupBy(argument => argument.Name, StringComparer.Ordinal)
            .Where(group => group.Count() == 1).ToDictionary(group => group.Key, group => group.Single().Value, StringComparer.Ordinal);

    internal string? Target(string target) => Target(target, out _);

    internal string? Target(string target, out bool isParameter)
    {
        isParameter = behavior.Parameters.Any(parameter => parameter.Name == target);
        return isParameter ? _arguments.GetValueOrDefault(target) : target;
    }
}
