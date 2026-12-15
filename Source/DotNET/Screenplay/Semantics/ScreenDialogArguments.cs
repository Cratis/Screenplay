// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>Resolves a screen dialog's required key names to scalar query arguments.</summary>
internal static class ScreenDialogArguments
{
    internal static IEnumerable<(string Name, SemanticId? Argument)> For(
        SemanticScreen target,
        IEnumerable<SemanticScreenAdoption> adoptions,
        IReadOnlyDictionary<SemanticId, SemanticKeyedQuery> queries)
    {
        var sources = target.Data.Select(data => (data.By, data.Query))
            .Concat(adoptions.Where(adoption => adoption.Screen == target.Id).SelectMany(adoption => adoption.Provisions)
                .Select(provision => (provision.By, provision.Query)));
        foreach (var (name, entries) in sources.Where(source => source.By is not null).ToLookup(source => source.By!, StringComparer.Ordinal)
            .Select(group => (group.Key, group)))
        {
            var arguments = entries.Select(entry => queries.GetValueOrDefault(entry.Query)?.Argument)
                .Select(argument => argument is not null && argument.Name == name ? argument.Id : (SemanticId?)null).Distinct().ToArray();
            yield return (name, arguments.Length == 1 ? arguments[0] : null);
        }
    }
}
