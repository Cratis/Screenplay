// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Checks the <c>statemachine</c> and <c>workflow</c> declarations: their structure, their graph and every name they reference.
/// </summary>
internal sealed partial class LifecycleValidator
{
    readonly ApplicationSyntax _application;
    readonly DocumentNames _names;
    readonly ParserContext _context;
    readonly Dictionary<string, ReadModelSyntax> _readModels;

    LifecycleValidator(ApplicationSyntax application, IReadOnlyList<SliceSyntax> slices, DocumentNames names, ParserContext context)
    {
        _application = application;
        _names = names;
        _context = context;
        _readModels = slices.SelectMany(slice => slice.ReadModels ?? []).GroupBy(model => model.Name, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
    }

    internal static void Validate(ApplicationSyntax application, IReadOnlyList<SliceSyntax> slices, DocumentNames names, ParserContext context)
    {
        if (!application.StateMachines.Any() && !application.Workflows.Any()) return;
        var validator = new LifecycleValidator(application, slices, names, context);
        foreach (var duplicate in application.StateMachines.GroupBy(machine => machine.Name, StringComparer.Ordinal).SelectMany(group => group.Skip(1)))
        {
            context.Error(DiagnosticCodes.InvalidStateMachineDeclaration, $"State machine '{duplicate.Name}' is declared more than once.", duplicate.Location);
        }

        foreach (var duplicate in application.Workflows.GroupBy(workflow => workflow.Name, StringComparer.Ordinal).SelectMany(group => group.Skip(1)))
        {
            context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Workflow '{duplicate.Name}' is declared more than once.", duplicate.Location);
        }

        foreach (var machine in application.StateMachines) validator.ValidateStateMachine(machine);
        foreach (var workflow in application.Workflows) validator.ValidateWorkflow(workflow);
    }

    static string Short(string name) => name[(name.LastIndexOf('.') + 1)..];

    static IEnumerable<string> PropertiesOf(ConditionSyntax condition) => condition switch
    {
        LogicalConditionSyntax logical => PropertiesOf(logical.Left).Concat(PropertiesOf(logical.Right)),
        ComparisonConditionSyntax comparison => PropertyOf(comparison.Left).Concat(comparison.Right is PathExpressionSyntax path ? PropertyOf(path.Path) : []),
        _ => []
    };

    static IEnumerable<string> PropertyOf(string text) =>
        text.Length > 0 && (char.IsLetter(text[0]) || text[0] == '_') && text.All(character => char.IsLetterOrDigit(character) || character is '_' or '.') ? [text.Split('.')[0]] : [];

    static HashSet<string> ReachableFrom(IEnumerable<string> starts, Func<string, IEnumerable<string>> successors)
    {
        var reached = new HashSet<string>(starts, StringComparer.Ordinal);
        var queue = new Queue<string>(reached);
        while (queue.TryDequeue(out var current))
        {
            foreach (var target in successors(current))
            {
                if (reached.Add(target))
                {
                    queue.Enqueue(target);
                }
            }
        }

        return reached;
    }

    bool KnownEvent(string name) => _names.Events.Contains(name) || _names.Events.Contains(Short(name));

    void CheckCondition(ConditionSyntax condition, string readModel, SourceLocation location, HashSet<string>? resultNodes = null)
    {
        if (!_readModels.TryGetValue(readModel, out var model)) return;
        var known = model.Properties.Select(property => property.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var property in PropertiesOf(condition).Where(property => !known.Contains(property) && !(resultNodes?.Contains(property.Split('.')[0]) ?? false)).Distinct())
        {
            _context.Error(DiagnosticCodes.UnknownConditionProperty, $"Condition reads '{property}', which read model '{readModel}' does not have.", location);
        }
    }
}
