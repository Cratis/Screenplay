// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { InteractionActionSyntax, InteractionArgumentSyntax } from '../Syntax/Interactions';
import { dotNetWhitespace, nativePattern } from '../Text/patterns';
import { stringBodyPattern, unescapeString } from '../Text/StringLiteral';
import { firstWord } from './LineText';
import { ParserContext } from './ParserContext';
import { SourceLine, locationOf } from './SourceLine';

interface ActionBody {
    readonly arguments: InteractionArgumentSyntax[];
    readonly onSuccess: InteractionActionSyntax[];
    readonly onFailure: InteractionActionSyntax[];
    readonly onResult: InteractionActionSyntax[];
}

type ActionHead =
    | { kind: 'ExecuteCommandActionSyntax'; command: string }
    | { kind: 'NavigateActionSyntax'; screen: string }
    | { kind: 'NavigateBackActionSyntax' }
    | { kind: 'OpenDialogActionSyntax'; dialogTemplate: string }
    | { kind: 'OpenScreenDialogActionSyntax'; screen: string }
    | { kind: 'CloseDialogActionSyntax' }
    | { kind: 'RefreshQueryActionSyntax'; query: string }
    | { kind: 'SetStateActionSyntax'; target: string; value: string }
    | { kind: 'NotifyActionSyntax'; level: 'Info' | 'Warning' | 'Error'; message: string; messageIsLiteral: boolean }
    | { kind: 'ConfirmActionSyntax'; message: string; messageIsLiteral: boolean }
    | { kind: 'RaiseTriggerActionSyntax'; trigger: string };

const argumentHeader = nativePattern(`^with${dotNetWhitespace}+([A-Za-z_]\\w*)${dotNetWhitespace}+from${dotNetWhitespace}+([^\\n]+)$`);
const continuationHeader = nativePattern(`^on${dotNetWhitespace}+(success|failure|result)$`);
const navigateBack = nativePattern(`^navigate${dotNetWhitespace}+back$`);
const closeDialog = nativePattern(`^close${dotNetWhitespace}+dialog$`);
const setState = nativePattern(`^set${dotNetWhitespace}+([\\w.]+)${dotNetWhitespace}+to${dotNetWhitespace}+([^\\n]+)$`);
const target = '([A-Za-z_]\\w*(?:\\.\\w+)*)';
const openScreenDialog = nativePattern(`^open${dotNetWhitespace}+dialog${dotNetWhitespace}+screen${dotNetWhitespace}+${target}$`);
const notification = nativePattern(`^notify${dotNetWhitespace}+(info|warning|error)${dotNetWhitespace}+(?:"(${stringBodyPattern})"|(\\$strings\\.\\w+(?:\\.\\w+)*)|([A-Za-z_][\\w.]*))$`);
const confirmation = nativePattern(`^confirm${dotNetWhitespace}+(?:"(${stringBodyPattern})"|(\\$strings\\.\\w+(?:\\.\\w+)*)|([A-Za-z_][\\w.]*))$`);
const levels = { info: 'Info', warning: 'Warning', error: 'Error' } as const;
const continuationMembers = { success: 'onSuccess', failure: 'onFailure', result: 'onResult' } as const;
interface TargetAction { readonly pattern: RegExp; readonly build: (value: string) => ActionHead }
const targetedActions: Readonly<Record<string, TargetAction>> = {
    execute: { pattern: nativePattern(`^execute${dotNetWhitespace}+${target}$`), build: command => ({ kind: 'ExecuteCommandActionSyntax', command }) },
    navigate: { pattern: nativePattern(`^navigate${dotNetWhitespace}+to${dotNetWhitespace}+${target}$`), build: screen => ({ kind: 'NavigateActionSyntax', screen }) },
    open: { pattern: nativePattern(`^open${dotNetWhitespace}+dialog${dotNetWhitespace}+${target}$`), build: dialogTemplate => ({ kind: 'OpenDialogActionSyntax', dialogTemplate }) },
    refresh: { pattern: nativePattern(`^refresh${dotNetWhitespace}+${target}$`), build: query => ({ kind: 'RefreshQueryActionSyntax', query }) },
    raise: { pattern: nativePattern(`^raise${dotNetWhitespace}+${target}$`), build: trigger => ({ kind: 'RaiseTriggerActionSyntax', trigger }) },
};

const maximumActionDepth = 16;

