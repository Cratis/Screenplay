// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class SpecificationResponseValidator
{
    [GeneratedRegex(@"^[A-Za-z_]\w*$", RegexOptions.NonBacktracking)]
    private static partial Regex BareNameRegex();

    sealed class InputWalker(CommandIndex index, ParserContext context) : ScreenplaySyntaxWalker
    {
        readonly List<CommandSyntax> _success = [];
        readonly List<CommandSyntax> _failure = [];
        DeclarationScope _scope = new([]);
        HashSet<string> _parameters = [];
        HashSet<string> _fields = [];
        CommandSyntax? _formCommand;

        public override void VisitModule(ModuleSyntax syntax)
        {
            var previous = _scope;
            _scope = new([syntax.Name]);
            base.VisitModule(syntax);
            _scope = previous;
        }

        public override void VisitFeature(FeatureSyntax syntax)
        {
            var previous = _scope;
            _scope = new([.. previous.Segments, syntax.Name]);
            base.VisitFeature(syntax);
            _scope = previous;
        }

        public override void VisitSlice(SliceSyntax syntax)
        {
            var previous = _scope;
            _scope = new([.. previous.Segments, syntax.Name]);
            base.VisitSlice(syntax);
            _scope = previous;
        }

        public override void VisitBehavior(BehaviorSyntax syntax)
        {
            var previous = _parameters;
            _parameters = syntax.Parameters.Select(parameter => parameter.Name).ToHashSet(StringComparer.Ordinal);
            base.VisitBehavior(syntax);
            _parameters = previous;
        }

        public override void VisitForm(FormSyntax syntax)
        {
            var previousCommand = _formCommand;
            var previousFields = _fields;
            _formCommand = index.Resolve(syntax.For, _scope);
            _fields = syntax.Fields.Select(field => field.Property).ToHashSet(StringComparer.Ordinal);
            if (_formCommand is { } command)
            {
                RejectInputs(syntax.Fields.Select(field => (field.Property, field.Location)), index.Generated(command), context);
                if (syntax.OnSubmit?.By is { } by) InContinuation(command, true, () => ValidateValue(by, syntax.OnSubmit.Location));
            }

            base.VisitForm(syntax);
            _formCommand = previousCommand;
            _fields = previousFields;
        }

        public override void VisitInteractionBinding(InteractionBindingSyntax syntax)
        {
            if (_formCommand is { } command && syntax.Trigger is BuiltInInteractionTriggerSyntax { Kind: InteractionTriggerKind.Submit })
            {
                InContinuation(command, true, () => base.VisitInteractionBinding(syntax));
            }
            else
            {
                base.VisitInteractionBinding(syntax);
            }
        }

        public override void VisitInteractionAction(InteractionActionSyntax syntax)
        {
            // Target validation is independent of where an argument's value resolves.
            if (syntax is ExecuteCommandActionSyntax execute) VisitExecuteCommandAction(execute);
            foreach (var argument in syntax.Arguments) ValidateValue(argument.Binding, argument.Location);
            if (ActionValue(syntax) is { } value) ValidateValue(value, syntax.Location);

            var command = syntax is ExecuteCommandActionSyntax executed ? ResolveActionCommand(executed) : null;
            InContinuation(command, true, () => VisitActions(syntax.OnSuccess));
            InContinuation(command, false, () => VisitActions(syntax.OnFailure));
            VisitActions(syntax.OnResult);
        }

        public override void VisitInvokes(InvokesSyntax syntax)
        {
            if (index.Resolve(syntax.Command, _scope) is { } command) RejectInputs(syntax.Mappings.Select(mapping => (mapping.Property, mapping.Location)), index.Generated(command), context);
            base.VisitInvokes(syntax);
        }

        public override void VisitExecuteCommandAction(ExecuteCommandActionSyntax syntax)
        {
            if (ResolveActionCommand(syntax) is { } command) RejectInputs(syntax.Arguments.Select(argument => (argument.Name, argument.Location)), index.Generated(command), context);
            base.VisitExecuteCommandAction(syntax);
        }

        static string? ActionValue(InteractionActionSyntax syntax) => syntax switch
        {
            SetStateActionSyntax set => set.Value,
            NotifyActionSyntax { MessageIsLiteral: false } notify => notify.Message,
            ConfirmActionSyntax { MessageIsLiteral: false } confirm => confirm.Message,
            _ => null
        };

        CommandSyntax? ResolveActionCommand(ExecuteCommandActionSyntax syntax) =>
            _parameters.Contains(syntax.Command) ? null : index.Resolve(syntax.Command, _scope);

        void VisitActions(IEnumerable<InteractionActionSyntax> actions)
        {
            foreach (var action in actions) VisitInteractionAction(action);
        }

        void InContinuation(CommandSyntax? command, bool success, Action visit)
        {
            var scopes = success ? _success : _failure;
            if (command is not null) scopes.Add(command);
            visit();
            if (command is not null) scopes.RemoveAt(scopes.Count - 1);
        }

        void ValidateValue(string value, SourceLocation location)
        {
            // Opaque paths, expressions, literals and existing local bindings keep their meaning.
            if (!BareNameRegex().IsMatch(value) || IsInScope(value)) return;
            if (_failure.LastOrDefault(command => Returns(command, value)) is { } failed)
            {
                context.Error(DiagnosticCodes.ResponseNameUsedOnFailure, $"'{value}' is returned by '{failed.Name}' only on success", location);
            }
        }

        bool IsInScope(string value) =>
            _parameters.Contains(value) || _fields.Contains(value) || _success.Exists(command => Returns(command, value));

        bool Returns(CommandSyntax command, string name) => command.Response is ScalarCommandResponseSyntax scalar ? scalar.Source.Property == name : index.ResponseFields(command).ContainsKey(name);
    }
}
