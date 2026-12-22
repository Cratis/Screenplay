// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { AuthorizeSyntax, PolicyRequirementSyntax } from './Authorization';
import type { AudienceSyntax, AvailabilityRequirementSyntax, AvailabilitySyntax, AvailableSyntax } from './Availability';
import type { CommandCalendarSyntax } from './Calendar';
import type { ValidateSyntax, ValidationRuleSyntax } from './Commands';
import type { ConditionSyntax } from './Conditions';
import type { PropertySyntax, TagSyntax, TypeRefSyntax } from './Declarations';
import type { CommandStreamSyntax } from './EventSources';
import type { ExpressionSyntax, IdentityExpressionSyntax, ObjectMemberSyntax, PropertyMappingSyntax } from './Expressions';
import type { CodeBlockSyntax, FileReferenceSyntax, ImplementationHintSyntax, ImplementationSyntax } from './Implementations';
import { InteractionSyntaxWalker } from './InteractionSyntaxWalker';
import type { PolicyConditionSyntax, PolicySyntax } from './Policies';
import type { ProvideSourceSyntax, ProvideSyntax } from './ProvideSyntax';
import type { ReadsSyntax } from './DependencySources';

/** Shared values, conditions and references visited by all parts of the tree. */
export abstract class ValueSyntaxWalker extends InteractionSyntaxWalker {
    visitPropertyMapping(syntax: PropertyMappingSyntax): void {
        this.visitNode(syntax);
        this.visitExpression(syntax.source);
    }

    visitProperty(syntax: PropertySyntax): void {
        this.visitNode(syntax);
        this.visitTypeRef(syntax.type);
    }

    visitTypeRef(syntax: TypeRefSyntax): void {
        this.visitNode(syntax);
    }

    visitIdentityExpression(syntax: IdentityExpressionSyntax): void { this.visitNode(syntax); }

    visitExpression(syntax: ExpressionSyntax): void {
        if (syntax.kind === 'IdentityExpressionSyntax') { this.visitIdentityExpression(syntax); return; }
        this.visitNode(syntax);
        if (syntax.kind === 'ListExpressionSyntax') {
            syntax.items.forEach(item => this.visitExpression(item));
        } else if (syntax.kind === 'ObjectExpressionSyntax') {
            syntax.members.forEach(member => this.visitObjectMember(member));
        } else if (syntax.kind === 'ArithmeticExpressionSyntax') {
            this.visitExpression(syntax.left);
            this.visitExpression(syntax.right);
        } else if (syntax.kind === 'DateOfExpressionSyntax') {
            this.visitExpression(syntax.operand);
        } else if (syntax.kind === 'TemplateExpressionSyntax') {
            syntax.parts.forEach(part => { this.visitNode(part); if (part.kind === 'TemplateInterpolationSyntax') this.visitExpression(part.expression); });
        }
    }

    visitObjectMember(syntax: ObjectMemberSyntax): void {
        this.visitNode(syntax);
        this.visitExpression(syntax.value);
    }

    visitTag(syntax: TagSyntax): void {
        this.visitNode(syntax);
        this.visitExpression(syntax.value);
    }

    visitCondition(syntax: ConditionSyntax): void {
        this.visitNode(syntax);
        if (syntax.kind === 'ComparisonConditionSyntax') {
            if (syntax.leftExpression != null) this.visitExpression(syntax.leftExpression);
            this.visitExpression(syntax.right);
        }
        else { this.visitCondition(syntax.left); this.visitCondition(syntax.right); }
    }

    visitImplementation(syntax: ImplementationSyntax): void {
        this.visitNode(syntax);
        syntax.hints.forEach(hint => this.visitImplementationHint(hint));
    }

    visitImplementationHint(syntax: ImplementationHintSyntax): void { this.visitNode(syntax); }
    visitFileReference(syntax: FileReferenceSyntax): void { this.visitNode(syntax); }
    visitCodeBlock(syntax: CodeBlockSyntax): void { this.visitNode(syntax); }
    visitCommandCalendar(syntax: CommandCalendarSyntax): void { this.visitNode(syntax); }

    visitValidate(syntax: ValidateSyntax): void {
        this.visitNode(syntax);
        if (syntax.kind === 'DeclarativeValidateSyntax') {
            syntax.rules.forEach(node => this.visitValidationRule(node));
            syntax.requirements?.forEach(node => { this.visitNode(node); this.visitCondition(node.condition); });
        } else if (syntax.kind === 'FileValidateSyntax') this.visitFileReference(syntax.file);
        else if (syntax.code != null) this.visitCodeBlock(syntax.code);
    }

