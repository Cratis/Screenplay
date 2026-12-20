// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { InteractionActionSyntax, InteractionAlternativeSyntax, InteractionBindingSyntax, InteractionOtherwiseSyntax, InteractionTriggerSyntax } from '../Syntax/Interactions';
import { dotNetWhitespace, nativePattern } from '../Text/patterns';
import { parseCondition } from './ConditionParser';
import { GuardedInteractionAlternative } from './GuardedInteractionAlternative';
import { validateCondition } from './GuardedActionParser';
import { parseInteractionAction, parseInteractionActionList } from './InteractionActions';
import { inlineInteractionAlternative, reportLegacyGuard } from './InteractionAlternatives';
import { InteractionExecution } from './InteractionExecution';
import { firstWord } from './LineText';
import { ParserContext } from './ParserContext';
import { SourceLine, locationOf } from './SourceLine';

const where = nativePattern(`^where${dotNetWhitespace}+([^\\n]+)$`);
const guardedTriggers = new Set(['Click', 'DoubleClick', 'Select']);

export function parseInteractionBinding(context: ParserContext, header: SourceLine, trigger: InteractionTriggerSyntax): InteractionBindingSyntax {
    return new BindingBody(context, header, trigger).parse();
}

class BindingBody {
    private readonly actions: InteractionActionSyntax[] = [];
    private readonly alternatives: InteractionAlternativeSyntax[] = [];
    private guard: { condition: string; line: SourceLine } | null = null;
    private otherwise: InteractionOtherwiseSyntax | null = null;
    private sawAlternative = false;

    constructor(private readonly context: ParserContext, private readonly header: SourceLine, private readonly trigger: InteractionTriggerSyntax) {}

    parse(): InteractionBindingSyntax {
        const { context, header, trigger } = this;
        for (let child = context.peekChild(header.indent); child !== undefined; child = context.peekChild(header.indent)) {
            context.reader.takeSignificant();
            this.parseDirective(child);
        }
        this.validateActions();
        if (this.guard !== null && usesLegacyGuard(trigger)) {
            reportLegacyGuard(context, this.guard.line, this.guard.condition);
        }
        this.recordGuardedInteraction();
        return { kind: 'InteractionBindingSyntax', trigger, condition: this.guard?.condition ?? null, actions: this.actions,
            alternatives: this.alternatives, otherwise: this.otherwise, location: locationOf(header) };
    }

    private parseDirective(line: SourceLine): void {
        const { context } = this;
        switch (firstWord(line.content)) {
            case 'when': this.parseWhen(line); return;
            case 'otherwise': this.parseOtherwise(line); return;
        }
        const guard = where.exec(line.content);
        if (guard !== null) {
            this.parseGuard(line, guard[1].trim());
            return;
        }
        const action = parseInteractionAction(context, line);
        if (action !== null) this.actions.push(action);
    }

    private parseGuard(line: SourceLine, condition: string): void {
        if (this.guard !== null) {
            this.context.error(DiagnosticCodes.RepeatedInteractionCondition, "The binding already declares a 'where' guard - a binding has at most one", locationOf(line));
        } else this.guard = { line, condition };
    }

    private parseOtherwise(line: SourceLine): void {
        if (this.otherwise !== null || line.content !== 'otherwise') {
            this.context.error(DiagnosticCodes.MisplacedActionOtherwise, "An interaction permits one final block-form 'otherwise'", locationOf(line));
        }
        this.otherwise = { kind: 'InteractionOtherwiseSyntax', actions: this.readAlternativeActions(line), location: locationOf(line) };
    }

    private parseWhen(line: SourceLine): void {
        const { context } = this;
        this.sawAlternative = true;
        if (this.otherwise !== null) context.error(DiagnosticCodes.MisplacedActionOtherwise, "A 'when' alternative must precede 'otherwise'", locationOf(line));
        const inline = inlineInteractionAlternative.exec(line.content);
        const condition = parseCondition(context, inline?.[1] ?? line.content.slice('when'.length).trim(), locationOf(line), true);
        if (condition !== null) validateCondition(context, condition);
        const actions = inline === null ? this.readAlternativeActions(line) : this.readInlineAction(line, inline[2]);
        if (condition !== null) this.alternatives.push({ kind: 'InteractionAlternativeSyntax', condition, actions, location: locationOf(line) });
    }

    private readInlineAction(line: SourceLine, command: string): InteractionActionSyntax[] {
        this.context.error(DiagnosticCodes.InlineInteractionAlternative, "Interaction alternatives require an indented action list, not 'when <condition> execute <Command>'", locationOf(line));
        const action = parseInteractionAction(this.context, { ...line, content: `execute ${command}` });
        return action === null ? [] : [action];
    }

    private readAlternativeActions(line: SourceLine): InteractionActionSyntax[] {
        const actions = parseInteractionActionList(this.context, line);
        if (actions.length === 0) this.context.error(DiagnosticCodes.InteractionAlternativeWithoutActions, 'An interaction alternative requires a non-empty action list', locationOf(line));
        return actions;
    }

    private validateActions(): void {
        const { context, header, trigger } = this;
        if (!this.sawAlternative && this.otherwise === null) {
            if (this.actions.length === 0) context.error(DiagnosticCodes.InteractionBindingWithoutActions,
                `'${header.content}' declares no actions - a trigger with nothing to do is never what was meant`, locationOf(header));
            return;
        }
        if (!supportsAlternatives(trigger)) {
            context.error(DiagnosticCodes.UnsupportedInteractionAlternatives, 'Interaction alternatives are only supported on click, double click, select and change', locationOf(header));
        }
        if (this.actions.length > 0 || this.guard !== null) {
            context.error(DiagnosticCodes.MixedInteractionAlternatives, "Interaction alternatives cannot mix with plain actions or 'where'", locationOf(header));
        }
        if (!this.sawAlternative) {
            context.error(DiagnosticCodes.GuardedActionWithoutAlternatives, "A guarded interaction requires at least one 'when' alternative", locationOf(header));
        }
    }

    private recordGuardedInteraction(): void {
        if (this.alternatives.length === 0) return;
        const alternatives: GuardedInteractionAlternative[] = this.alternatives.map(({ condition, actions, location }) => ({ condition, executions: executions(actions), location,
            message: "This 'when' alternative is shadowed by earlier alternatives in this interaction" }));
        this.context.guardedInteractions.push({ location: locationOf(this.header), ancestors: this.context.interactionAncestors.get(this.header.number) ?? [],
            alternatives, otherwise: executions(this.otherwise?.actions ?? []) });
    }
}

function usesLegacyGuard(trigger: InteractionTriggerSyntax): boolean {
    return trigger.kind === 'BuiltInInteractionTriggerSyntax' && guardedTriggers.has(trigger.syntaxKind);
}

function supportsAlternatives(trigger: InteractionTriggerSyntax): boolean {
    return usesLegacyGuard(trigger) || (trigger.kind === 'BuiltInInteractionTriggerSyntax' && trigger.syntaxKind === 'Change');
}

function executions(actions: readonly InteractionActionSyntax[]): InteractionExecution[] {
    return actions.flatMap(action => [
        ...(action.kind === 'ExecuteCommandActionSyntax' ? [{ command: action.command, arguments: action.arguments }] : []),
        ...executions(action.onSuccess), ...executions(action.onFailure), ...executions(action.onResult),
    ]);
}
