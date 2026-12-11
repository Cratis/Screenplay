// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DeclarativeValidateSyntax, ValidationRuleSyntax } from './Commands';
import { ConditionSyntax } from './Conditions';
import { ProducesSyntax } from './Reactions';
import { SpecificationSyntax } from './Specifications';
import { SyntaxNode } from './SyntaxNode';

// The members the syntax tree gained with exact numeric source. The internal tree keeps them for every
// document, but an unmarked (Legacy) document writes the wire form it always had, so these are left out of it.
// Exact documents write the complete expanded form.
const additions: Readonly<Record<string, ReadonlySet<string>>> = Object.fromEntries(
    ('ApplicationSyntax:policies,seeds,behaviors;' +
    'ScreenBehaviorSyntax:behavior;ScreenUsesBehaviorSyntax:uses;LayoutSyntax:behaviors,usedBehaviors;ScreenTemplateSyntax:behaviors,usedBehaviors;DialogTemplateSyntax:behaviors,usedBehaviors;ScreenTableSyntax:behaviors,usedBehaviors;ScreenComponentSyntax:behaviors,usedBehaviors;' +
    'ConceptSyntax:validations;DeclarativeValidateSyntax:requirements;CodeValidateSyntax:code;' +
    'CaptureAppendSyntax:when,mappings,tags;CaptureChildrenSyntax:map;CaptureNestedSyntax:map;CaptureSyntax:map;EventSpecSyntax:key;' +
    'FromSyntax:key,parentKey;ChildrenSyntax:identifiedBy;RemoveWithSyntax:key,parentKey;RemoveViaJoinSyntax:key;ProjectionEntersOnSyntax:key;' +
    'ProjectionSyntax:key;QueryParameterSyntax:source;ProducesSyntax:when;InvokesSyntax:mappings;ReactionSyntax:where;' +
    'SpecificationSyntax:thenAbsentReadModels,thenQueries').split(';').map(entry => entry.split(':')).map(([kind, members]) => [kind, new Set(members.split(','))]));

// Every projection mapping kind, but not the always-modeled PropertyMappingSyntax.
const mappingKind = /^(?:Set|Clear|Increment|Decrement|Count|Add|Subtract)MappingSyntax$/;

export function isExactOnlyMember(kind: string, member: string): boolean {
    return additions[kind]?.has(member) === true || (mappingKind.test(kind) && (member === 'source' || member === 'value'));
}

export function isLegacyOmittedMember(node: SyntaxNode, member: string): boolean {
    // Legacy never modeled unwrapped rule payloads. Only an explicit wrapper opts into rule intent on wire.
    // A caller is only written when the specification states one; Legacy never wrote the member when it was absent.
    if (node.kind === 'SpecificationSyntax' && member === 'givenCaller') return (node as SpecificationSyntax).givenCaller == null;
    // Legacy has no older spelling to fall back to for an arithmetic condition.
    if (node.kind === 'DeclarativeValidateSyntax' && member === 'requirements') {
        return !(node as DeclarativeValidateSyntax).requirements?.some(requirement => usesArithmetic(requirement.condition));
    }
    if (node.kind === 'ProducesSyntax' && member === 'when') return !usesArithmetic((node as ProducesSyntax).when ?? null);

    return isExactOnlyMember(node.kind, member) || (node.kind === 'ValidationRuleSyntax' && (node as ValidationRuleSyntax).implementation == null && (member === 'code' || member === 'file' || member === 'implementation'));
}

function usesArithmetic(condition: ConditionSyntax | null): boolean {
    if (condition === null) return false;
    return condition.kind === 'LogicalConditionSyntax'
        ? usesArithmetic(condition.left) || usesArithmetic(condition.right)
        : condition.leftExpression?.kind === 'ArithmeticExpressionSyntax';
}
