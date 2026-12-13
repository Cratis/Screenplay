// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Checks a graph query against the graph it reads and the read model it returns: labels, edge types and directions,
/// aliases, arguments and the properties of every row.
/// </summary>
internal static partial class GraphQueryValidator
{
    internal static void Validate(GraphQuerySyntax query, Dictionary<string, GraphSyntax> graphs, Dictionary<string, ReadModelSyntax> readModels, Dictionary<string, TypeSyntax> types, ParserContext context)
    {
        if (query.Graph.Length == 0) return;
        if (!graphs.TryGetValue(query.Graph, out var graph))
        {
            context.Error(DiagnosticCodes.UnknownGraphQueryReference, $"Query '{query.Name}' reads unknown graph '{query.Graph}' - declare it with 'graph {query.Graph}'", query.Location);
            return;
        }

        new QueryValidation(query, graph, context).Validate(readModels, types);
    }

    private sealed partial class QueryValidation(GraphQuerySyntax query, GraphSyntax graph, ParserContext context)
    {
        readonly GraphQuerySyntax _query = query;
        readonly ParserContext _context = context;
        readonly Dictionary<string, (bool IsNode, string Name, bool Optional)> _aliases = new(StringComparer.Ordinal);

        internal void Validate(Dictionary<string, ReadModelSyntax> readModels, Dictionary<string, TypeSyntax> types)
        {
            foreach (var match in _query.Matches) ValidateMatch(match);

            var collects = _query.Collects.ToList();
            ValidateCollectPatterns(collects);
            ValidateConditions();
            ValidateReturns(readModels, types, collects.Count > 0);
        }

        static bool IsRootMatch(GraphMatchSyntax match) => !match.IsOptional && !match.Hops.Any() && match.Start.Alias is not null;

        void ValidateMatch(GraphMatchSyntax match)
        {
            var previous = match.Start;
            CheckNode(match.Start, match.IsOptional, allowSharedNode: true);
            foreach (var hop in match.Hops)
            {
                CheckHop(hop, previous, match.IsOptional);
                CheckNode(hop.Node, match.IsOptional, allowSharedNode: true);
                previous = hop.Node;
            }
        }

        void ValidateCollectPatterns(List<GraphCollectSyntax> collects)
        {
            if (collects.Count == 0) return;
            var root = ValidateCollectShape();
            foreach (var collect in collects) ValidateCollectPattern(collect, root);
            if (root is not null) ValidateCollectAliases(root, collects);
        }

        // A query that collects reads like a view: one 'match' of its root node alone, so every row is one root.
        GraphPatternNodeSyntax? ValidateCollectShape()
        {
            var matches = _query.Matches.ToList();
            if (matches.Count == 1 && IsRootMatch(matches[0])) return matches[0].Start;

            _context.Error(DiagnosticCodes.GraphCollectQueryShape, $"Query '{_query.Name}' collects, so it needs exactly one 'match <alias>:<Label>' of its root node alone - follow edges from the root with 'collect'", _query.Location);
            return matches.FirstOrDefault()?.Start is { Alias: not null } start ? start : null;
        }

        void ValidateCollectPattern(GraphCollectSyntax collect, GraphPatternNodeSyntax? root)
        {
            if (root is not null && collect.From != root.Alias)
            {
                _context.Error(DiagnosticCodes.InvalidGraphCollect, $"Collect '{collect.Property}' starts at '{collect.From}', but query '{_query.Name}' collects from its root '{root.Alias}'", collect.Location);
            }

            CheckHop(collect.Hop, root, optional: false);
            CheckNode(collect.Hop.Node, optional: false, allowSharedNode: false);
        }

        void ValidateCollectAliases(GraphPatternNodeSyntax root, List<GraphCollectSyntax> collects)
        {
            var edges = collects.Where(collect => collect.Hop.Alias is not null).Select(collect => collect.Hop.Alias).ToHashSet(StringComparer.Ordinal);
            foreach (var condition in _query.Conditions.Where(condition => edges.Contains(condition.Alias)))
            {
                _context.Error(DiagnosticCodes.GraphCollectQueryShape, $"Condition on '{condition.Alias}' names a collected edge - a condition selects roots by a property of the root or of a collected node", condition.Location);
            }

            foreach (var @return in _query.Returns.Where(@return => @return.Alias != root.Alias))
            {
                _context.Error(DiagnosticCodes.GraphCollectQueryShape, $"'{@return.Property}' is returned from '{@return.Alias}', but a query that collects returns its scalar properties from its root '{root.Alias}'", @return.Location);
            }
        }

