// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

/// <summary>Admits detail reads only in command-produced event mappings: a whole scalar detail, or one member of a query-sourced detail.</summary>
internal sealed class IdentityAdmission(ApplicationSyntax application) : ScreenplaySyntaxWalker
{
    readonly HashSet<string> _details = (application.Identity?.Details ?? []).Select(detail => detail.Name).ToHashSet(StringComparer.Ordinal);
    readonly HashSet<string> _queryDetails = (application.Identity?.Details ?? []).Where(detail => detail.Source is QueryIdentitySourceSyntax).Select(detail => detail.Name).ToHashSet(StringComparer.Ordinal);
    readonly HashSet<ExpressionSyntax> _producedValues = new(ReferenceEqualityComparer.Instance);
    string _position = "this position";

    internal List<Diagnostic> Diagnostics { get; } = [];

    public override void VisitIdentity(IdentitySyntax syntax)
    {
        // Binding validates the separate query-key contract on the declarations.
    }

    public override void VisitCommand(CommandSyntax syntax)
    {
        var producedValues = syntax.Produces.SelectMany(produced => produced.Mappings).Select(mapping => mapping.Source).OfType<IdentityExpressionSyntax>().ToArray();
        _producedValues.UnionWith(producedValues);
        base.VisitCommand(syntax);
        _producedValues.ExceptWith(producedValues);
    }

    public override void VisitCondition(ConditionSyntax syntax) => Within("conditions", () => base.VisitCondition(syntax));

    public override void VisitComparisonCondition(ComparisonConditionSyntax syntax)
    {
        const string Identity = "$identity.";
        if (syntax.LeftExpression is null && syntax.Left.StartsWith(Identity, StringComparison.Ordinal))
            Refuse(syntax.Left[Identity.Length..], syntax.Location, "conditions");
        base.VisitComparisonCondition(syntax);
    }

    public override void VisitTag(TagSyntax syntax) => Within("tags", () => base.VisitTag(syntax));

    // The query binder checks by-sources, including identity details, with the specific source diagnostic.
    public override void VisitQuery(QuerySyntax syntax) => Within("queries", () => base.VisitQuery(syntax with { By = null, ByParts = [] }));

    public override void VisitGraphQuery(GraphQuerySyntax syntax) => base.VisitGraphQuery(syntax with { By = null });

    public override void VisitReaction(ReactionSyntax syntax) => Within("reactions", () => base.VisitReaction(syntax));

    public override void VisitIdentityExpression(IdentityExpressionSyntax syntax)
    {
        if (_producedValues.Contains(syntax))
        {
            var parts = syntax.Path.Split('.');
            if (_details.Contains(syntax.Path) || (parts.Length == 2 && _queryDetails.Contains(parts[0]))) return;
            if (_queryDetails.Contains(parts[0]))
            {
                Diagnostics.Add(Diagnostic.Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Identity detail path '{syntax.Path}' must name exactly one primitive or concept member of '{parts[0]}' (decision 0222).", syntax.Location));
                return;
            }
        }

        Refuse(syntax.Path, syntax.Location, _producedValues.Contains(syntax) ? "event mappings as a member path" : _position);
    }

    void Within(string position, Action visit)
    {
        var previous = _position;
        _position = position;
        visit();
        _position = previous;
    }

    void Refuse(string path, SourceLocation location, string position)
    {
        var detail = path.Split('.')[0];
        if (!_details.Contains(detail) || ContextExpressionSyntax.KnownIdentityProperties.Contains(detail)) return;
        Diagnostics.Add(Diagnostic.Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Identity detail '{detail}' is not admitted in {position} (decision 0204).", location));
    }
}
