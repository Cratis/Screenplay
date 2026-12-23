// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { resolveActionSubjects } from '../ScreenActionSubjects';
import { ScreenActionSyntax, ScreenDataSyntax, ScreenDirectiveSyntax, ScreenGuardedActionSyntax, ScreenTableSyntax } from '../Syntax/Screens';
import { ApplicationSyntax, SliceSyntax } from '../Syntax/Structure';
import { ActionSubjectData, ActionSubjectVisibility, itemSubjects, visibleWithin } from './ActionSubjectVisibility';
import { comparisons, validateArguments, validateItemPath, viewProperties } from './GuardedActionInputs';
import { queryResultProperties } from './QueryToneValidator';
import { validateGuardedActionShadowing } from './GuardedActionShadowing';
import { GuardedInteractions } from './GuardedInteractions';
import { ParserContext } from './ParserContext';
import { validatePropertyChoices } from './PropertyChoiceValidator';
import { RefusalDeclarations } from './RefusalDeclarations';

// Resolves known subject and input shapes without guessing imported or ambiguous declarations.
export function validateGuardedActions(application: ApplicationSyntax, context: ParserContext): void {
    for (const diagnostic of resolveActionSubjects(application).diagnostics) context[diagnostic.severity](diagnostic.code, diagnostic.message, diagnostic.location, diagnostic.arguments);
    const declarations = new RefusalDeclarations(application);
    validatePropertyChoices(application, declarations, context);
    const interactions = new GuardedInteractions(declarations, context);
    interactions.structural(application);
    for (const { slice } of declarations.slices) {
        for (const screen of slice.screens) validateContainer(screen.directives, { data: [], tables: [], interactionData: [] }, slice, declarations, context, interactions);
    }
}

function tableSubjects(table: ScreenTableSyntax, subjects: readonly ScreenDataSyntax[], slice: SliceSyntax, declarations: RefusalDeclarations): readonly ScreenDataSyntax[] {
    const direct = subjects.filter(subject => subject.type.name === table.target);
    if (direct.length > 0 || subjects.length !== 1) return direct;
    const source = subjects[0];
    const fields = viewProperties(source.type.name, slice, declarations)?.filter(property => property.name === table.target && property.type.isCollection);
    return fields?.length === 1 ? [{ ...source, type: fields[0].type, by: null, location: table.location }] : [];
}

function validateContainer(directives: readonly ScreenDirectiveSyntax[], inherited: ActionSubjectVisibility, slice: SliceSyntax, declarations: RefusalDeclarations, context: ParserContext, interactions: GuardedInteractions): void {
    const visible = visibleWithin(directives, inherited);
    const { data, tables, interactionData } = visible;
    for (const directive of directives) {
        switch (directive.kind) {
            case 'ScreenGuardedActionSyntax':
                validateAction(directive, data, slice, declarations, context);
                break;
            case 'ScreenActionSyntax':
                validateItemAction(directive, itemSubjects(directive.subject, data, tables), slice, declarations, context);
                break;
            case 'ScreenBehaviorSyntax':
                interactions.at(directive.location, interactionData, slice);
                break;
            case 'ScreenUsesBehaviorSyntax':
                interactions.useAt(directive.location, interactionData, slice);
                break;
            case 'ScreenTableSyntax':
                interactions.at(directive.location, tableSubjects(directive, interactionData, slice, declarations), slice, true);
                break;
            case 'ScreenComponentSyntax':
                interactions.at(directive.location, interactionData, slice, true);
                for (const slot of directive.slots) validateContainer(slot.directives, visible, slice, declarations, context, interactions);
                break;
            case 'ScreenSectionSyntax':
                validateContainer(directive.directives, visible, slice, declarations, context, interactions);
                break;
            case 'ScreenTemplateReferenceSyntax':
                for (const slot of directive.slots) validateContainer(slot.directives, visible, slice, declarations, context, interactions);
                break;
        }
    }
}

// A need's contract includes the fields its screen reads, so only query-backed data has a closed set of fields to check.
function subjectProperties(subjects: readonly ActionSubjectData[], slice: SliceSyntax, declarations: RefusalDeclarations) {
    if (subjects.length !== 1) return null;
    const [subject] = subjects;
    return subject.kind === 'ScreenNeedSyntax' ? null : queryResultProperties(subject, slice, declarations);
}

function validateItemAction(action: ScreenActionSyntax, subjects: readonly ActionSubjectData[], slice: SliceSyntax, declarations: RefusalDeclarations, context: ParserContext): void {
    validateArguments(action.command, action.inputs ?? [], subjectProperties(subjects, slice, declarations), slice, declarations, context);
}

function validateAction(action: ScreenGuardedActionSyntax, subjects: readonly ActionSubjectData[], slice: SliceSyntax, declarations: RefusalDeclarations, context: ParserContext): void {
    const properties = subjectProperties(subjects, slice, declarations);
    for (const alternative of action.alternatives) {
        for (const comparison of comparisons(alternative.condition)) validateItemPath(comparison.left, comparison.location, properties, slice, declarations, context);
        validateArguments(alternative.command, alternative.arguments, properties, slice, declarations, context);
    }
    if (action.otherwise?.command != null) validateArguments(action.otherwise.command, action.otherwise.arguments, properties, slice, declarations, context);
    validateGuardedActionShadowing(action, context);
}
