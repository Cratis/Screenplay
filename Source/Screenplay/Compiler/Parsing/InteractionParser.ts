// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { BehaviorParameterSyntax, BehaviorSyntax, InteractionBindingSyntax, InteractionTriggerKind, InteractionTriggerSyntax, UsesBehaviorSyntax } from '../Syntax/Interactions';
import { dotNetWhitespace, nativePattern, pattern } from '../Text/patterns';
import { parseDescription } from './DescriptionParser';
import { isFile, parseFile } from './ImplementationParser';
import { collectInputUseFacts } from './InputUses';
import { usesBehaviorHeader } from './InteractionAlternatives';
import { parseInteractionBinding } from './InteractionBindingParser';
import { firstWord } from './LineText';
import { ParserContext } from './ParserContext';
import { parseTypeRef } from './PropertyLineParser';
import { SourceLine, locationOf } from './SourceLine';

const builtIns: Readonly<Record<string, InteractionTriggerKind>> = { click: 'Click', 'double click': 'DoubleClick', select: 'Select', submit: 'Submit', change: 'Change', load: 'Load', unload: 'Unload', enter: 'Enter', leave: 'Leave' };

export const isBuiltInInteractionTriggerName = (name: string): boolean => Object.hasOwn(builtIns, name);
const units = { second: 'Seconds', seconds: 'Seconds', minute: 'Minutes', minutes: 'Minutes', hour: 'Hours', hours: 'Hours', day: 'Days', days: 'Days' } as const;
const onHeader = pattern(`^on${dotNetWhitespace}+([^\\n]+)$`);
const eventTrigger = pattern(`^event${dotNetWhitespace}+([A-Za-z_]\\w*(?:\\.\\w+)*)$`);
const intervalTrigger = pattern(`^interval${dotNetWhitespace}+(\\d+)${dotNetWhitespace}+(seconds?|minutes?|hours?|days?)$`);
const applicationTrigger = pattern('^[A-Z]\\w*(?:\\.[A-Z]\\w*)?$');
const signalTrigger = pattern('^[a-z]\\w*$');
const behaviorHeader = nativePattern(`^behavior${dotNetWhitespace}+([A-Za-z_]\\w*)$`);
const parameterHeader = nativePattern(`^parameter${dotNetWhitespace}+([A-Za-z_]\\w*)(?:${dotNetWhitespace}+([\\w.]+(?:\\[\\])?))?$`);
const orderHeader = nativePattern(`^order${dotNetWhitespace}+(-?[0-9]+)$`);
const behaviorArgument = nativePattern(`^([A-Za-z_]\\w*)${dotNetWhitespace}+([^\\n]+)$`);
const minimumIntervalSeconds = 5;
const secondsPerUnit = { Seconds: 1, Minutes: 60, Hours: 3600, Days: 86400 } as const;
const maximumIntervalAmount = 2_147_483_647;

// Lookahead collects authoring facts without consuming the committed reader.
function collectInteractionFacts(context: ParserContext, header: SourceLine): readonly SourceLine[] {
    const probe = new ParserContext(context.reader.fork(), context.path, context.languages);
    probe.sourceOptions = context.sourceOptions;
    probe.scope = context.scope;
    const lines = collectInputUseFacts(probe, header);
    context.inputUses.push(...probe.inputUses);
    context.continuationValues.push(...probe.continuationValues);
    return lines;
}

// Metadata and conditions keep their established diagnostic ownership when materializing the tree.
function syntaxContext(context: ParserContext): ParserContext {
    const syntax = new ParserContext(context.reader, context.path, context.languages);
    syntax.sourceOptions = context.sourceOptions;
    return syntax;
}

export function interactionAttachments(behaviors: readonly BehaviorSyntax[], usedBehaviors: readonly UsesBehaviorSyntax[]): { behaviors?: readonly BehaviorSyntax[]; usedBehaviors?: readonly UsesBehaviorSyntax[] } {
    return { ...(behaviors.length > 0 ? { behaviors } : {}), ...(usedBehaviors.length > 0 ? { usedBehaviors } : {}) };
}

