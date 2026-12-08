// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Ui;

internal sealed partial class UiScreenReader
{
    (string Slice, QuerySyntax Query)? DataQuery(ScreenDataSyntax data) => data.Query.Contains('.', StringComparison.Ordinal)
        ? index.ResolveQuery(declaredAt ?? slice, data.Query)
        : index.Query(declaredAt ?? slice, data.Query, nearest: declaredAt is not null);

    IEnumerable<(string Target, QuerySyntax? Query)> TableQueries(IEnumerable<ScreenDirectiveSyntax> directives)
    {
        foreach (var directive in ScreenplayValidator.AllDirectives(directives))
        {
            switch (directive)
            {
                case ScreenDataSyntax data:
                    yield return (data.Type.Name, DataQuery(data)?.Query);
                    break;
                case ScreenNeedSyntax need when adoption?.Provisions.FirstOrDefault(candidate => candidate.Need == need.Name) is { } provision:
                    var query = index.Query(slice, provision.Query)?.Query;
                    if (query?.Tones.Any() == true)
                    {
                        _provisionMappings[need.Name] = provision.Mappings.ToDictionary(mapping => mapping.Field, mapping => mapping.Path, StringComparer.Ordinal);
                    }
                    yield return (need.Name, query);
                    break;
            }
        }
    }

    QueryToneSyntax? ToneForTable(string target)
    {
        // A table names a target, not a query. Never borrow a tone from another query over that target.
        var queries = _tableQueries[target].Distinct<QuerySyntax?>(ReferenceEqualityComparer.Instance).Take(2).ToArray();
        return queries.Length == 1 ? queries[0]?.Tones.SingleOrDefault() : null;
    }

    UiField TableField(string target, ScreenColumnSyntax column, QueryToneSyntax? tone)
    {
        var field = new UiField(column.Property, column.Label);
        var path = _provisionMappings.GetValueOrDefault(target)?.GetValueOrDefault(column.Property) ?? column.Property;
        if (tone is null || path != tone.Field) return field;
        var outcomes = tone.Otherwise is { } fallback ? tone.Cases.Append(fallback) : tone.Cases;
        var tones = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var outcome in outcomes) tones.TryAdd(outcome.Label, outcome.Tone.ToString().ToLowerInvariant());
        return field with { Kind = "status", Tones = tones };
    }
}
