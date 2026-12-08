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

    void FindTones(IEnumerable<ScreenDirectiveSyntax> directives)
    {
        foreach (var directive in ScreenplayValidator.AllDirectives(directives))
        {
            switch (directive)
            {
                case ScreenDataSyntax data when DataQuery(data)?.Query.Tones.SingleOrDefault() is { } tone:
                    _tones.TryAdd(data.Type.Name, tone);
                    break;
                case ScreenNeedSyntax need when adoption?.Provisions.FirstOrDefault(candidate => candidate.Need == need.Name) is { } provision &&
                    index.Query(slice, provision.Query)?.Query.Tones.SingleOrDefault() is { } adopted:
                    _tones.TryAdd(need.Name, adopted);
                    _provisionMappings[need.Name] = provision.Mappings.ToDictionary(mapping => mapping.Field, mapping => mapping.Path, StringComparer.Ordinal);
                    break;
            }
        }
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