export function parseBehavior(context: ParserContext, header: SourceLine): BehaviorSyntax {
    const match = behaviorHeader.exec(header.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidBehaviorDeclaration, `Invalid behavior declaration '${header.content}' - expected 'behavior <Name>'`, locationOf(header));
    }
    collectInteractionFacts(context, header);
    return parseBehaviorBody(context, header, match?.[1] ?? '');
}

function anonymousBehavior(header: SourceLine, bindings: readonly InteractionBindingSyntax[]): BehaviorSyntax {
    return { kind: 'BehaviorSyntax', name: null, parameters: [], bindings, description: null, order: null, file: null, location: locationOf(header) };
}

export function parseInlineBehavior(context: ParserContext, header: SourceLine, acceptsSignals = false): { behavior: BehaviorSyntax; lines: readonly SourceLine[] } | null {
    const trigger = readInteractionTrigger(context, header, acceptsSignals);
    if (trigger === null) return null;
    const lines = collectInteractionFacts(context, header);
    return { behavior: anonymousBehavior(header, [parseInteractionBinding(context, header, trigger)]), lines };
}

export function parseUsesBehavior(context: ParserContext, header: SourceLine): UsesBehaviorSyntax | null {
    const match = usesBehaviorHeader.exec(header.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidUsesDeclaration, `Invalid behavior attachment '${header.content}' - expected 'uses <Behavior>'`, locationOf(header));
        context.skipBlock(header.indent);
        return null;
    }
    collectInteractionFacts(context, header);
    const arguments_: UsesBehaviorSyntax['arguments'][number][] = [];
    for (let child = context.peekChild(header.indent); child !== undefined; child = context.peekChild(header.indent)) {
        context.reader.takeSignificant();
        const argument = behaviorArgument.exec(child.content);
        if (argument === null) {
            context.error(DiagnosticCodes.InvalidBehaviorArgument,
                `Invalid argument '${child.content}' for behavior '${match[1]}' - expected '<parameter> <value>'`, locationOf(child));
        } else arguments_.push({ kind: 'BehaviorArgumentSyntax', name: argument[1], value: argument[2].trim(), location: locationOf(child) });
    }
    context.interactionUses.push({ behavior: match[1], location: locationOf(header), ancestors: context.interactionAncestors.get(header.number) ?? [], arguments: arguments_.map(({ name, value }) => ({ name, value })) });
    return { kind: 'UsesBehaviorSyntax', behavior: match[1], arguments: arguments_, location: locationOf(header) };
}

function parseBehaviorBody(context: ParserContext, header: SourceLine, name: string): BehaviorSyntax {
    const parameters: BehaviorParameterSyntax[] = [];
    const bindings: InteractionBindingSyntax[] = [];
    const metadata: { description: string | null; order: number | null; file: BehaviorSyntax['file'] } = { description: null, order: null, file: null };
    const syntax = syntaxContext(context);
    for (let child = context.peekChild(header.indent); child !== undefined; child = context.peekChild(header.indent)) {
        context.reader.takeSignificant();
        if (isFile(child)) {
            metadata.file = parseFile(syntax, child);
            continue;
        }
        switch (firstWord(child.content)) {
            case 'parameter': readParameter(context, child, parameters); break;
            case 'description': metadata.description = parseDescription(syntax, child, metadata.description, `behavior '${name}'`); break;
            case 'order': metadata.order = readOrder(context, child) ?? metadata.order; break;
            case 'on': {
                const trigger = readInteractionTrigger(context, child, false);
                if (trigger !== null) bindings.push(parseInteractionBinding(context, child, trigger));
                break;
            }
            default:
                context.error(DiagnosticCodes.UnknownBehaviorDirective,
                    `Unexpected '${child.content}' in behavior body - expected description, parameter, order or 'on <trigger>'`, locationOf(child));
                context.skipBlock(child.indent);
                break;
        }
    }
    if (bindings.length === 0) {
        context.warning(DiagnosticCodes.BehaviorWithoutBindings,
            `Behavior '${name}' declares no bindings - nothing it is attached to will ever run anything`, locationOf(header));
    }
    return { ...anonymousBehavior(header, bindings), ...metadata, name, parameters };
}

