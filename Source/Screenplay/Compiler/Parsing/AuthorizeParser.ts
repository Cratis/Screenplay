// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { AuthorizeSyntax, LogicalOperator, PolicyInputMappingSyntax, PolicyRequirementSyntax } from '../Syntax/Authorization';
import { FileImportSyntax } from '../Syntax/Structure';
import { pattern } from '../Text/patterns';
import { ParserContext } from './ParserContext';
import { ConditionDepthBudget } from './ConditionDepthBudget';
import { locationOf, SourceLine } from './SourceLine';

const continuationPattern = pattern('^(?:(?:or|and)\\s+)?[A-Za-z_(][\\w\\s()]*$');
const tokenPattern = new RegExp(pattern('\\(|\\)|[A-Za-z_]\\w*').source, 'gu');
const namePattern = pattern('^[A-Z]\\w*$');

// Each owner's import list retains its identity through syntax copies without adding public metadata.
const refusedOwners = new WeakSet<readonly FileImportSyntax[]>();

export function recordAuthorizationRefusal(imports: readonly FileImportSyntax[]): void { refusedOwners.add(imports); }

export function authorizationWasRefused(imports: readonly FileImportSyntax[]): boolean { return refusedOwners.has(imports); }

// The port of the C# AuthorizeParser: the requirement may continue on the lines below the 'authorize', and
// two operands written side by side are joined by an implicit 'and'.
const mappingPattern = /^([a-z]\w*)\s*=\s*([a-z]\w*)$/u;

export function parseAuthorize(context: ParserContext, line: SourceLine): AuthorizeSyntax | null {
    let text = line.content.substring('authorize'.length);
    for (let child = context.peekChild(line.indent); child !== undefined && continuationPattern.test(child.content); child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        text += ` ${child.content}`;
    }
    const tokens = tokenize(text);
    const location = locationOf(line);
    if (tokens.length === 0) {
        context.error(DiagnosticCodes.AuthorizeWithoutPolicy, 'Expected at least one policy after \'authorize\'', location);
        return null;
    }
    if (hasImplicitConjunction(text)) context.information(DiagnosticCodes.ImplicitAuthorizationConjunction, 'Write \'and\' between adjacent policies in \'authorize\'.', location);
    const parser = new RequirementParser(context, tokens, location);
    const requirement = parser.parse();
    if (requirement === null) return null;
    const mappings: PolicyInputMappingSyntax[] = [];
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        const mapping = mappingPattern.exec(child.content);
        if (mapping === null) break;
        context.reader.takeSignificant();
        mappings.push({ kind: 'PolicyInputMappingSyntax', input: mapping[1], property: mapping[2], location: locationOf(child) });
    }
    if (mappings.length > 0 && requirement.kind !== 'PolicyReferenceSyntax') {
        context.error(DiagnosticCodes.InvalidPolicyReference, 'An input mapping block belongs to a single policy; write one \'authorize\' line per policy to map its inputs.', mappings[0].location);
    }
    return { kind: 'AuthorizeSyntax', requirement, ...(mappings.length === 0 ? {} : { mappings }), location };
}

// Several 'authorize' lines on one construct all have to hold, so they combine with 'and'.
export function combineAuthorize(first: AuthorizeSyntax | null, next: AuthorizeSyntax | null, context: ParserContext): AuthorizeSyntax | null {
    if (first === null) return next;
    if (next === null) return first;
    const depth = 1 + Math.max(requirementDepth(first.requirement), requirementDepth(next.requirement));
    if (!new ConditionDepthBudget(context, next.location).allowsDepth(depth)) return null;
    const combined = [...first.mappings ?? [], ...next.mappings ?? []];
    return {
        kind: 'AuthorizeSyntax',
        ...(combined.length === 0 ? {} : { mappings: combined }),
        requirement: { kind: 'LogicalPolicyRequirementSyntax', left: ownMappings(first), operator: 'And', right: ownMappings(next), location: first.location },
        location: first.location,
    };
}

function ownMappings(gate: AuthorizeSyntax): PolicyRequirementSyntax {
    const { requirement, mappings } = gate;
    return requirement.kind === 'PolicyReferenceSyntax' && requirement.mappings == null && mappings !== undefined && mappings.length > 0
        ? { ...requirement, mappings }
        : requirement;
}

