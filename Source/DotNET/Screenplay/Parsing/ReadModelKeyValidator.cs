// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Checks declared read-model keys and named single-instance lookups.
/// </summary>
internal static partial class ReadModelKeyValidator
{
    internal static void Validate(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context)
    {
        var models = declarations.Slices.SelectMany(entry => entry.Slice.ReadModels ?? []).ToArray();
        var allowed = new HashSet<PropertySyntax>(models.SelectMany(model => model.Properties), ReferenceEqualityComparer.Instance);
        var owners = new KeyOwners(allowed, context);
        owners.VisitApplication(application);
        WarnOnDoubtfulIdentifiers(declarations, context);
        if (!owners.RequiresLookups) return;
        ReadModelProjectionKeys.Validate(application, declarations, context);
        var checks = new KeyChecks(declarations, context);
        foreach (var model in models)
        {
            checks.ValidateDeclaration(model);
        }
        foreach (var (slice, scope) in declarations.Slices)
        {
            checks.ValidateQueries(slice, scope);
            checks.ValidateReads(application, slice, scope);
            checks.ValidateSpecifications(slice, scope);
            checks.ValidateScreens(slice, scope);
        }
        checks.ValidateForms(application);
    }

    static void WarnOnDoubtfulIdentifiers(ConsistencyDeclarations declarations, ParserContext context)
    {
        foreach (var (slice, _) in declarations.Slices)
        {
            foreach (var model in slice.ReadModels ?? [])
            {
                if (ReadModelIdentity.DoubtfulIdentifier(slice, model) is not { } doubtful) continue;
                context.Warning(
                    DiagnosticCodes.DoubtfulReadModelIdentifier,
                    $"Read model '{model.Name}' is identified by '{doubtful.Chosen.Name}' only because its lists are looked up by {string.Join(", ", doubtful.LeftOut.Select(name => $"'{name}'"))} - mark the identifying property with 'key'",
                    doubtful.Chosen.Location);
            }
        }
    }

    private sealed partial class KeyChecks(ConsistencyDeclarations declarations, ParserContext context)
    {
        readonly ConsistencyDeclarations _declarations = declarations;
        readonly ParserContext _context = context;

        internal void ValidateDeclaration(ReadModelSyntax model)
        {
            var keys = model.Properties.Where(property => property.IsKey).ToArray();
            foreach (var duplicate in keys.GroupBy(property => property.Name, StringComparer.Ordinal).SelectMany(group => group.Skip(1)))
            {
                _context.Error(DiagnosticCodes.InvalidReadModelKey, $"Read-model key part '{duplicate.Name}' must be declared exactly once.", duplicate.Location);
            }
            if (keys.Length < 2) return;
            foreach (var property in keys.Where(property => _declarations.TypeProperties(property.Type.Name) is not null))
            {
                _context.Error(DiagnosticCodes.InvalidReadModelKey, "A read-model key part must be required and noncollection, cannot combine modifiers, and a multipart key must have scalar parts.", property.Location);
            }
        }

        void Complete(PropertySyntax[] key, IEnumerable<string> supplied, SourceLocation location)
        {
            var missing = key.Select(part => part.Name).Except(supplied, StringComparer.Ordinal).ToArray();
            if (missing.Length > 0)
            {
                _context.Error(DiagnosticCodes.IncompleteReadModelKey, $"Read-model lookup is missing key parts: {string.Join(", ", missing)}.", location);
            }
        }

        void Invalid(string message, SourceLocation location) => _context.Error(DiagnosticCodes.InvalidReadModelKeyLookup, message, location);
    }

    sealed class KeyOwners(HashSet<PropertySyntax> allowed, ParserContext context) : ScreenplaySyntaxWalker
    {
        internal bool RequiresLookups { get; private set; }

        public override void VisitProperty(PropertySyntax syntax)
        {
            if (syntax.IsKey)
            {
                if (allowed.Contains(syntax)) RequiresLookups = true;
                else context.Error(DiagnosticCodes.InvalidReadModelKey, "The key modifier is only valid on top-level read-model properties.", syntax.Location);
            }
            base.VisitProperty(syntax);
        }

        // A graph node's key is checked by the graph validator, not the read-model rules.
        public override void VisitGraphNode(GraphNodeSyntax syntax)
        {
        }

        public override void VisitGraphEdge(GraphEdgeSyntax syntax)
        {
        }

        public override void VisitQuery(QuerySyntax syntax)
        {
            RequiresLookups |= syntax.ByParts.Any();
            base.VisitQuery(syntax);
        }

        public override void VisitReads(ReadsSyntax syntax)
        {
            RequiresLookups |= syntax.ByParts.Any();
            base.VisitReads(syntax);
        }
    }
}
