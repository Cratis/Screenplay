// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { PersonaSyntax } from './Authorization';
import { ApplicationSyntax } from './Structure';
import { PolicyConditionSyntax, PolicySyntax } from './Policies';
import { PersonaCallerContribution } from './PersonaCallerContribution';
import { PersonaCallerRefusal } from './PersonaCallerRefusal';
import { PersonaCallerResult } from './PersonaCallerResult';
import { SpecificationCallerClaimSyntax } from './Specifications';

const roleClaimType = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';
const ordinal = (left: string, right: string): number => left < right ? -1 : left > right ? 1 : 0;
// Ordinal casing never expands a character (for example sharp s into SS).
const claimTypeKey = (type: string): string => Array.from(type, character => {
    const upper = character.toUpperCase();
    return upper.length === character.length && character !== '\u0131' && character !== '\u017f' ? upper : character;
}).join('');

export function synthesizePersonaCaller(persona: PersonaSyntax, application: ApplicationSyntax): PersonaCallerResult {
    const contributions: PersonaCallerContribution[] = [];
    const policies: PolicySyntax[] = [];
    const refused = (refusal: PersonaCallerRefusal): PersonaCallerResult => ({ caller: null, contributions, refusal });
    if (persona.policies.length === 0) return refused({ policy: null, reason: 'noPolicies', location: persona.location });
    const readsState = personaReadsState(persona, application);
    for (const name of persona.policies) {
        const policy = (application.policies ?? []).find(policy => policy.name === name);
        if (!policy) return refused({ policy: name, reason: 'unresolvedPolicy', location: persona.location });
        if (policy.condition === null || policy.code !== null || policy.file !== null) return refused({ policy: name, reason: 'opaqueImplementation', location: policy.location });
        const not = unsupportedNegation(policy.condition, readsState);
        if (not) return refused({ policy: name, reason: 'negation', location: not.location });
        policies.push(policy);
    }
    for (const policy of policies) {
        const refusal = required(policy.condition!, policy.name, contributions);
        if (refusal) return refused(refusal);
    }
    for (const policy of policies) {
        const refusal = complete(policy.condition!, policy.name, contributions);
        if (refusal) return refused(refusal);
    }
    // Every contribution is known now, so a role one policy requires and another excludes is caught whichever is declared first.
    for (const policy of policies) {
        const condition = policy.condition!;
        if (!holds(condition, contributions)) return refused({ policy: policy.name, reason: 'negation', location: (violatedNegation(condition, contributions) ?? condition).location });
    }
    const roles = [...new Set(contributions.filter(atom => atom.kind === 'role').map(atom => atom.value))].sort(ordinal);
    const claims: SpecificationCallerClaimSyntax[] = [];
    for (const atom of contributions.filter(atom => atom.kind === 'claim')) {
        if (!claims.some(claim => claimTypeKey(claim.type) === claimTypeKey(atom.type!) && claim.value === atom.value)) {
            claims.push({ kind: 'SpecificationCallerClaimSyntax', type: atom.type!, value: atom.value, location: atom.location });
        }
    }
    claims.sort((left, right) => ordinal(claimTypeKey(left.type), claimTypeKey(right.type)) || ordinal(left.value, right.value));
    return { caller: { kind: 'SpecificationCallerSyntax', authenticated: true, roles, claims, location: persona.location }, contributions, refusal: null };
}

/**
 * Whether any policy of a persona reads state. Such a policy can need a caller identifier, which a synthesized caller does not
 * have. One caller serves every policy of the persona, so a state read in one policy rules out `not` in all of them.
 */
export function personaReadsState(persona: PersonaSyntax, application: ApplicationSyntax): boolean {
    return persona.policies.some(name => {
        const condition = application.policies?.find(policy => policy.name === name)?.condition;
        return condition ? conditionReadsState(condition) : false;
    });
}

/** Finds a `not` persona synthesis refuses: over anything but roles, or in a persona that reads state. */
export function unsupportedNegation(condition: PolicyConditionSyntax, readsState: boolean): PolicyConditionSyntax | null {
    if (condition.kind === 'NotPolicyConditionSyntax') return !readsState && onlyRoles(condition.operand) ? null : condition;
    return condition.kind === 'LogicalPolicyConditionSyntax' ? unsupportedNegation(condition.left, readsState) ?? unsupportedNegation(condition.right, readsState) : null;
}

function conditionReadsState(condition: PolicyConditionSyntax): boolean {
    switch (condition.kind) {
        case 'StateConditionSyntax': return true;
        case 'NotPolicyConditionSyntax': return conditionReadsState(condition.operand);
        case 'LogicalPolicyConditionSyntax': return conditionReadsState(condition.left) || conditionReadsState(condition.right);
        default: return false;
    }
}

