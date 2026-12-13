// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Parsing;

internal static partial class ReadModelKeyValidator
{
    private sealed partial class KeyChecks
    {
        internal void ValidateSpecifications(SliceSyntax slice, DeclarationScope scope)
        {
            foreach (var specification in slice.Specifications)
            {
                foreach (var state in (specification.GivenReadModels ?? []).Concat(specification.ThenReadModels ?? []))
                {
                    ValidateState(state, scope);
                }
                foreach (var absent in specification.ThenAbsentReadModels)
                {
                    ValidateAbsent(absent, scope);
                }
            }
        }

        void ValidateState(SpecificationReadModelSyntax state, DeclarationScope scope)
        {
            var key = _declarations.ViewKey(state.Name, scope);
            if (key.Length < 2 && !key.Any(property => property.IsKey)) return;
            foreach (var missing in key.Where(part => !state.Properties.Any(value => value.Property == part.Name)))
            {
                _context.Error(DiagnosticCodes.MissingSpecificationReadModelIdentifier, $"Specification read model '{state.Name}' must state key part '{missing.Name}' in this block.", state.Location, DiagnosticArguments.Empty.With("readmodel", DiagnosticArgument.Text(state.Name)).With("property", DiagnosticArgument.Text(missing.Name)));
            }
        }

        void ValidateAbsent(SpecificationAbsentReadModelSyntax absent, DeclarationScope scope)
        {
            var key = _declarations.ViewKey(absent.Name, scope);
            if (key.Length < 2) return;
            var names = absent.Key is ObjectExpressionSyntax obj ? obj.Members.Select(member => member.Name).ToArray() : [];
            Complete(key, names, absent.Location);
            foreach (var name in names.Where(name => !key.Any(part => part.Name == name))) Invalid($"Unknown key part '{name}'.", absent.Location);
            if (absent.Key is ObjectExpressionSyntax value)
            {
                SpecificationValueConsistencyValidator.ValidateValues(value.Members.Select(member => new PropertyMappingSyntax(member.Name, member.Value, member.Location)), key, _declarations, _context);
            }
        }
    }
}
