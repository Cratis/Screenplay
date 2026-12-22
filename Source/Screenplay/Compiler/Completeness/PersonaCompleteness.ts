// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Diagnostic } from '../Diagnostics/Diagnostic';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { SliceReferenceCollector } from '../Dependencies/SliceReferences';
import { RefusalDeclarations } from '../Parsing/RefusalDeclarations';
import { AuthorizeSyntax, PolicyRequirementSyntax } from '../Syntax/Authorization';
import { ClockOffsetExpressionSyntax, ExpressionSyntax, LiteralExpressionSyntax, TemplateInterpolationSyntax, TemplateTextSyntax } from '../Syntax/Expressions';
import { synthesizePersonaCaller } from '../Syntax/PersonaCallers';
import { AnonymousConditionSyntax, AuthenticatedConditionSyntax, ClaimConditionSyntax, GroupConditionSyntax, PolicyConditionSyntax, RoleConditionSyntax, StateConditionSyntax } from '../Syntax/Policies';
import { SpecificationCallerSyntax } from '../Syntax/Specifications';
import { ScreenSyntax } from '../Syntax/Screens';
import { ApplicationSyntax, FeatureSyntax, SliceSyntax } from '../Syntax/Structure';
import { SyntaxNode } from '../Syntax/SyntaxNode';
import { combine, conditionTruth, requirementTruth, Truth } from './AuthorizationFacts';
import { ordinalClaimKey, personaAmbiguities } from './PersonaWitness';

interface Gate {
    readonly kind: string;
    readonly name: string;
    readonly location: SourceLocation;
    readonly gates: readonly AuthorizeSyntax[];
    readonly node: SyntaxNode;
}

function gatesIn(features: readonly FeatureSyntax[], inherited: readonly AuthorizeSyntax[]): readonly Gate[] {
    return features.flatMap(feature => {
        const gates = feature.authorize === null ? inherited : [...inherited, feature.authorize];
        return [...gatesIn(feature.features, gates), ...feature.slices.flatMap(slice => [
            ...slice.commands.map(command => ({ kind: 'Command', name: command.name, node: command, location: command.location, gates: command.authorize === null ? gates : [...gates, command.authorize] })),
            ...slice.queries.map(query => ({ kind: 'Query', name: query.name, node: query, location: query.location, gates: query.authorize === null ? gates : [...gates, query.authorize] })),
            ...slice.screens.map(screen => ({ kind: 'Screen', name: screen.name, node: screen, location: screen.location, gates })),
        ])];
    });
}

type BindingGates = readonly AuthorizeSyntax[] | null;

function bindingGates(screen: ScreenSyntax, slice: SliceSyntax, declarations: RefusalDeclarations, gates: ReadonlyMap<SyntaxNode, readonly AuthorizeSyntax[]>): readonly BindingGates[] {
    const collector = new SliceReferenceCollector();
    collector.visitScreen(screen);
    return collector.references.filter(reference => reference.targetKind === 'Command' || reference.targetKind === 'Query').map(reference => {
        const target = reference.targetKind === 'Command'
            ? declarations.resolve(reference.name, slice, candidate => candidate.commands)
            : declarations.resolve(reference.name, slice, candidate => candidate.queries);
        return target === null ? null : gates.get(target.node)!;
    });
}

function screenDenied(bindings: readonly BindingGates[], inherited: readonly AuthorizeSyntax[], caller: SpecificationCallerSyntax, application: ApplicationSyntax): boolean {
    return evaluate(inherited, caller, application) === false
        || bindings.every(binding => binding !== null && evaluate([...inherited, ...binding], caller, application) === false);
}

function screenDiagnostics(application: ApplicationSyntax, gates: readonly Gate[], callers: readonly (SpecificationCallerSyntax | null)[]): readonly Diagnostic[] {
    const byNode = new Map(gates.map(gate => [gate.node, gate.gates] as const));
    const declarations = new RefusalDeclarations(application);
    const diagnostics: Diagnostic[] = [];
    for (const { slice } of declarations.slices) {
        for (const screen of slice.screens) {
            const bindings = bindingGates(screen, slice, declarations, byNode);
            if (bindings.length > 0 && callers.every(caller => caller !== null && screenDenied(bindings, byNode.get(screen)!, caller, application))) {
                diagnostics.push({ severity: 'warning', code: DiagnosticCodes.ScreenWithoutPersona,
                    message: `Screen '${screen.name}' offers nothing to any declared persona: every command and query it binds is definitely denied to every synthesized caller.`, location: screen.location });
            }
        }
    }
    return diagnostics;
}

function references(requirement: PolicyRequirementSyntax): readonly string[] {
    return requirement.kind === 'PolicyReferenceSyntax' ? [requirement.name] : [...references(requirement.left), ...references(requirement.right)];
}