function requirementDepth(requirement: PolicyRequirementSyntax): number {
    const pending = [{ requirement, depth: 1 }];
    let maximum = 1;
    while (pending.length > 0) {
        const current = pending.pop()!;
        maximum = Math.max(maximum, current.depth);
        if (current.requirement.kind === 'LogicalPolicyRequirementSyntax') {
            pending.push({ requirement: current.requirement.left, depth: current.depth + 1 }, { requirement: current.requirement.right, depth: current.depth + 1 });
        }
    }
    return maximum;
}

function tokenize(text: string): string[] {
    const tokens: string[] = [];
    for (const token of text.match(tokenPattern) ?? []) {
        if (tokens.length > 0 && isOperandEnd(tokens[tokens.length - 1]) && isOperandStart(token)) {
            tokens.push('and');
        }
        tokens.push(token);
    }
    return tokens;
}

export function isAuthorizeContinuation(content: string): boolean {
    return continuationPattern.test(content);
}

/** Finds each operand of one authorize line that sits directly after another operand, so an 'and' belongs before it. */
export function implicitConjunctionTokens(text: string, previous: string | undefined): { readonly tokens: readonly { readonly index: number; readonly length: number }[]; readonly previous: string | undefined } {
    const tokens: { index: number; length: number }[] = [];
    for (const match of text.matchAll(tokenPattern)) {
        if (previous !== undefined && isOperandEnd(previous) && isOperandStart(match[0])) tokens.push({ index: match.index, length: match[0].length });
        previous = match[0];
    }
    return { tokens, previous };
}

function hasImplicitConjunction(text: string): boolean {
    return implicitConjunctionTokens(text, undefined).tokens.length > 0;
}

const isName = (token: string): boolean => token !== '(' && token !== ')' && token !== 'and' && token !== 'or';
const isOperandEnd = (token: string): boolean => token === ')' || isName(token);
const isOperandStart = (token: string): boolean => token === '(' || isName(token);

// The port of the C# LogicalConditionParser: 'or' over 'and' over a group or a policy name.
class RequirementParser {
    #position = 0;
    readonly #budget: ConditionDepthBudget;

    constructor(private readonly context: ParserContext, private readonly tokens: readonly string[], private readonly location: SourceLocation) {
        this.#budget = new ConditionDepthBudget(context, location);
    }

    parse(): PolicyRequirementSyntax | null {
        const requirement = this.#or();
        if (requirement !== null && this.#position < this.tokens.length) {
            this.context.error(DiagnosticCodes.UnexpectedTokenInAuthorize, `Unexpected '${this.tokens[this.#position]}' in authorize`, this.location);
        }
        return requirement;
    }

    #or(): PolicyRequirementSyntax | null {
        return this.#chain('or', 'Or', () => this.#and());
    }

    #and(): PolicyRequirementSyntax | null {
        return this.#chain('and', 'And', () => this.#groupOrReference());
    }

    #chain(token: string, operator: LogicalOperator, operand: () => PolicyRequirementSyntax | null): PolicyRequirementSyntax | null {
        let left = operand();
        while (left !== null && this.tokens[this.#position] === token) {
            this.#position++;
            const right = operand();
            if (right === null) {
                return null;
            }
            const previous: PolicyRequirementSyntax = left;
            left = this.#budget.build<PolicyRequirementSyntax>([previous, right], () => ({ kind: 'LogicalPolicyRequirementSyntax', left: previous, operator, right, location: this.location }));
        }
        return left;
    }

    #groupOrReference(): PolicyRequirementSyntax | null {
        if (this.tokens[this.#position] !== '(') {
            return this.#reference();
        }
        if (!this.#budget.enter()) return null;
        this.#position++;
        try {
            const requirement = this.#or();
            if (this.#budget.exceeded) return null;
            if (this.tokens[this.#position] === ')') {
                this.#position++;
            } else {
                this.context.error(DiagnosticCodes.UnclosedAuthorizeGroup, 'Expected \')\' in authorize', this.location);
            }
            return requirement;
        } finally { this.#budget.leave(); }
    }

    #reference(): PolicyRequirementSyntax | null {
        if (this.#position >= this.tokens.length) {
            this.context.error(DiagnosticCodes.AuthorizeWithoutPolicy, 'Expected a policy name', this.location);
            return null;
        }
        const token = this.tokens[this.#position++];
        if (!namePattern.test(token)) {
            this.context.error(DiagnosticCodes.InvalidPolicyReference, `Invalid policy reference '${token}' - policy names are PascalCase identifiers`, this.location);
            return null;
        }
        return { kind: 'PolicyReferenceSyntax', name: token, location: this.location };
    }
}
