// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        string? _refusalSelector;

        static bool IsRequiredInput(SemanticProperty property) => !property.IsGenerated && !property.Type.IsOptional;

        static bool HasValidRefusalSelector(InvocationRefusalSyntax branch) => branch.Selector switch
        {
            "constraint" => true,
            "any" or "validation" or "authorization" => branch.Constraint is null,
            _ => false
        };

        SemanticInvocation? BindInvocation(ReactionOccurrence scope, InvokesSyntax invoked, Dictionary<string, SemanticCommand?> commands)
        {
            if (invoked.IsAbility) return BindAbilityInvocation(scope.Reaction, scope.Kind, invoked, scope.Root, scope.Values);

            if (!commands.TryGetValue(ShortName(invoked.Command), out var command) || command is null)
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Reaction '{scope.Reaction.Name}' invokes '{invoked.Command}', which is not one declared command.", invoked.Location);
                return null;
            }

            var mappings = BindInvocationMappings(scope, invoked, command);
            ReportMissingInvocationInputs(scope.Reaction, invoked, command);
            return new(command.Id, mappings) { OnRefused = BindRefusals(scope, invoked) };
        }

        ImmutableArray<SemanticPropertyMapping> BindInvocationMappings(ReactionOccurrence scope, InvokesSyntax invoked, SemanticCommand command)
        {
            var properties = command.Properties.ToDictionary(_ => _.Name, StringComparer.Ordinal);
            var routedInputs = SemanticEventRouting.RoutedInputs(command);
            var mappings = ImmutableArray.CreateBuilder<SemanticPropertyMapping>();
            foreach (var mapping in invoked.Mappings)
            {
                if (!properties.TryGetValue(mapping.Property, out var target))
                {
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"Reaction '{scope.Reaction.Name}' gives '{invoked.Command}' the value '{mapping.Property}', which the command does not declare.", mapping.Location);
                    continue;
                }

                if (!CanBindInvocationInput(scope, command, mapping, target)) continue;
                if (BindOccurrenceSource(mapping.Source, target.Type, new(scope.Root, scope.Values, "invocation mapping"), routedInputs.Contains(target.Id)) is { } source)
                {
                    mappings.Add(new(target.Id, source));
                }
            }

            return mappings.ToImmutable();
        }

        bool CanBindInvocationInput(ReactionOccurrence scope, SemanticCommand command, PropertyMappingSyntax mapping, SemanticProperty target)
        {
            if (target.IsGenerated)
            {
                Error(DiagnosticCodes.GeneratedPropertySuppliedAsInput, $"Reaction '{scope.Reaction.Name}' cannot map generated property '{target.Name}' of command '{command.Name}'; map request inputs only.", mapping.Location);
                return false;
            }

            return IsCompatibleMapping(mapping, scope.Values, target, $"command '{command.Name}'");
        }

        void ReportMissingInvocationInputs(ReactionSyntax reaction, InvokesSyntax invoked, SemanticCommand command)
        {
            foreach (var missing in command.Properties.Where(IsRequiredInput).Where(property => !invoked.Mappings.Any(mapping => mapping.Property == property.Name)))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Reaction '{reaction.Name}' must give '{invoked.Command}' its required value '{missing.Name}'.", invoked.Location);
            }
        }

        ImmutableArray<SemanticInvocationRefusal> BindRefusals(ReactionOccurrence scope, InvokesSyntax invoked)
        {
            var branches = ImmutableArray.CreateBuilder<SemanticInvocationRefusal>();
            foreach (var branch in invoked.OnRefused)
            {
                if (BindRefusal(scope, branch) is { } bound) branches.Add(bound);
            }

            return branches.ToImmutable();
        }

        SemanticInvocationRefusal? BindRefusal(ReactionOccurrence scope, InvocationRefusalSyntax branch)
        {
            if (!HasValidRefusalSelector(branch) || branch.Acknowledge == branch.Produces.Any())
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, "A refusal branch needs a valid selector and either acknowledgement or event productions.", branch.Location);
                return null;
            }

            _refusalSelector = branch.Selector;
            try
            {
                return new(
                    branch.Selector,
                    branch.Constraint is null ? null : ShortName(branch.Constraint),
                    [.. branch.Produces.Select(produced => BindReactionProduces(scope, produced)).OfType<SemanticProducedEvent>()]);
            }
            finally
            {
                _refusalSelector = null;
            }
        }
    }
}