function evaluate(gates: readonly AuthorizeSyntax[], caller: SpecificationCallerSyntax, application: ApplicationSyntax): Truth {
    return gates.reduce<Truth>((truth, gate) => combine(truth, 'And', requirementTruth(gate.requirement, application.policies ?? [], condition => conditionTruth(condition, atom => atomTruth(atom, caller)))), true);
}

function atomTruth(atom: PolicyConditionSyntax, caller: SpecificationCallerSyntax): Truth {
    if (atom.kind === 'AuthenticatedConditionSyntax') return caller.authenticated;
    if (atom.kind === 'AnonymousConditionSyntax') return true;
    if (atom.kind === 'RoleConditionSyntax') return caller.roles.includes(atom.role);
    if (atom.kind === 'GroupConditionSyntax') return caller.claims.some(claim => ordinalClaimKey(claim.type) === 'GROUPS' && claim.value === atom.group);
    if (atom.kind === 'ClaimConditionSyntax') return claimTruth(atom, caller);
    return null;
}

function claimTruth(atom: ClaimConditionSyntax, caller: SpecificationCallerSyntax): Truth {
    if (atom.matchesSubject || atom.matches?.kind !== 'LiteralExpressionSyntax') return null;
    if (typeof atom.matches.value !== 'string') return null;
    const value = atom.matches.value;
    return caller.claims.some(claim => ordinalClaimKey(claim.type) === ordinalClaimKey(atom.claim) && claim.value === value);
}