function validateActionDepth(context: ParserContext, line: SourceLine, depth: number): boolean {
    if (depth <= maximumActionDepth) return true;
    context.error(DiagnosticCodes.InteractionNestingTooDeep, `Interaction nesting is deeper than ${maximumActionDepth} levels at '${line.content}' - extract the inner actions into a named behavior`, locationOf(line));
    return false;
}

/** The same action grammar serves inline bindings, alternatives and all three continuations. */
export function parseInteractionAction(context: ParserContext, line: SourceLine, depth = 1): InteractionActionSyntax | null {
    if (!validateActionDepth(context, line, depth)) {
        context.skipBlock(line.indent);
        return null;
    }
    const keyword = firstWord(line.content);
    const head = actionHead(keyword, line.content);
    if (head === null) {
        reportInvalidAction(context, line, keyword);
        context.skipBlock(line.indent);
        return null;
    }
    return { ...head, ...parseActionBody(context, line, head, depth), location: locationOf(line) };
}

export function parseInteractionActionList(context: ParserContext, header: SourceLine, depth = 1): InteractionActionSyntax[] {
    const actions: InteractionActionSyntax[] = [];
    for (let child = context.peekChild(header.indent); child !== undefined; child = context.peekChild(header.indent)) {
        context.reader.takeSignificant();
        const action = parseInteractionAction(context, child, depth);
        if (action !== null) actions.push(action);
    }
    return actions;
}

function parseActionBody(context: ParserContext, header: SourceLine, head: ActionHead, depth: number): ActionBody {
    const body: ActionBody = { arguments: [], onSuccess: [], onFailure: [], onResult: [] };
    for (let child = context.peekChild(header.indent); child !== undefined; child = context.peekChild(header.indent)) {
        context.reader.takeSignificant();
        const argument = argumentHeader.exec(child.content);
        if (argument !== null) {
            body.arguments.push({ kind: 'InteractionArgumentSyntax', name: argument[1], binding: argument[2].trim(), location: locationOf(child) });
            continue;
        }
        if (firstWord(child.content) === 'with') {
            context.error(DiagnosticCodes.InvalidInteractionArgument, `Invalid argument '${child.content}' - expected 'with <name> from <binding>'`, locationOf(child));
            continue;
        }
        const continuation = continuationHeader.exec(child.content);
        if (continuation === null) {
            context.error(DiagnosticCodes.UnknownInteractionAction,
                `Unexpected '${child.content}' in '${header.content}' - expected 'with <name> from <binding>', 'on success', 'on failure' or 'on result'`, locationOf(child));
            context.skipBlock(child.indent);
        } else if (acceptsContinuation(head.kind, continuation[1])) {
            const member = continuationMembers[continuation[1] as keyof typeof continuationMembers];
            body[member].push(...parseInteractionActionList(context, child, depth + 1));
        } else {
            refuseContinuation(context, child, head, continuation[1]);
            context.skipBlock(child.indent);
        }
    }
    return body;
}

function refuseContinuation(context: ParserContext, line: SourceLine, head: ActionHead, keyword: string): void {
    const action = actionText(head);
    if (keyword !== 'result') {
        context.error(DiagnosticCodes.ContinuationOnNonFailableAction, `'on ${keyword}' is not valid on ${action} - it has no outcome to branch on, so the continuation could never run`, locationOf(line));
    } else if (head.kind === 'OpenScreenDialogActionSyntax') {
        context.error(DiagnosticCodes.DialogScreenReturnsPayload, `'on result' is not valid on ${action} - a screen opened as a dialog returns nothing`, locationOf(line));
    } else {
        context.error(DiagnosticCodes.ResultContinuationOnNonDialogAction, `'on result' is only valid on 'open dialog' - ${action} produces no result`, locationOf(line));
    }
}

function actionText(head: ActionHead): string {
    if ('command' in head) return `'execute ${head.command}'`;
    if ('query' in head) return `'refresh ${head.query}'`;
    if ('trigger' in head) return `'raise ${head.trigger}'`;
    if ('target' in head) return `'set ${head.target}'`;
    if ('dialogTemplate' in head) return `'open dialog ${head.dialogTemplate}'`;
    if ('screen' in head) return `'${screenActionVerbs[head.kind]} ${head.screen}'`;
    return bareActionText[head.kind];
}