function readParameter(context: ParserContext, line: SourceLine, parameters: BehaviorParameterSyntax[]): void {
    const match = parameterHeader.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidBehaviorParameter, `Invalid parameter declaration '${line.content}' - expected 'parameter <name> [<Type>]'`, locationOf(line));
    } else if (parameters.some(parameter => parameter.name === match[1])) {
        context.error(DiagnosticCodes.DuplicateBehaviorParameter, `A parameter named '${match[1]}' is already declared - parameter names must be unique within a behavior`, locationOf(line));
    } else {
        parameters.push({ kind: 'BehaviorParameterSyntax', name: match[1], type: match[2] === undefined ? null : parseTypeRef(match[2], locationOf(line)), location: locationOf(line) });
    }
}

function readOrder(context: ParserContext, line: SourceLine): number | null {
    const match = orderHeader.exec(line.content);
    const value = match === null ? NaN : Number(match[1]);
    if (value >= -2147483648 && value <= 2147483647) return value || 0;
    context.error(DiagnosticCodes.InvalidBehaviorOrder, `Invalid order '${line.content}' - expected 'order <number>'`, locationOf(line));
    return null;
}

function readInteractionTrigger(context: ParserContext, line: SourceLine, acceptsSignals: boolean): InteractionTriggerSyntax | null {
    const trigger = parseInteractionTrigger(line, acceptsSignals);
    if (trigger !== null && trigger !== 'InvalidInterval') {
        if (trigger.kind === 'IntervalInteractionTriggerSyntax') warnBelowIntervalFloor(context, line, trigger);
        return trigger;
    }
    const text = onHeader.exec(line.content)?.[1].trim();
    const names = Object.keys(builtIns);
    const message = trigger === 'InvalidInterval'
        ? `Invalid interaction trigger '${line.content}' - interval amount must be between 0 and ${maximumIntervalAmount}`
        : text === undefined
            ? `Invalid interaction trigger '${line.content}' - expected 'on <${names.join('|')}|event <Event>|interval <n> <unit>|<ApplicationTrigger>>'`
            : `Invalid interaction trigger 'on ${text}' - expected one of ${names.join(', ')}, 'event <Event>', 'interval <n> <unit>', or a declared application trigger name`;
    context.error(DiagnosticCodes.InvalidInteractionTrigger, message, locationOf(line));
    context.skipBlock(line.indent);
    return null;
}

function warnBelowIntervalFloor(context: ParserContext, line: SourceLine, trigger: Extract<InteractionTriggerSyntax, { kind: 'IntervalInteractionTriggerSyntax' }>): void {
    // C# converts to seconds with Int32 multiplication before comparing with the floor.
    if (Math.imul(trigger.amount, secondsPerUnit[trigger.unit]) >= minimumIntervalSeconds) return;
    const unit = intervalTrigger.exec(onHeader.exec(line.content)![1].trim())![2];
    context.warning(DiagnosticCodes.IntervalBelowFloor,
        `An interval of ${trigger.amount} ${unit} is below the ${minimumIntervalSeconds} second floor - a client cannot usefully honour it`, locationOf(line));
}

function parseInteractionTrigger(line: SourceLine, acceptsSignals: boolean): InteractionTriggerSyntax | 'InvalidInterval' | null {
    const text = onHeader.exec(line.content)?.[1].trim();
    const location = locationOf(line);
    if (text === undefined) return null;
    if (isBuiltInInteractionTriggerName(text)) return { kind: 'BuiltInInteractionTriggerSyntax', syntaxKind: builtIns[text], location };
    const event = eventTrigger.exec(text);
    if (event !== null) return { kind: 'EventInteractionTriggerSyntax', eventName: event[1], location };
    const interval = intervalTrigger.exec(text);
    if (interval !== null) {
        const amount = Number(interval[1]);
        return Number.isInteger(amount) && amount <= maximumIntervalAmount ? { kind: 'IntervalInteractionTriggerSyntax', amount, unit: units[interval[2] as keyof typeof units], location } : 'InvalidInterval';
    }
    return applicationTrigger.test(text) || (acceptsSignals && signalTrigger.test(text)) ? { kind: 'ApplicationTriggerInteractionTriggerSyntax', triggerName: text, location } : null;
}