const quote = (value: string) => '"' + value.replace(/[\\"\n\r\t]/g, character => ({ '\\': '\\\\', '"': '\\"', '\n': '\\n', '\r': '\\r', '\t': '\\t' })[character]!) + '"';

function expressionText(expression: ExpressionSyntax): string {
    switch (expression.kind) {
        case 'LiteralExpressionSyntax': return literalText(expression);
        case 'PathExpressionSyntax': return expression.path;
        case 'ContextExpressionSyntax': return `$context.${expression.path}`;
        case 'IdentityExpressionSyntax': return `$identity.${expression.path}`;
        case 'EnvironmentExpressionSyntax': return `$env.${expression.name}`;
        case 'StringsExpressionSyntax': return `$strings.${expression.key}`;
        case 'SourceItemExpressionSyntax': return `$.${expression.path}`;
        case 'EventSourceIdExpressionSyntax': return '$eventSourceId';
        case 'EventContextExpressionSyntax': return `$eventContext.${expression.path}`;
        case 'CausedByExpressionSyntax': return expression.property === null ? '$causedBy' : `$causedBy.${expression.property}`;
        case 'RefusalExpressionSyntax': return `$refusal.${expression.member}`;
        case 'InvocationValueExpressionSyntax': return expression.member.length === 0 ? `$${expression.source}` : `$${expression.source}.${expression.member}`;
        case 'CaseValueExpressionSyntax': return `case.${expression.parameter}`;
        case 'RawExpressionSyntax': return expression.text;
        case 'ArithmeticExpressionSyntax': return `${expressionText(expression.left)} ${expression.operator} ${expressionText(expression.right)}`;
        case 'ClockOffsetExpressionSyntax': return clockOffsetText(expression);
        case 'DateOfExpressionSyntax': return `date of ${expressionText(expression.operand)}`;
        case 'TemplateExpressionSyntax': return '`' + expression.parts.map(templatePartText).join('') + '`';
        case 'ListExpressionSyntax': return `[${expression.items.map(structuredText).join(',')}]`;
        case 'ObjectExpressionSyntax': return `{${expression.members.map(member => `${JSON.stringify(member.name)}:${structuredText(member.value)}`).join(',')}}`;
    }
}

function literalText(expression: LiteralExpressionSyntax): string {
    const value = expression.value;
    if (typeof value === 'string') return quote(value);
    if (value !== null && typeof value === 'object') return value.value;
    return typeof value === 'number' ? numberText(value) : String(value);
}

function clockOffsetText(expression: ClockOffsetExpressionSyntax): string {
    const sign = expression.amount < 0 ? '-' : '+';
    return `${expression.clock} ${sign} ${expression.amountPath ?? Math.abs(expression.amount)} ${expression.unit}`;
}

function templatePartText(part: TemplateTextSyntax | TemplateInterpolationSyntax): string {
    return part.kind === 'TemplateTextSyntax' ? part.text : '${' + expressionText(part.expression) + '}';
}

function structuredText(expression: ExpressionSyntax): string {
    return expression.kind === 'LiteralExpressionSyntax' && typeof expression.value === 'string' ? JSON.stringify(expression.value) : expressionText(expression);
}

function numberText(value: number): string {
    if (Number.isInteger(value) && value >= -9223372036854775808 && value < 9223372036854775808) return BigInt(value).toString();
    const text = String(value);
    if (!text.includes('e')) return text;
    return expandExponent(text);
}

function expandExponent(text: string): string {
    const [mantissa, exponent] = text.split('e');
    const negative = mantissa.startsWith('-');
    const unsigned = negative ? mantissa.slice(1) : mantissa;
    const digits = unsigned.replace('.', '');
    const decimalAt = (unsigned.includes('.') ? unsigned.indexOf('.') : unsigned.length) + Number(exponent);
    const expanded = decimalAt <= 0 ? '0.' + '0'.repeat(-decimalAt) + digits
        : decimalAt >= digits.length ? digits + '0'.repeat(decimalAt - digits.length) : digits.slice(0, decimalAt) + '.' + digits.slice(decimalAt);
    return (negative ? '-' : '') + expanded;
}

// A buildable alternative can contain non-buildable claim branches inside a nested or.
// Negations are refused before any alternative is chosen, so the not form is kept only for completeness.
function conditionText(condition: PolicyConditionSyntax): string {
    if (condition.kind === 'NotPolicyConditionSyntax') {
        const operand = conditionText(condition.operand);
        return condition.operand.kind === 'LogicalPolicyConditionSyntax' ? `not (${operand})` : `not ${operand}`;
    }
    if (condition.kind !== 'LogicalPolicyConditionSyntax') return atomText(condition);
    const left = conditionText(condition.left);
    const right = conditionText(condition.right);
    const parenthesizeLeft = condition.left.kind === 'LogicalPolicyConditionSyntax' && condition.left.operator !== condition.operator;
    const parenthesizeRight = condition.right.kind === 'LogicalPolicyConditionSyntax';
    const leftText = parenthesizeLeft ? `(${left})` : left;
    const rightText = parenthesizeRight ? `(${right})` : right;
    return `${leftText} ${condition.operator.toLowerCase()} ${rightText}`;
}

function atomText(condition: AnonymousConditionSyntax | AuthenticatedConditionSyntax | RoleConditionSyntax | GroupConditionSyntax | ClaimConditionSyntax | StateConditionSyntax): string {
    if (condition.kind === 'AuthenticatedConditionSyntax') return 'authenticated';
    if (condition.kind === 'StateConditionSyntax') return `state ${condition.comparison.left} ${condition.comparison.operator}`;
    if (condition.kind === 'AnonymousConditionSyntax') return 'anonymous';
    if (condition.kind === 'RoleConditionSyntax') return `role ${quote(condition.role)}`;
    if (condition.kind === 'GroupConditionSyntax') return `group ${quote(condition.group)}`;
    return `claim ${quote(condition.claim)} matches ${condition.matchesSubject ? 'subject' : condition.matches === null ? quote('') : expressionText(condition.matches)}`;
}

export function personaDiagnostics(application: ApplicationSyntax): readonly Diagnostic[] {
    const personas = application.personas.map(persona => ({ persona, result: synthesizePersonaCaller(persona, application) }));
    if (personas.length === 0) return [];
    const gates = application.modules.flatMap(module => gatesIn(module.features, module.authorize === null ? [] : [module.authorize]));
    const used = new Set(gates.flatMap(gate => gate.gates.flatMap(authorize => references(authorize.requirement))));
    const diagnostics = personaWarnings(application, used);
    for (const gate of gates.filter(gate => gate.kind !== 'Screen' && gate.gates.length > 0 && personas.every(({ result }) => result.caller !== null && evaluate(gate.gates, result.caller, application) === false))) {
        diagnostics.push({ severity: 'warning', code: DiagnosticCodes.GateWithoutPersona,
            message: `${gate.kind} '${gate.name}' is definitely denied to every declared persona's synthesized caller.`, location: gate.location });
    }
    return [...diagnostics, ...screenDiagnostics(application, gates, personas.map(({ result }) => result.caller))];
}

function personaWarnings(application: ApplicationSyntax, used: ReadonlySet<string>): Diagnostic[] {
    const diagnostics: Diagnostic[] = [];
    for (const persona of application.personas) {
        if (!persona.policies.some(policy => used.has(policy))) diagnostics.push({ severity: 'warning', code: DiagnosticCodes.PersonaWithoutGate,
            message: `Persona '${persona.name}' has no policy used by a command, query, or inherited screen gate.`, location: persona.location });
        for (const ambiguity of personaAmbiguities(persona, application)) diagnostics.push({ severity: 'information', code: DiagnosticCodes.AmbiguousPersonaCaller,
            message: `Persona '${persona.name}' policy '${ambiguity.policy}' has an unchosen buildable alternative '${conditionText(ambiguity.alternative)}'; add a policy that pins it.`, location: ambiguity.location });
    }
    return diagnostics;
}