function onlyRoles(condition: PolicyConditionSyntax): boolean {
    switch (condition.kind) {
        case 'RoleConditionSyntax': return true;
        case 'NotPolicyConditionSyntax': return onlyRoles(condition.operand);
        case 'LogicalPolicyConditionSyntax': return onlyRoles(condition.left) && onlyRoles(condition.right);
        default: return false;
    }
}

function violatedNegation(condition: PolicyConditionSyntax, values: readonly PersonaCallerContribution[]): PolicyConditionSyntax | null {
    if (condition.kind === 'NotPolicyConditionSyntax') return holds(condition, values) ? null : condition;
    return condition.kind === 'LogicalPolicyConditionSyntax' ? violatedNegation(condition.left, values) ?? violatedNegation(condition.right, values) : null;
}

function atom(condition: PolicyConditionSyntax, policy: string, values: PersonaCallerContribution[]): PersonaCallerRefusal | null {
    switch (condition.kind) {
        case 'AuthenticatedConditionSyntax': values.push({ kind: 'authenticated', value: 'true', type: null, policy, location: condition.location }); return null;
        case 'AnonymousConditionSyntax':
        case 'NotPolicyConditionSyntax': return null;
        case 'RoleConditionSyntax': values.push({ kind: 'role', value: condition.role, type: null, policy, location: condition.location }); return null;
        case 'GroupConditionSyntax': values.push({ kind: 'claim', value: condition.group, type: 'groups', policy, location: condition.location }); return null;
        case 'ClaimConditionSyntax':
            if (claimTypeKey(condition.claim) === claimTypeKey(roleClaimType)) return { policy, reason: 'roleClaim', location: condition.location };
            if (!condition.matchesSubject && condition.matches?.kind === 'LiteralExpressionSyntax' && typeof condition.matches.value === 'string') {
                values.push({ kind: 'claim', value: condition.matches.value, type: condition.claim, policy, location: condition.location }); return null;
            }
    }
    return { policy, reason: 'nonLiteralClaim', location: condition.location };
}

function required(condition: PolicyConditionSyntax, policy: string, values: PersonaCallerContribution[]): PersonaCallerRefusal | null {
    return condition.kind !== 'LogicalPolicyConditionSyntax' ? atom(condition, policy, values) : condition.operator === 'Or' ? null : required(condition.left, policy, values) ?? required(condition.right, policy, values);
}

function holds(condition: PolicyConditionSyntax, values: readonly PersonaCallerContribution[]): boolean {
    switch (condition.kind) {
        case 'NotPolicyConditionSyntax': return !holds(condition.operand, values);
        case 'LogicalPolicyConditionSyntax': return condition.operator === 'And' ? holds(condition.left, values) && holds(condition.right, values) : holds(condition.left, values) || holds(condition.right, values);
        default: return satisfied(condition, values);
    }
}

// A `not` never counts as satisfied while roles can still be added; holds() decides it on the finished caller.
function satisfied(condition: PolicyConditionSyntax, values: readonly PersonaCallerContribution[]): boolean {
    switch (condition.kind) {
        case 'AuthenticatedConditionSyntax': return true;
        case 'AnonymousConditionSyntax': return true;
        case 'RoleConditionSyntax': return values.some(atom => atom.kind === 'role' && atom.value === condition.role);
        case 'GroupConditionSyntax': return values.some(atom => atom.kind === 'claim' && claimTypeKey(atom.type!) === 'GROUPS' && atom.value === condition.group);
        case 'ClaimConditionSyntax': {
            const target = condition.matches;
            return !condition.matchesSubject && target?.kind === 'LiteralExpressionSyntax' && values.some(atom => atom.kind === 'claim' && claimTypeKey(atom.type!) === claimTypeKey(condition.claim) && atom.value === target.value);
        }
        case 'LogicalPolicyConditionSyntax': return condition.operator === 'And' ? satisfied(condition.left, values) && satisfied(condition.right, values) : satisfied(condition.left, values) || satisfied(condition.right, values);
        default: return false;
    }
}

function complete(condition: PolicyConditionSyntax, policy: string, values: PersonaCallerContribution[]): PersonaCallerRefusal | null {
    if (condition.kind !== 'LogicalPolicyConditionSyntax') return satisfied(condition, values) ? null : atom(condition, policy, values);
    if (condition.operator === 'And') return complete(condition.left, policy, values) ?? complete(condition.right, policy, values);
    if (satisfied(condition, values)) return null;
    const left = [...values];
    const first = complete(condition.left, policy, left);
    if (first === null) { values.push(...left.slice(values.length)); return null; }
    const right = [...values];
    if (complete(condition.right, policy, right) !== null) return first;
    values.push(...right.slice(values.length));
    return null;
}