const screenActionVerbs = { NavigateActionSyntax: 'navigate to', OpenScreenDialogActionSyntax: 'open dialog screen' } as const;
const bareActionText = { NavigateBackActionSyntax: "'navigate back'", CloseDialogActionSyntax: "'close dialog'",
    NotifyActionSyntax: "'notify'", ConfirmActionSyntax: "'confirm'" } as const;

function acceptsContinuation(kind: ActionHead['kind'], continuation: string): boolean {
    if (continuation === 'result') return kind === 'OpenDialogActionSyntax';
    return ['ExecuteCommandActionSyntax', 'RefreshQueryActionSyntax', 'ConfirmActionSyntax', 'OpenDialogActionSyntax', 'RaiseTriggerActionSyntax'].includes(kind);
}

function actionHead(keyword: string, text: string): ActionHead | null {
    if (keyword === 'navigate' && navigateBack.test(text)) return { kind: 'NavigateBackActionSyntax' };
    if (keyword === 'close' && closeDialog.test(text)) return { kind: 'CloseDialogActionSyntax' };
    if (keyword === 'open') {
        const dialog = openScreenDialog.exec(text);
        if (dialog !== null) return { kind: 'OpenScreenDialogActionSyntax', screen: dialog[1] };
    }
    if (Object.hasOwn(targetedActions, keyword)) return targeted(text, targetedActions[keyword]);
    switch (keyword) {
        case 'set': return stateAction(text);
        case 'notify': return notifyAction(text);
        case 'confirm': return confirmAction(text);
        default: return null;
    }
}

function targeted(text: string, action: TargetAction): ActionHead | null {
    const match = action.pattern.exec(text);
    return match === null ? null : action.build(match[1]);
}

function stateAction(text: string): ActionHead | null {
    const match = setState.exec(text);
    return match === null ? null : { kind: 'SetStateActionSyntax', target: match[1], value: match[2].trim() };
}

function notifyAction(text: string): ActionHead | null {
    const match = notification.exec(text);
    return match === null ? null : { kind: 'NotifyActionSyntax', level: levels[match[1] as keyof typeof levels], message: message(match, 2), messageIsLiteral: match[2] !== undefined };
}

function confirmAction(text: string): ActionHead | null {
    const match = confirmation.exec(text);
    return match === null ? null : { kind: 'ConfirmActionSyntax', message: message(match, 1), messageIsLiteral: match[1] !== undefined };
}

function message(match: RegExpExecArray, literal: number): string {
    return match[literal] === undefined ? match[literal + 1] ?? match[literal + 2] : unescapeString(match[literal]);
}

const actionErrors: Readonly<Record<string, readonly [code: string, name: string, expected: string]>> = {
    execute: [DiagnosticCodes.InvalidExecuteAction, 'execute', "'execute <Command>'"],
    navigate: [DiagnosticCodes.InvalidNavigateAction, 'navigate', "'navigate to <Screen>' or 'navigate back'"],
    open: [DiagnosticCodes.InvalidOpenDialogAction, 'open dialog', "'open dialog <DialogTemplate>' or 'open dialog screen <Screen>'"],
    close: [DiagnosticCodes.InvalidOpenDialogAction, 'close', "'close dialog'"],
    refresh: [DiagnosticCodes.InvalidRefreshAction, 'refresh', "'refresh <Query>'"],
    set: [DiagnosticCodes.InvalidSetAction, 'set', "'set <target> to <value>'"],
    notify: [DiagnosticCodes.InvalidNotifyAction, 'notify', `'notify <info|warning|error> "<text>"'`],
    confirm: [DiagnosticCodes.InvalidConfirmAction, 'confirm', `'confirm "<text>"'`],
    raise: [DiagnosticCodes.InvalidRaiseAction, 'raise', "'raise <ApplicationTrigger>'"],
};

function reportInvalidAction(context: ParserContext, line: SourceLine, keyword: string): void {
    if (Object.hasOwn(actionErrors, keyword)) {
        const [code, name, expected] = actionErrors[keyword];
        context.error(code, `Invalid ${name} action '${line.content}' - expected ${expected}`, locationOf(line));
        return;
    }
    context.error(DiagnosticCodes.UnknownInteractionAction,
        `Unexpected '${line.content}' where an action was expected - expected execute, navigate, open dialog, close dialog, refresh, set, notify, confirm or raise`, locationOf(line));
}
