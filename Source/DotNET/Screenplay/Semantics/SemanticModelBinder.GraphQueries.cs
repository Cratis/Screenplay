// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        SemanticGraphQuery? BindGraphQuery(GraphQuerySyntax query, DeclarationScope scope, SemanticAddress slice, Dictionary<string, SemanticGraph> graphs)
        {
            if (RefuseOpaqueMatchingFilters(query.Filters, query.Name, "graph")) return null;
            if (query.By is { Source: not null } part)
            {
                RefuseCallerSource(query.Name, part, "Graph queries do not support caller-sourced key parts.");
                return null;
            }

            if (!graphs.ContainsKey(query.Graph))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Graph query '{query.Name}' graph '{query.Graph}' is unresolved.", query.Location);
                return null;
            }

            if (!_readModels.TryGetValue(query.ReturnType.Name, out var readModel))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Graph query '{query.Name}' returns read model '{query.ReturnType.Name}', which is unresolved.", query.ReturnType.Location);
                return null;
            }

            var before = _diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            var arguments = (query.By is null ? [] : new[] { (Parameter: query.By, IsKey: true) })
                .Concat(query.Filters.Select(filter => (Parameter: filter, IsKey: false)))
                .Select(argument => new SemanticGraphQueryArgument(argument.Parameter.Name, BindTypeReference(argument.Parameter.Type), argument.IsKey)).ToImmutableArray();
            var returns = BindGraphReturns(query, readModel.Properties);

            static SemanticGraphPatternNode Node(GraphPatternNodeSyntax node) => new(node.Alias, node.Label);
            var matches = query.Matches.Select(match => new SemanticGraphMatch(
                match.IsOptional,
                Node(match.Start),
                [.. match.Hops.Select(hop => new SemanticGraphHop(hop.Alias, hop.Type, hop.Outgoing, Node(hop.Node)))])).ToImmutableArray();
            var conditions = query.Conditions.Select(condition => CheckedTimeCondition(query, graphs.GetValueOrDefault(query.Graph), condition.Alias, condition.Property, condition.Value) switch
            {
                PathExpressionSyntax argument => new SemanticGraphCondition(condition.Alias, condition.Property) { Argument = argument.Path },
                LiteralExpressionSyntax literal => new SemanticGraphCondition(condition.Alias, condition.Property) { Literal = BindLiteral(literal) },
                _ => null
            }).OfType<SemanticGraphCondition>().ToImmutableArray();
            var module = scope.Segments[0];
            var featurePath = scope.Segments.Skip(1).Take(scope.Segments.Count - 2).ToImmutableArray();
            var authorization = EffectiveAuthorization(query.Authorize, arguments.Where(argument => argument.IsKey).Select(argument => new SemanticProperty(default, argument.Name, argument.Type, false)), module, featurePath, queryFilterNames: query.Filters.Select(filter => filter.Name));
            var cardinality = SemanticQueryCardinality.One;
            if (query.ReturnType.IsCollection) cardinality = SemanticQueryCardinality.Many;
            else if (query.ReturnType.IsOptional) cardinality = SemanticQueryCardinality.ZeroOrOne;
            var collects = BindGraphCollects(query, readModel.Properties);
            if (_diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error) > before) return null;

            // ESM v79: the operation identity is the Query kind under the declaring slice, exactly as for an ordinary query.
            var operationId = Resolve(SemanticAddress.ForQuery(slice, query.Name), query.Location);
            var declaringSlice = documents.IdentityCatalog.ResolveSemanticAssignment(slice).Id;
            return new(query.Name, query.Graph, readModel.Model.Id, cardinality, query.IsObservable ? SemanticQueryDelivery.Live : SemanticQueryDelivery.Snapshot, arguments, matches, conditions, returns)
            {
                Authorization = authorization,
                Collects = collects,
                Id = operationId,
                DeclaringSlice = declaringSlice
            };
        }

        ImmutableArray<SemanticGraphReturn> BindGraphReturns(GraphQuerySyntax query, Dictionary<string, SemanticProperty> properties)
        {
            var returns = ImmutableArray.CreateBuilder<SemanticGraphReturn>();
            foreach (var @return in query.Returns)
            {
                if (properties.TryGetValue(@return.Property, out var property)) returns.Add(new(property.Id, @return.Alias, @return.Source));
                else Error(DiagnosticCodes.InvalidSemanticBinding, $"Graph query '{query.Name}' returns '{@return.Property}', which read model '{query.ReturnType.Name}' does not declare.", @return.Location);
            }

            return returns.ToImmutable();
        }

        ImmutableArray<SemanticGraphCollect> BindGraphCollects(GraphQuerySyntax query, Dictionary<string, SemanticProperty> properties)
        {
            var collects = ImmutableArray.CreateBuilder<SemanticGraphCollect>();
            foreach (var collect in query.Collects)
            {
                if (!properties.TryGetValue(collect.Property, out var property))
                {
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"Graph query '{query.Name}' collects '{collect.Property}', which read model '{query.ReturnType.Name}' does not declare.", collect.Location);
                    continue;
                }

                var declaration = (syntax.Types ?? []).FirstOrDefault(type => _types.TryGetValue(type.Name, out var registered) && registered.Id == property.Type.Target);
                if (property.Type.Kind != SemanticTypeReferenceKind.CompositeType || declaration is null)
                {
                    Error(DiagnosticCodes.GraphCollectTargetMismatch, $"Graph query '{query.Name}' collects '{collect.Property}', which is not a composite type.", collect.Location);
                    continue;
                }

                var owner = _types[declaration.Name];
                var members = BindGraphCollectMembers(collect, owner.Address);

                var hop = new SemanticGraphHop(collect.Hop.Alias, collect.Hop.Type, collect.Hop.Outgoing, new(collect.Hop.Node.Alias, collect.Hop.Node.Label));
                var cardinality = property.Type.IsCollection ? SemanticGraphCollectCardinality.Many : SemanticGraphCollectCardinality.One;
                collects.Add(new(property.Id, collect.From, hop, cardinality, owner.Id, members));
            }

            return collects.ToImmutable();
        }

        ImmutableArray<SemanticGraphCollectMember> BindGraphCollectMembers(GraphCollectSyntax collect, SemanticAddress owner)
        {
            var members = ImmutableArray.CreateBuilder<SemanticGraphCollectMember>();
            foreach (var @return in collect.Returns)
            {
                var id = documents.IdentityCatalog.ResolveSemanticAssignment(SemanticAddress.ForProperty(owner, @return.Property)).Id;
                var kind = @return.Alias == collect.Hop.Node.Alias ? SemanticGraphCollectMemberKind.Property : SemanticGraphCollectMemberKind.EdgeProperty;
                members.Add(new(id, kind, @return.Source));
            }

            return members.ToImmutable();
        }
    }
}
