// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Screenplay.Contracts;

internal static class ContractDiagnostics
{
    internal static IReadOnlySet<string> Retired => CompilerContractCatalog.Diagnostics.Where(fact => fact.Retired).Select(fact => fact.Code).ToHashSet(StringComparer.Ordinal);

    internal static JsonArray Create()
    {
        var result = new JsonArray();
        foreach (var fact in CompilerContractCatalog.Diagnostics)
        {
            if (string.IsNullOrWhiteSpace(fact.Title) || fact.Severities.Count == 0) throw new InvalidScreenplayContract($"{fact.Code} lacks a catalog title or severity.");
            var names = fact.Severities.OrderDescending().Select(severity => severity.ToString().ToLowerInvariant()).ToArray();
            var diagnostic = new JsonObject
            {
                ["code"] = fact.Code,
                ["name"] = fact.Name,
                ["severity"] = names[0],
                ["severities"] = new JsonArray([.. names.Select(name => (JsonNode?)JsonValue.Create(name))]),
                ["title"] = fact.Title,
                ["reserved"] = fact.Reserved,
                ["retired"] = fact.Retired
            };
            if (fact.Arguments.Count > 0)
            {
                diagnostic["arguments"] = new JsonArray([.. fact.Arguments.Select(argument =>
                {
                    var definition = new JsonObject { ["name"] = argument.Name, ["kind"] = argument.Kind, ["optional"] = argument.Optional, ["meaning"] = argument.Meaning };
                    if (argument.Kind == "keyword") definition["values"] = new JsonArray([.. argument.Values.Select(value => (JsonNode?)JsonValue.Create(value))]);
                    return (JsonNode?)definition;
                })]);
            }
            if (fact.Example is not null) diagnostic["example"] = fact.Example;
            if (fact.Hint is not null) diagnostic["hint"] = fact.Hint;
            result.Add(diagnostic);
        }

        return result;
    }
}