        void CheckHop(GraphPatternHopSyntax hop, GraphPatternNodeSyntax? previous, bool optional)
        {
            var edge = graph.Edges.FirstOrDefault(candidate => candidate.Type == hop.Type);
            if (edge is null)
            {
                _context.Error(DiagnosticCodes.UnknownGraphQueryReference, $"Graph '{graph.Name}' does not declare edge '{hop.Type}'", hop.Location);
            }
            else if (previous is not null)
            {
                CheckEdgeDirection(hop, previous, edge);
            }

            if (hop.Alias is not null) Declare(hop.Alias, (false, hop.Type, optional), hop.Location);
        }

        void CheckEdgeDirection(GraphPatternHopSyntax hop, GraphPatternNodeSyntax previous, GraphEdgeSyntax edge)
        {
            var (from, to) = hop.Outgoing ? (previous.Label, hop.Node.Label) : (hop.Node.Label, previous.Label);
            if (edge.Source != from || edge.Target != to)
            {
                _context.Error(DiagnosticCodes.GraphQueryEdgeMismatch, $"Edge '{hop.Type}' of graph '{graph.Name}' goes from '{edge.Source}' to '{edge.Target}', not from '{from}' to '{to}'", hop.Location);
            }
        }

        void CheckNode(GraphPatternNodeSyntax node, bool optional, bool allowSharedNode)
        {
            if (graph.Nodes.All(candidate => candidate.Label != node.Label))
            {
                _context.Error(DiagnosticCodes.UnknownGraphQueryReference, $"Graph '{graph.Name}' does not declare node '{node.Label}'", node.Location);
            }

            if (node.Alias is null) return;
            if (allowSharedNode && IsSharedNode(node.Alias, node.Label)) return;
            Declare(node.Alias, (true, node.Label, optional), node.Location);
        }

        // A node that an earlier pattern already binds is the same node again: that is how two paths share a start.
        bool IsSharedNode(string alias, string label) => _aliases.TryGetValue(alias, out var existing) && existing.IsNode && existing.Name == label;

        void Declare(string alias, (bool IsNode, string Name, bool Optional) target, SourceLocation location)
        {
            if (!_aliases.TryAdd(alias, target))
            {
                _context.Error(DiagnosticCodes.DuplicateGraphQueryAlias, $"Alias '{alias}' is used twice in query '{_query.Name}'", location);
            }
        }

        void ValidateConditions()
        {
            var arguments = _query.Filters.Concat(_query.By is null ? [] : [_query.By]).ToDictionary(argument => argument.Name, StringComparer.Ordinal);
            foreach (var condition in _query.Conditions) ValidateCondition(condition, arguments);
        }

        void ValidateCondition(GraphConditionSyntax condition, Dictionary<string, QueryParameterSyntax> arguments)
        {
            var property = ResolveProperty(condition.Alias, condition.Property, condition.Location);
            if (condition.Value is not PathExpressionSyntax argument) return;
            if (!arguments.TryGetValue(argument.Path, out var declared))
            {
                _context.Error(DiagnosticCodes.GraphQueryArgumentMismatch, $"Condition uses '${argument.Path}', which query '{_query.Name}' does not declare - declare it with 'by' or 'filter'", condition.Location);
            }
            else if (property is not null && declared.Type.Name != property.Type.Name)
            {
                _context.Error(DiagnosticCodes.GraphQueryArgumentMismatch, $"'${argument.Path}' is a {declared.Type.Name}, but '{condition.Alias}.{condition.Property}' is a {property.Type.Name}", condition.Location);
            }
        }

        PropertySyntax? ResolveProperty(string alias, string name, SourceLocation location)
        {
            if (!_aliases.TryGetValue(alias, out var target))
            {
                _context.Error(DiagnosticCodes.UnknownGraphQueryReference, $"'{alias}' is not an alias of the pattern - name it as '{alias}:Label' in a 'match'", location);
                return null;
            }

            var properties = target.IsNode
                ? graph.Nodes.FirstOrDefault(candidate => candidate.Label == target.Name)?.Properties
                : graph.Edges.FirstOrDefault(candidate => candidate.Type == target.Name)?.Properties;
            var property = properties?.FirstOrDefault(candidate => candidate.Name == name);
            if (property is null && properties is not null)
            {
                _context.Error(DiagnosticCodes.UnknownGraphQueryReference, $"{(target.IsNode ? "Node" : "Edge")} '{target.Name}' does not declare property '{name}'", location);
            }

            return property;
        }
    }
}
