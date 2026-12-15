// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        static DiagnosticArguments CallerPartArguments(string query, QueryParameterSyntax part) => DiagnosticArguments.Empty
            .With("query", DiagnosticArgument.Text(query)).With("part", DiagnosticArgument.Text(part.Name));

        SemanticQueryArgumentSource? BindCallerSource(string query, QueryParameterSyntax part, SemanticTypeReference type)
        {
            if (part.Source is null) return null;
            var path = part.Source switch
            {
                IdentityExpressionSyntax identity => $"identity.{identity.Path}",
                ContextExpressionSyntax context => context.Path,
                _ => null
            };
            if (SemanticCallerQueryKeys.Parse(path) is not { } source)
            {
                RefuseCallerSource(query, part, "Use $identity.id or $identity.userName.");
                return null;
            }

            if (SemanticCallerQueryKeys.Fits(source, type, IsTextConcept)) return source;
            Error(
                DiagnosticCodes.CallerSourcedQueryPartType,
                $"Query '{query}' part '{part.Name}' must be String or a String concept to take its value from the caller.",
                part.Location,
                CallerPartArguments(query, part).With("type", DiagnosticArgument.Text(ScreenplaySyntaxText.TypeRef(part.Type))));
            return null;
        }

        bool IsTextConcept(SemanticId id) => syntax.Concepts.Any(concept => !concept.IsEnum && Primitive(concept.Type) == SemanticPrimitiveType.Text &&
            _concepts[concept.Name].Id == id);

        void RefuseCallerSource(string query, QueryParameterSyntax part, string reason)
        {
            var source = ScreenplaySyntaxText.Expression(part.Source!);
            Error(
                DiagnosticCodes.UnsupportedCallerSourcedQueryPart,
                $"Query '{query}' part '{part.Name}' cannot take its value from '{source}'. {reason}",
                part.Location,
                CallerPartArguments(query, part).With("source", DiagnosticArgument.Text(source)));
        }
    }
}
