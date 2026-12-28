// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class GuardedActionValidator
{
    static ActionSubjectData[] TableSubjects(ScreenTableSyntax table, IReadOnlyList<ActionSubjectData> subjects, DeclarationScope scope, ConsistencyDeclarations declarations)
    {
        var direct = subjects.Where(subject => subject.Name == table.Target).ToArray();
        if (direct.Length > 0 || subjects.Count != 1) return direct;
        var source = subjects[0];

        // A need's shape does not prove that a nested collection is absent, so the need itself stays the subject.
        if (source.QueryData is not { } query) return [source];
        var fields = declarations.ViewProperties(source.Type.Name, scope)?.Where(property => property.Name == table.Target && property.Type.IsCollection).ToArray();
        return fields is { Length: 1 } ? [new(fields[0].Type, fields[0].Type.Name, new(fields[0].Type, query.Query, null, table.Location))] : [];
    }

    static void ValidateInteractionUse(
        UsesBehaviorSyntax uses,
        IReadOnlyList<ActionSubjectData> subjects,
        DeclarationScope scope,
        ConsistencyDeclarations declarations,
        ParserContext context,
        ILookup<string, BehaviorSyntax> behaviors)
    {
        var matches = behaviors[uses.Behavior].ToArray();
        if (matches.Length != 1) return;

        // Shapes and command resolution vary by attachment scope, so every uses site must be checked.
        // Identical findings at the shared declaration need only be reported once.
        var siteContext = ParserContext.ForDiagnostics();
        ValidateInteraction(matches[0], subjects, scope, declarations, siteContext, uses.Location);
        foreach (var diagnostic in siteContext.Diagnostics.Where(diagnostic => !context.Diagnostics.Contains(diagnostic)))
        {
            context.Add(diagnostic);
        }
    }

    static void ValidateInteraction(
        BehaviorSyntax behavior,
        IReadOnlyList<ActionSubjectData> subjects,
        DeclarationScope scope,
        ConsistencyDeclarations declarations,
        ParserContext context,
        SourceLocation? attachment = null)
    {
        foreach (var binding in behavior.Bindings.Where(binding => binding.Alternatives.Any()))
        {
            var properties = subjects is [{ QueryData: not null } subject] ? declarations.ViewProperties(subject.Type.Name, scope) ?? declarations.TypeProperties(subject.Type.Name) : null;
            if (subjects.Count != 1)
            {
                context.Warning(DiagnosticCodes.UnresolvedActionSubject, "A guarded interaction requires exactly one nearest 'data' subject; component context and selection do not supply 'item'", attachment ?? binding.Location);
            }

            foreach (var alternative in binding.Alternatives)
            {
                foreach (var comparison in Comparisons(alternative.Condition))
                {
                    ValidateItemPath(comparison.Left, comparison.Location, properties, scope, declarations, context);
                }

                ValidateInteractionArguments(alternative.Actions, properties, scope, declarations, context);
            }

            if (binding.Otherwise is not null) ValidateInteractionArguments(binding.Otherwise.Actions, properties, scope, declarations, context);
            if (behavior.Name is null) GuardedActionShadowing.Validate(binding, context);
        }
    }

    static void ValidateInteractionArguments(
        IEnumerable<InteractionActionSyntax> actions,
        IEnumerable<PropertySyntax>? properties,
        DeclarationScope scope,
        ConsistencyDeclarations declarations,
        ParserContext context)
    {
        foreach (var action in actions)
        {
            if (action is ExecuteCommandActionSyntax execute) ValidateArguments(execute.Command, execute.Arguments, properties, scope, declarations, context);
            ValidateInteractionArguments(action.OnSuccess, properties, scope, declarations, context);
            ValidateInteractionArguments(action.OnFailure, properties, scope, declarations, context);
            ValidateInteractionArguments(action.OnResult, properties, scope, declarations, context);
        }
    }

    sealed class StructuralAttachments(ILookup<string, BehaviorSyntax> behaviors, ConsistencyDeclarations declarations, ParserContext context) : ScreenplaySyntaxWalker
    {
        public override void VisitScreen(ScreenSyntax syntax)
        {
            // Screen attachments are checked with their enclosing data subject by ValidateContainer.
        }

        public override void VisitBehavior(BehaviorSyntax syntax)
        {
            if (syntax.Name is null)
            {
                ValidateInteraction(syntax, [], new([]), declarations, context);
            }
            else
            {
                foreach (var binding in syntax.Bindings) GuardedActionShadowing.Validate(binding, context);
            }
        }

        public override void VisitUsesBehavior(UsesBehaviorSyntax syntax) =>
            ValidateInteractionUse(syntax, [], new([]), declarations, context, behaviors);
    }
}