    visitValidationRule(syntax: ValidationRuleSyntax): void {
        this.visitNode(syntax);
        if (syntax.implementation != null) this.visitImplementation(syntax.implementation);
        if (syntax.value !== null) this.visitExpression(syntax.value);
        if (syntax.file !== null) this.visitFileReference(syntax.file);
        if (syntax.code !== null) this.visitCodeBlock(syntax.code);
    }

    visitAudience(syntax: AudienceSyntax): void { this.visitNode(syntax); }

    visitAvailability(syntax: AvailabilitySyntax): void {
        this.visitNode(syntax);
        syntax.requirements.forEach(requirement => this.visitAvailabilityRequirement(requirement));
    }

    visitAvailable(syntax: AvailableSyntax): void {
        this.visitNode(syntax);
        this.visitAvailabilityRequirement(syntax.requirement);
    }

    visitAvailabilityRequirement(syntax: AvailabilityRequirementSyntax): void {
        switch (syntax.kind) {
            case 'ConditionAvailabilityRequirementSyntax':
                this.visitNode(syntax);
                this.visitCondition(syntax.condition);
                break;
            case 'LogicalAvailabilityRequirementSyntax':
                this.visitNode(syntax);
                this.visitAvailabilityRequirement(syntax.left);
                this.visitAvailabilityRequirement(syntax.right);
                break;
            default:
                this.visitNode(syntax);
        }
    }

    visitProvide(syntax: ProvideSyntax): void {
        this.visitNode(syntax);
        this.visitTypeRef(syntax.type);
        this.visitProvideSource(syntax.source);
    }

    visitProvideSource(syntax: ProvideSourceSyntax): void {
        this.visitNode(syntax);
        switch (syntax.kind) {
            case 'QueryProvideSourceSyntax': syntax.by.forEach(node => this.visitExpression(node)); break;
            case 'ValueProvideSourceSyntax': this.visitExpression(syntax.value); break;
            case 'CodeProvideSourceSyntax': this.visitCodeBlock(syntax.code); break;
            case 'FileProvideSourceSyntax': this.visitFileReference(syntax.file); break;
            default: break;
        }
    }

    visitPolicy(syntax: PolicySyntax): void {
        this.visitNode(syntax);
        syntax.inputs?.forEach(input => this.visitNode(input));
        syntax.reads?.forEach(reads => this.visitReads(reads));
        if (syntax.condition !== null) this.visitPolicyCondition(syntax.condition);
        if (syntax.code !== null) this.visitCodeBlock(syntax.code);
        if (syntax.file !== null) this.visitFileReference(syntax.file);
    }

    visitPolicyCondition(syntax: PolicyConditionSyntax): void {
        this.visitNode(syntax);
        if (syntax.kind === 'ClaimConditionSyntax' && syntax.matches !== null) this.visitExpression(syntax.matches);
        if (syntax.kind === 'StateConditionSyntax') this.visitCondition(syntax.comparison);
        if (syntax.kind === 'NotPolicyConditionSyntax') this.visitPolicyCondition(syntax.operand);
        if (syntax.kind === 'LogicalPolicyConditionSyntax') { this.visitPolicyCondition(syntax.left); this.visitPolicyCondition(syntax.right); }
    }

    visitAuthorize(syntax: AuthorizeSyntax): void {
        this.visitNode(syntax);
        if (!hasOwnedMappings(syntax.requirement)) syntax.mappings?.forEach(mapping => this.visitNode(mapping));
        this.visitPolicyRequirement(syntax.requirement);
    }

    visitPolicyRequirement(syntax: PolicyRequirementSyntax): void {
        this.visitNode(syntax);
        if (syntax.kind === 'LogicalPolicyRequirementSyntax') {
            this.visitPolicyRequirement(syntax.left);
            this.visitPolicyRequirement(syntax.right);
        } else {
            syntax.mappings?.forEach(mapping => this.visitNode(mapping));
        }
    }

    visitCommandStream(syntax: CommandStreamSyntax): void {
        this.visitNode(syntax);
        if (syntax.streamId !== null) this.visitPropertyMapping(syntax.streamId);
        syntax.streamIdParts.forEach(part => this.visitPropertyMapping(part));
        if (syntax.propertyCandidate !== null) this.visitProperty(syntax.propertyCandidate);
    }

    visitReads(syntax: ReadsSyntax): void {
        this.visitNode(syntax);
        syntax.byParts?.forEach(part => this.visitPropertyMapping(part));
        if (syntax.stream != null) this.visitCommandStream(syntax.stream);
    }
}

function hasOwnedMappings(requirement: PolicyRequirementSyntax): boolean {
    return requirement.kind === 'PolicyReferenceSyntax'
        ? requirement.mappings != null
        : hasOwnedMappings(requirement.left) || hasOwnedMappings(requirement.right);
}
