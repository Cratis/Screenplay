// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal sealed partial class OperationValidator(ConsistencyDeclarations declarations, ResponseValueTypes values, ParserContext context)
{
    readonly ConsistencyDeclarations _declarations = declarations;
    readonly ResponseValueTypes _values = values;
    readonly ParserContext _context = context;

    internal static void Validate(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context) =>
        new OperationValidator(declarations, new ResponseValueTypes(application), context).ValidateApplication(application);

    void ValidateApplication(ApplicationSyntax application)
    {
        var systems = application.Systems.ToLookup(system => system.Name, StringComparer.Ordinal);
        foreach (var duplicate in systems.SelectMany(group => group.Skip(1)))
        {
            _context.Error(DiagnosticCodes.InvalidSystemDeclaration, $"System '{duplicate.Name}' is declared more than once.", duplicate.Location);
        }

        var knownTypes = PrimitiveNames.In(application).Concat(application.Concepts.Select(node => node.Name)).Concat((application.Types ?? []).Select(node => node.Name))
            .Concat(application.Imports.Select(node => node.Name)).ToHashSet(StringComparer.Ordinal);
        foreach (var system in application.Systems)
        {
            ValidateAbilityTypes(system, knownTypes);
        }

        foreach (var (slice, scope) in _declarations.Slices)
        {
            ValidateDeclarations(slice, systems, knownTypes);
            ValidateProductions(slice, scope);
            ValidateSpecifications(slice, scope);
        }
    }

    void ValidateAbilityTypes(SystemSyntax system, HashSet<string> knownTypes)
    {
        foreach (var ability in system.Abilities)
        {
            foreach (var property in ability.Inputs.Concat(ability.Returns).Where(property => !knownTypes.Contains(property.Type.Name)))
            {
                _context.Error(DiagnosticCodes.UnknownAbilityType, $"Unknown type '{property.Type.Name}' on '{property.Name}' of ability '{system.Name}.{ability.Name}'.", property.Location);
            }
        }
    }

    void ValidateDeclarations(SliceSyntax slice, ILookup<string, SystemSyntax> systems, HashSet<string> knownTypes)
    {
        var operations = OperationDeclarations.In(slice).ToArray();
        var eventNames = EventDeclarations.In(slice).Select(node => node.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var group in operations.GroupBy(node => node.Name, StringComparer.Ordinal))
        {
            foreach (var node in eventNames.Contains(group.Key) ? group : group.Skip(1))
            {
                _context.Error(DiagnosticCodes.ProductionDeclarationCollision, $"Operation '{node.Name}' collides with another event or operation in slice '{slice.Name}'.", node.Location);
            }
        }

        foreach (var operation in operations)
        {
            ValidateDeclaration(operation, systems, knownTypes);
        }
    }

    void ValidateDeclaration(OperationSyntax operation, ILookup<string, SystemSyntax> systems, HashSet<string> knownTypes)
    {
        if (operation.Uses.Length > 0 && systems[operation.Uses].Count() != 1)
        {
            _context.Error(DiagnosticCodes.InvalidSystemReference, $"Operation '{operation.Name}' must use one declared system; '{operation.Uses}' does not resolve uniquely.", operation.DirectiveLocations.GetValueOrDefault("uses", operation.Location));
        }

        foreach (var input in operation.Inputs.Where(input => !knownTypes.Contains(input.Type.Name)))
        {
            _context.Warning(DiagnosticCodes.UnknownType, $"Unknown type '{input.Type.Name}' on input '{input.Name}' of operation '{operation.Name}'.", input.Type.Location);
        }
    }

    void ValidateProductions(SliceSyntax slice, DeclarationScope scope)
    {
        foreach (var command in slice.Commands)
        {
            ValidateCommandProductions(command, slice, scope);
        }

        ValidateReactionProductions(slice);
    }

    void ValidateCommandProductions(CommandSyntax command, SliceSyntax slice, DeclarationScope scope)
    {
        foreach (var production in command.Produces)
        {
            ValidateCommandProduction(production, command, slice, scope);
        }
    }

    void ValidateReactionProductions(SliceSyntax slice)
    {
        foreach (var production in slice.Reactions.SelectMany(reaction => reaction.Triggers).SelectMany(ReactionProductions.In))
        {
            ValidateProductionReference(production, slice);
            if (_declarations.Productions.IsOperation(production, slice))
            {
                _context.Error(DiagnosticCodes.OperationOutsideCommand, "Operations can only be produced by commands.", production.Location);
            }
        }
    }

    void ValidateCommandProduction(ProducesSyntax production, CommandSyntax command, SliceSyntax slice, DeclarationScope scope)
    {
        var resolution = ValidateProductionReference(production, slice);
        if (resolution.Declaration?.Node is not OperationSyntax operation)
        {
            return;
        }

        if (production.For is not null || (production.Tags ?? []).Any())
        {
            _context.Error(DiagnosticCodes.InvalidOperationDeclaration, "Operation productions cannot declare event destinations or tags.", production.Location);
        }

        ValidateMappings(production.Mappings, new(operation, scope, command));
    }

    AuthoringProductionResolution ValidateProductionReference(ProducesSyntax production, SliceSyntax slice)
    {
        var resolution = _declarations.Productions.Resolve(production.Event, slice);
        if (resolution.Kind == AuthoringProductionKind.Ambiguous && resolution.Candidates.Any(node => node.Kind == AuthoringProductionKind.Operation))
        {
            _context.Error(DiagnosticCodes.InvalidProductionReference, $"Production '{production.Event}' is ambiguous.", production.Location);
        }

        if (production.Event.Contains('.', StringComparison.Ordinal) && resolution.Kind != AuthoringProductionKind.Operation)
        {
            _context.Error(DiagnosticCodes.InvalidProductionReference, "Qualified productions are supported only for explicitly declared operations.", production.Location);
        }

        return resolution;
    }
}
