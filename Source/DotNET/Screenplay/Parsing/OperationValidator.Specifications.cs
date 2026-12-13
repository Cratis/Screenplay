// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Parsing;

internal sealed partial class OperationValidator
{
    static bool HasOnlyCommandAction(SpecificationSyntax specification) => specification is
    {
        WhenAppended: null,
        WhenQuery: null,
        WhenTrigger: null,
        WhenClock: null,
        WhenCapture: null
    };

    static bool Concrete(ExpressionSyntax expression) => expression switch
    {
        LiteralExpressionSyntax { Value: double number } => double.IsFinite(number),
        LiteralExpressionSyntax => true,
        ObjectExpressionSyntax obj => obj.Members.All(member => Concrete(member.Value)),
        ListExpressionSyntax list => list.Items.All(Concrete),
        _ => false
    };

    void ValidateSpecifications(SliceSyntax slice, DeclarationScope scope)
    {
        foreach (var specification in slice.Specifications)
        {
            ValidateSpecification(specification, slice, scope);
        }
    }

    void ValidateSpecification(SpecificationSyntax specification, SliceSyntax slice, DeclarationScope scope)
    {
        var steps = specification.GivenOperationFailures.Select(node => (node.Operation, Node: (SyntaxNode)node))
            .Concat(specification.ThenOperations.Select(node => (node.Operation, Node: (SyntaxNode)node)))
            .Concat(specification.ThenCompensated.Select(node => (node.Operation, Node: (SyntaxNode)node))).ToArray();
        if (steps.Length == 0)
        {
            return;
        }

        var action = new SpecificationAction(scope, ResolveSpecificationCommand(specification, scope));
        var duplicates = new HashSet<(Type Kind, SyntaxNode Operation)>();
        foreach (var (name, node) in steps)
        {
            ValidateConcreteAssertion(node);
            var resolution = _declarations.Productions.Resolve(name, slice);
            if (resolution.Declaration?.Node is not OperationSyntax operation)
            {
                _context.Error(DiagnosticCodes.InvalidOperationSpecification, $"'{name}' does not resolve uniquely to a declared operation.", node.Location);
                continue;
            }

            if (!duplicates.Add((node.GetType(), operation)))
            {
                _context.Error(DiagnosticCodes.InvalidOperationSpecification, $"Duplicate operation step '{name}'.", node.Location);
            }

            ValidateResolvedStep(name, node, operation, action);
        }
    }

    CommandSyntax? ResolveSpecificationCommand(SpecificationSyntax specification, DeclarationScope scope)
    {
        var command = specification.When is { } when ? _declarations.Resolve(when.CommandType, scope, node => node.Commands, node => node.Name)?.Node : null;
        if (command is null || !HasOnlyCommandAction(specification))
        {
            _context.Error(DiagnosticCodes.InvalidOperationSpecification, "Operation fixtures and assertions require a declared command action.", specification.Location);
        }

        return command;
    }

    void ValidateConcreteAssertion(SyntaxNode node)
    {
        if (node is not SpecificationOperationSyntax assertion)
        {
            return;
        }

        foreach (var mapping in assertion.Values.Where(mapping => !Concrete(mapping.Source)))
        {
            _context.Error(DiagnosticCodes.InvalidOperationSpecification, "Operation assertions require concrete input values.", mapping.Source.Location);
        }
    }

    void ValidateResolvedStep(string name, SyntaxNode node, OperationSyntax operation, SpecificationAction action)
    {
        if (node is SpecificationCompensatedSyntax && operation.Compensate is null)
        {
            _context.Error(DiagnosticCodes.InvalidOperationSpecification, $"Operation '{name}' declares no compensation.", node.Location);
        }

        if (action.Command is { Handler: null } command && OmitsOperation(command, operation))
        {
            _context.Error(DiagnosticCodes.InvalidOperationSpecification, $"Command '{command.Name}' does not produce operation '{name}'.", node.Location);
        }

        if (node is SpecificationOperationSyntax assertion)
        {
            ValidateMappings(assertion.Values, new(operation, action.Scope, null));
        }
    }

    bool OmitsOperation(CommandSyntax command, OperationSyntax operation)
    {
        var commandSlice = _declarations.Slices.First(entry => entry.Slice.Commands.Any(node => ReferenceEquals(node, command))).Slice;
        var produced = command.Produces.Select(production => _declarations.Productions.Resolve(production.Event, commandSlice)).ToArray();
        return produced.All(result => result.Kind is AuthoringProductionKind.Operation or AuthoringProductionKind.Event) &&
            !produced.Any(result => ReferenceEquals(result.Declaration?.Node, operation));
    }

    sealed record SpecificationAction(DeclarationScope Scope, CommandSyntax? Command);
}
