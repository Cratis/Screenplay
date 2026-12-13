// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class ReactionRefusalValidator
{
    sealed class ValueWalker(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context) : ScreenplaySyntaxWalker
    {
        DeclarationScope? _scope;
        InvocationRefusalSyntax? _branch;
        IEnumerable<PropertySyntax>? _properties;
        TypeRefSyntax? _target;
        bool _mapping;

        public override void VisitSlice(SliceSyntax syntax)
        {
            _scope = declarations.Slices.First(entry => ReferenceEquals(entry.Slice, syntax)).Scope;
            base.VisitSlice(syntax);
            _scope = null;
        }

        public override void VisitInvocationRefusal(InvocationRefusalSyntax syntax)
        {
            _branch = syntax;
            base.VisitInvocationRefusal(syntax);
            _branch = null;
        }

        public override void VisitProduces(ProducesSyntax syntax)
        {
            if (_branch is null || _scope is null)
            {
                base.VisitProduces(syntax);
                return;
            }

            VisitNode(syntax);
            if (syntax.For is not null) VisitExpression(syntax.For);
            if (syntax.When is not null) VisitCondition(syntax.When);
            foreach (var tag in syntax.Tags ?? []) VisitTag(tag);
            _properties = declarations.Event(syntax.Event, _scope)?.Properties;
            foreach (var mapping in syntax.Mappings) VisitPropertyMapping(mapping);
            _properties = null;
        }

        public override void VisitPropertyMapping(PropertyMappingSyntax syntax)
        {
            _mapping = _branch is not null;
            _target = declarations.Property(_properties, syntax.Property, out _)?.Type;
            base.VisitPropertyMapping(syntax);
            _target = null;
            _mapping = false;
        }

        public override void VisitObjectMember(ObjectMemberSyntax syntax)
        {
            var parent = _target;
            _target = declarations.Property(parent is null ? null : declarations.TypeProperties(parent.Name), syntax.Name, out _)?.Type;
            base.VisitObjectMember(syntax);
            _target = parent;
        }

        public override void VisitListExpression(ListExpressionSyntax syntax)
        {
            var parent = _target;
            _target = parent is null ? null : parent with { IsCollection = false };
            base.VisitListExpression(syntax);
            _target = parent;
        }

        public override void VisitRefusalExpression(RefusalExpressionSyntax syntax)
        {
            if (!AllowsRefusalMember(syntax.Member))
            {
                context.Error(DiagnosticCodes.InvalidRefusalValue, $"'$refusal.{syntax.Member}' is only available in a refusal branch's event mapping; constraint requires 'by constraint'.", syntax.Location);
            }
            else if (_target is { } target && !AcceptsString(target))
            {
                context.Error(DiagnosticCodes.InvalidRefusalValue, $"'$refusal.{syntax.Member}' is a String value, incompatible with '{target.Name}'.", syntax.Location);
            }

            base.VisitRefusalExpression(syntax);
        }

        bool AllowsRefusalMember(string member)
        {
            if (!_mapping || _branch is null) return false;
            return member switch
            {
                "reason" or "message" => true,
                "constraint" => _branch.Selector == "constraint",
                _ => false
            };
        }

        bool AcceptsString(TypeRefSyntax target)
        {
            if (target.IsCollection) return false;
            return declarations.Compatible(new("String", false, false, target.Location), target) != false ||
                application.Concepts.Any(concept => concept.Name == target.Name && concept.Type == "String");
        }
    }
}
