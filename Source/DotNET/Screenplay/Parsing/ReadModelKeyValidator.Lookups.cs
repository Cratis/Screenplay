// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class ReadModelKeyValidator
{
    private sealed partial class KeyChecks
    {
        internal void ValidateQueries(SliceSyntax slice, DeclarationScope scope)
        {
            foreach (var query in slice.Queries)
            {
                ValidateQuery(query, scope);
            }
        }

        internal void ValidateReads(ApplicationSyntax application, SliceSyntax slice, DeclarationScope scope)
        {
            foreach (var command in slice.Commands)
            {
                ValidateReadLookups(command.Reads ?? [], command.Properties, scope);
            }
            foreach (var trigger in slice.Reactions.SelectMany(reaction => reaction.Triggers))
            {
                var properties = TriggerProperties(application, trigger, scope);
                ValidateReadLookups(trigger.Reads ?? [], properties, scope);
            }
        }

        static bool IsRequired(TypeRefSyntax type) => !type.IsOptional && !type.IsCollection;

        static bool IsImplicitSingleKey(PropertySyntax[] key, QuerySyntax query) => key.Length == 1 && !key[0].IsKey && !query.ByParts.Any();

        void ValidateReadLookups(IEnumerable<ReadsSyntax> reads, IEnumerable<PropertySyntax>? sources, DeclarationScope scope)
        {
            foreach (var read in reads) ValidateRead(read, sources, scope);
        }

        void ValidateQuery(QuerySyntax query, DeclarationScope scope)
        {
            var key = _declarations.ViewKey(query.ReturnType.Name, scope);
            QueryParameterSyntax[] parts = query.By is { } by ? [by] : [.. query.ByParts];
            if (key.Length == 0 || IsImplicitSingleKey(key, query)) return;
            if (parts.Length == 0)
            {
                ValidateQueryWithoutLookup(query, key);
                return;
            }

            RejectSingleKeyByBlock(key, query.ByParts.Any(), query.Location);
            if (!query.ReturnType.IsCollection) Complete(key, parts.Select(part => part.Name), query.Location);
            foreach (var part in parts)
            {
                ValidateQueryPart(key, part);
            }
        }

        void ValidateQueryWithoutLookup(QuerySyntax query, PropertySyntax[] key)
        {
            if (!query.ReturnType.IsCollection && key.Any(property => property.IsKey)) Complete(key, [], query.Location);
        }

        void ValidateQueryPart(PropertySyntax[] key, QueryParameterSyntax part)
        {
            var target = key.FirstOrDefault(property => property.Name == part.Name);
            if (!CompatibleQueryPart(part.Type, target))
            {
                Invalid($"Query key part '{part.Name}' must name a key property with its required compatible type.", part.Location);
            }
        }

        void ValidateRead(ReadsSyntax read, IEnumerable<PropertySyntax>? sources, DeclarationScope scope)
        {
            if (read.By is null && !read.ByParts.Any()) return;
            var key = _declarations.ViewKey(read.ReadModel, scope);
            if (key.Length == 0) return;
            if (!read.ByParts.Any())
            {
                ValidateReadShorthand(read, key);
                return;
            }

            RejectSingleKeyByBlock(key, true, read.Location);
            Complete(key, read.ByParts.Select(part => part.Property), read.Location);
            foreach (var part in read.ByParts)
            {
                ValidateReadPart(key, sources, part);
            }
        }

        void ValidateReadShorthand(ReadsSyntax read, PropertySyntax[] key)
        {
            if (key.Length > 1) Complete(key, read.By is null ? [] : [read.By], read.Location);
        }

        void ValidateReadPart(PropertySyntax[] key, IEnumerable<PropertySyntax>? sources, PropertyMappingSyntax part)
        {
            var target = key.FirstOrDefault(property => property.Name == part.Property);
            if (target is null || !MatchesReadSource(part.Source, sources, target))
            {
                Invalid($"Read key part '{part.Property}' requires a required, noncollection property path of the key part's type, not a literal or unknown part.", part.Location);
            }
        }

        bool MatchesReadSource(ExpressionSyntax expression, IEnumerable<PropertySyntax>? sources, PropertySyntax target) =>
            expression is PathExpressionSyntax path && (sources is null || CompatibleKeyPart(RequiredSource(sources, path.Path), target));

        PropertySyntax? RequiredSource(IEnumerable<PropertySyntax> properties, string path)
        {
            var segments = path.Split('.');
            var current = properties;
            for (var index = 0; index < segments.Length; index++)
            {
                var matches = current.Where(property => property.Name == segments[index]).ToArray();
                if (matches.Length != 1 || !IsRequired(matches[0].Type)) return null;
                if (index == segments.Length - 1) return matches[0];
                current = _declarations.TypeProperties(matches[0].Type.Name) ?? [];
            }

            return null;
        }

        PropertySyntax[]? TriggerProperties(ApplicationSyntax application, ReactionTriggerSyntax trigger, DeclarationScope scope)
        {
            var properties = trigger.Data.Where(datum => datum.Type is not null)
                .Select(datum => new PropertySyntax(datum.Name, datum.Type!, datum.Location)).ToArray();
            if (trigger.Source is not NamedTriggerSourceSyntax named) return properties;

            var source = _declarations.Event(named.Name, scope)?.Properties;
            if (source is null && application.Imports.Any(import => import.Name == named.Name)) return null;

            var triggerValues = (application.Triggers ?? []).SingleOrDefault(declared => declared.Name == named.Name)?.Data
                .Where(datum => datum.Type is not null && trigger.Data.Any(selected => selected.Name == datum.Name))
                .Select(datum => new PropertySyntax(datum.Name, datum.Type!, datum.Location));
            return [.. properties.Concat(source ?? triggerValues ?? []).DistinctBy(property => property.Name)];
        }

        void RejectSingleKeyByBlock(PropertySyntax[] key, bool usesByBlock, SourceLocation location)
        {
            if (usesByBlock && key.Length == 1) Invalid("A by block cannot look up a single-key view.", location);
        }

        bool CompatibleQueryPart(TypeRefSyntax type, PropertySyntax? target) =>
            target is not null && IsRequired(type) && _declarations.Compatible(type, target.Type) != false;

        bool CompatibleKeyPart(PropertySyntax? source, PropertySyntax? target) =>
            target is not null && source is not null && _declarations.Compatible(source.Type, target.Type) != false;
    }
}
