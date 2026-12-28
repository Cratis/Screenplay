// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { validateRehearsals } from '../Parsing/RehearsalParser';
import { validateRoles } from '../Parsing/RoleParser';
import { validateGroups } from '../Parsing/GroupParser';
import { StorylineSyntax } from '../Syntax/Storylines';
import type { ShapeSyntax } from '../Syntax/Shapes';
import { validateCommandApprovals } from '../Parsing/CommandApprovalValidator';
import { validateAgents } from '../Parsing/AgentsValidator';
import { validatePlatform } from '../Parsing/PlatformValidator';
import { mergeStructuralInteractions } from '../Parsing/StructuralInteractionSites';
import { validateIdentity } from '../Parsing/IdentityValidator';
import { validateProvides } from '../Parsing/ProvideValidator';
import { validateAvailability, validateAvailabilityInvocations } from '../Parsing/AvailabilityValidator';
import { validateDesignSystem } from '../Parsing/DesignSystemValidator';
import { validateApplicationHandlers } from '../Parsing/CommandHandlerValidator';
import { ParserContext } from '../Parsing/ParserContext';
import { checkScenarioName } from '../Parsing/SpecificationParser';
import { LineReader } from '../Parsing/LineReader';
import { inheritBlueprintOutletFacts } from '../Parsing/BlueprintOutletFacts';
import { Diagnostic } from '../Diagnostics/Diagnostic';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { authorizationWasRefused, combineAuthorize } from '../Parsing/AuthorizeParser';
import { CompilationResult } from '../ScreenplayCompiler';
import { AuthorizeSyntax, PersonaSyntax, PolicyInputMappingSyntax, PolicyRequirementSyntax, UserSyntax } from '../Syntax/Authorization';
import { ConceptSyntax, TypeSyntax } from '../Syntax/Declarations';
import { ApplicationSyntax, FeatureSyntax, ModuleSyntax } from '../Syntax/Structure';
import { invalidSourceOptions, isAuthoredDocument, legacySourceOptions, SourceOptions, validatedSourceOptions } from '../Syntax/SourceOptions';
import { InvalidSyntaxJson } from '../Syntax/InvalidSyntaxJson';

// "The documents of a folder are one document": modules and features with the same name combine, and a
// name declared in two files is reported - the port of the C# PlayFolderMerge for what this compiler
// models. The semantic validation the C# merge runs afterwards is not ported.
// First-wins rules here are mirrored by the editor's contestedPaths (screenplay-language/application-contests.ts).
export function mergeDocuments(documents: readonly CompilationResult<ApplicationSyntax>[]): CompilationResult<ApplicationSyntax> {
    const diagnostics: Diagnostic[] = [];
    const applications = documents.map(document => document.value);
    const options = new Map<ApplicationSyntax, SourceOptions>();
    let invalid = false;
    for (const application of applications) {
        try {
            options.set(application, Object.hasOwn(application, 'sourceOptions') ? validatedSourceOptions(application.sourceOptions) : legacySourceOptions);
        } catch (failure) {
            if (!(failure instanceof InvalidSyntaxJson)) throw failure;
            invalid = true;
            diagnostics.push(error(DiagnosticCodes.IncompatibleNumericSource, failure.message, application.location));
        }
    }
    const asserted = applications.filter(application => options.get(application)?.numericMode === 'exact' || hasDeclarations(application));
    let sourceOptions = options.get(asserted[0]) ?? legacySourceOptions;
    for (const application of asserted.slice(1)) {
        if (options.get(application)?.numericMode !== sourceOptions.numericMode) {
            invalid = true;
            diagnostics.push(error(DiagnosticCodes.MixedNumericModes, 'Declaration-bearing documents and marked import barrels must independently select the same numeric mode.', application.location));
        }
    }
    if (invalid) sourceOptions = invalidSourceOptions;
    const named = new Map<string, SourceLocation>();
    const concepts = declaredInOneFile<ConceptSyntax>(applications.flatMap(application => application.concepts), 'declaration of', diagnostics, undefined, named);
    const types = declaredInOneFile<TypeSyntax>(applications.flatMap(application => application.types), 'declaration of', diagnostics, undefined, named);
    const identities = applications.flatMap(application => application.identity == null ? [] : [application.identity]);
    const agents = applications.flatMap(application => application.agents == null ? [] : [application.agents]);
    for (const extra of agents.slice(1)) diagnostics.push(error(DiagnosticCodes.DuplicateAgentsDeclaration, 'An application allows exactly one agents block', extra.location));
    for (const extra of identities.slice(1)) diagnostics.push(error(DiagnosticCodes.RepeatedSingularDeclarationAcrossFiles,
        `The folder already declares an identity block in '${describe(identities[0].location.path)}' - a folder compiles to one application, which can have at most one`, extra.location));
    const contexts = applications.flatMap(application => application.context == null ? [] : [application.context]);
    for (const extra of contexts.slice(1)) diagnostics.push(error(DiagnosticCodes.RepeatedSingularDeclarationAcrossFiles,
        `The folder already declares a context block in '${describe(contexts[0].location.path)}' - a folder compiles to one application, which can have at most one`, extra.location));
    const designSystems = applications.flatMap(application => application.designSystems ?? []);
    for (const extra of designSystems.slice(1)) diagnostics.push(error(DiagnosticCodes.RepeatedSingularDeclarationAcrossFiles,
        `The folder already declares a design system in '${describe(designSystems[0].location.path)}' - a folder compiles to one application, which can have at most one`, extra.location));
    const readModes = applications.filter(application => application.commandReadMode != null);
    for (const extra of readModes.slice(1)) diagnostics.push(error(DiagnosticCodes.InvalidCommandReadsDeclaration,
        "Declare 'command reads protected' once at the application root.", extra.location));
    const zones = applications.filter(application => application.timeZone != null);
    for (const extra of zones.slice(1)) diagnostics.push(error(DiagnosticCodes.InvalidTimeZoneDeclaration,
        "Declare 'time zone' once at the application root.", extra.location));
    const defaultLocales = applications.map(application => application.defaultLocale).filter(locale => locale != null);
    for (const extra of defaultLocales.slice(1)) diagnostics.push(error(DiagnosticCodes.InvalidDefaultLocaleDeclaration,
        "Declare 'default locale' only once across all application-root files.", extra.location));
    const platforms = applications.map(application => application.platform).filter(platform => platform != null);
    for (const extra of platforms.slice(1)) diagnostics.push(error(DiagnosticCodes.InvalidPlatformDeclaration,
        "Declare 'platform' only once across all application-root files.", extra.location));
    const modes = applications.filter(application => application.reactionProductionMode != null);
    for (const extra of modes.slice(1)) diagnostics.push(error(DiagnosticCodes.InvalidReactionBatchesDeclaration,
        "Declare 'reaction batches atomic' once at the application root.", extra.location));
    const domains = applications.map(application => application.domain).filter(domain => domain !== null);
    for (const extra of domains.slice(1)) {
        diagnostics.push(error(DiagnosticCodes.RepeatedSingularDeclarationAcrossFiles,
            `The folder already declares a domain in '${describe(domains[0].location.path)}' - a folder compiles to one application, which can have at most one`, extra.location));
    }
    // Modules merge before personas are claimed, so the diagnostics come in the order the C# merge reports them.
    const modules = mergeModules(applications.flatMap(application => application.modules), diagnostics);
    const personas = declaredInOneFile<PersonaSyntax>(applications.flatMap(application => application.personas), 'persona', diagnostics);
    const declaredTriggers = declaredInOneFile(applications.flatMap(application => (application.declaredTriggers ?? []).map(trigger =>
        ({ ...trigger, location: trigger.location ?? application.location }))), 'trigger', diagnostics);
    const users = declaredInOneFile<UserSyntax>(applications.flatMap(application => application.users ?? []), 'user', diagnostics);
    const storylines = declaredInOneFile<StorylineSyntax>(applications.flatMap(application => application.storylines ?? []), 'storyline', diagnostics);
    const shapes = declaredInOneFile<ShapeSyntax>(applications.flatMap(application => application.shapes ?? []), 'shape', diagnostics);
    const screens = applications.flatMap(application => application.screens ?? []);
    const declaredPolicies = applications.flatMap(application => application.policies ?? []);
    const policies = declaredInOneFile(declaredPolicies, 'policy', diagnostics);
    // Like the C# merge, a policy dropped as repeated across files is not also reported as repeated within its file.
    const droppedPolicies = declaredPolicies.filter(policy => !policies.includes(policy)).map(policy => policy.location);
    const value: ApplicationSyntax = {
        kind: 'ApplicationSyntax',
        sourceOptions,
        ...(modes.length === 0 ? {} : { reactionProductionMode: modes[0].reactionProductionMode }),
        ...(readModes.length === 0 ? {} : { commandReadMode: readModes[0].commandReadMode }),
        ...(zones.length === 0 ? {} : { timeZone: zones[0].timeZone }),
        ...(defaultLocales.length === 0 ? {} : { defaultLocale: defaultLocales[0] }),
        ...(platforms.length === 0 ? {} : { platform: platforms[0] }),
        ...(identities.length === 0 ? {} : { identity: identities[0] }),
        ...(contexts.length === 0 ? {} : { context: contexts[0] }),
        ...(agents.length === 0 ? {} : { agents: agents[0] }),
        domain: domains[0] ?? null,
        imports: firstOfEach(applications.flatMap(application => application.imports), item => item.qualifiedName),
        concepts,
        types,
        examples: applications.flatMap(application => application.examples ?? []),
        systems: applications.flatMap(application => application.systems ?? []),
        ...presentOnly('stateMachines', declaredInOneFile(applications.flatMap(application => application.stateMachines ?? []), 'state machine', diagnostics)),
        ...presentOnly('workflows', declaredInOneFile(applications.flatMap(application => application.workflows ?? []), 'workflow', diagnostics)),
        purposes: declaredInOneFile(applications.flatMap(application => application.purposes ?? []), 'purpose', diagnostics),
        ...presentOnly('provides', applications.flatMap(application => application.provides ?? [])),
        ...presentOnly('audiences', declaredInOneFile(applications.flatMap(application => application.audiences ?? []), 'audience', diagnostics)),
        ...presentOnly('availabilities', declaredInOneFile(applications.flatMap(application => application.availabilities ?? []), 'availability', diagnostics)),
        // Rehearsal names are compared ignoring case across the whole application, so the validator reports duplicates.
        ...presentOnly('rehearsals', applications.flatMap(application => application.rehearsals ?? [])),
        // Role names are compared across the whole application, so the validator reports duplicates.
        ...presentOnly('roles', applications.flatMap(application => application.roles ?? [])),
        ...presentOnly('groups', applications.flatMap(application => application.groups ?? [])),
        eventSources: applications.flatMap(application => application.eventSources ?? []),
        declaredTriggers,
        modules,
        personas,
        ...presentOnly('users', users),
        ...presentOnly('storylines', storylines),
        ...presentOnly('shapes', shapes),
        ...presentOnly('screens', screens),
        ...presentOnly('sinks', applications.flatMap(application => application.sinks ?? [])),
        ...presentOnly('services', applications.flatMap(application => application.services ?? [])),
        policies,
        seeds: applications.flatMap(application => application.seeds ?? []),
        fileImports: applications.flatMap(application => application.fileImports),
        ...presentOnly('stickyNotes', applications.flatMap(application => application.stickyNotes ?? [])),
        ...presentOnly('exposures', applications.flatMap(application => application.exposures ?? [])),
        ...presentOnly('layouts', declaredInOneFile(applications.flatMap(application => application.layouts ?? []), 'layout', diagnostics)),
        ...presentOnly('themes', declaredInOneFile(applications.flatMap(application => application.themes ?? []), 'theme', diagnostics)),
        ...presentOnly('designSystems', designSystems.slice(0, 1)),
        ...presentOnly('designProfiles', applications.flatMap(application => application.designProfiles ?? [])),
        ...presentOnly('instanceContributions', applications.flatMap(application => application.instanceContributions ?? [])),
        location: applications[0]?.location ?? { line: 1, column: 1 },
    };
    mergeStructuralInteractions(value, applications);
    inheritBlueprintOutletFacts(value, applications);
    const identityContext = new ParserContext(new LineReader([]));
    validateApplicationHandlers(value, identityContext);
    validateIdentity(value, identityContext);
    validateProvides(value, identityContext);
    validateAvailability(value, identityContext);
    validateRehearsals(value, identityContext);
    validateRoles(value, identityContext);
    validateGroups(value, identityContext);
    validateAvailabilityInvocations(value, identityContext);
    validateDesignSystem(value, identityContext);
    validateAgents(value, identityContext);
    validatePlatform(value, identityContext);
    validateCommandApprovals(value, identityContext);
    diagnostics.push(...identityContext.diagnostics);
    const documentDiagnostics = documents.flatMap(document => document.diagnostics).filter(diagnostic =>
        diagnostic.code !== DiagnosticCodes.DuplicateDeclaration || !droppedPolicies.some(location => sameLocation(location, diagnostic.location)));
    const all = [...documentDiagnostics, ...diagnostics];
    return { value, diagnostics: all, success: !all.some(diagnostic => diagnostic.severity === 'error') };
}

function hasDeclarations(application: ApplicationSyntax): boolean {
    if (isAuthoredDocument(application)) return true;
    if ((application.layouts?.length ?? 0) > 0 || application.agents != null || application.context != null || application.identity != null || application.domain !== null || application.concepts.length > 0 || application.types.length > 0 || application.personas.length > 0 || (application.users?.length ?? 0) > 0 || (application.storylines?.length ?? 0) > 0 || (application.sinks?.length ?? 0) > 0 || (application.services?.length ?? 0) > 0 || (application.policies?.length ?? 0) > 0 || (application.purposes?.length ?? 0) > 0 || (application.provides?.length ?? 0) > 0 || (application.audiences?.length ?? 0) > 0 || (application.availabilities?.length ?? 0) > 0 || (application.seeds?.length ?? 0) > 0 || (application.systems?.length ?? 0) > 0 || (application.stateMachines?.length ?? 0) > 0 || (application.workflows?.length ?? 0) > 0 || (application.eventSources?.length ?? 0) > 0 || (application.examples?.length ?? 0) > 0 || (application.stickyNotes?.length ?? 0) > 0) return true;
    const feature = (node: FeatureSyntax): boolean => !node.isPlacement || (node.examples?.length ?? 0) > 0 || node.slices.length > 0 || node.features.some(feature);
    return application.modules.some(module => !module.isPlacement || (module.examples?.length ?? 0) > 0 || module.features.some(feature));
}

function mergeModules(modules: readonly ModuleSyntax[], diagnostics: Diagnostic[]): ModuleSyntax[] {
    return groupByName(modules).map(placedLast).map(parts => {
        if (parts.length === 1) return mergeStructuralInteractions({ ...parts[0], isPlacement: false, features: parts[0].features.map(unplaced) }, parts);
        const owner = mergeStructuralInteractions({
            ...parts[0],
            isPlacement: false,
            ...presentOnly('screens', parts.flatMap(part => part.screens ?? [])),
            fileImports: parts.flatMap(part => part.fileImports),
            examples: parts.flatMap(part => part.examples ?? []),
            purposes: firstOfEach(parts.flatMap(part => part.purposes ?? []), reference => reference.name),
            ...presentOnly('screenTemplates', declaredInOneFile(parts.flatMap(part => part.screenTemplates ?? []), 'screen template', diagnostics)),
            ...presentOnly('dialogTemplates', declaredInOneFile(parts.flatMap(part => part.dialogTemplates ?? []), 'dialog template', diagnostics)),
            ...presentOnly('contributions', parts.flatMap(part => part.contributions ?? [])),
            ...presentOnly('provides', parts.flatMap(part => part.provides ?? [])),
            ...presentOnly('available', parts.flatMap(part => part.available ?? [])),
            description: firstDescription(parts, `module '${parts[0].name}'`, diagnostics),
            documentation: firstDocumentation(parts, `module '${parts[0].name}'`, diagnostics),
            authorize: parts.some(part => authorizationWasRefused(part.fileImports))
                ? null
                : combineAuthorization(parts.map(part => part.authorize), `module '${parts[0].name}'`, diagnostics),
            dependsOn: groupDependencies(parts),
        }, parts, diagnostics);
        return mergeStructuralInteractions({ ...owner, features: mergeFeatures(parts.flatMap(part => part.features), diagnostics) }, [owner]);
    });
}

function mergeFeatures(features: readonly FeatureSyntax[], diagnostics: Diagnostic[]): FeatureSyntax[] {
    return groupByName(features).map(placedLast).map(parts => {
        if (parts.length === 1) return unplaced(parts[0]);
        const owner = mergeStructuralInteractions({
            ...parts[0],
            isPlacement: false,
            ...presentOnly('screens', parts.flatMap(part => part.screens ?? [])),
            fileImports: parts.flatMap(part => part.fileImports),
            examples: parts.flatMap(part => part.examples ?? []),
            purposes: firstOfEach(parts.flatMap(part => part.purposes ?? []), reference => reference.name),
            ...presentOnly('provides', parts.flatMap(part => part.provides ?? [])),
            ...presentOnly('available', parts.flatMap(part => part.available ?? [])),
            description: firstDescription(parts, `feature '${parts[0].name}'`, diagnostics),
            ...presentOnly('contributions', parts.flatMap(part => part.contributions ?? [])),
            documentation: firstDocumentation(parts, `feature '${parts[0].name}'`, diagnostics),
            authorize: parts.some(part => authorizationWasRefused(part.fileImports))
                ? null
                : combineAuthorization(parts.map(part => part.authorize), `feature '${parts[0].name}'`, diagnostics),
            dependsOn: groupDependencies(parts),
        }, parts, diagnostics);
        const scenarios = parts.flatMap(part => part.scenarios ?? []);
        const names = new Set<string>();
        const context = { error: (code: string, message: string, location: SourceLocation) => diagnostics.push({ code, message, location, severity: 'error' }) };
        scenarios.forEach(scenario => checkScenarioName(context, names, scenario.name, 'scenario', scenario.location));
        return mergeStructuralInteractions({ ...owner,
            ...(scenarios.length === 0 ? {} : { scenarios }),
            features: mergeFeatures(parts.flatMap(part => part.features), diagnostics),
            slices: declaredInOneFile(parts.flatMap(part => part.slices), 'slice', diagnostics, `feature '${parts[0].name}'`),
        }, [owner]);
    });
}

// Dependencies accumulate in path order, independently of which header owns the container.
function groupDependencies(parts: readonly (ModuleSyntax | FeatureSyntax)[]) {
    return [...parts].sort((left, right) => (left.location.path ?? '') < (right.location.path ?? '') ? -1 : (left.location.path ?? '') > (right.location.path ?? '') ? 1 : 0).flatMap(part => part.dependsOn ?? []);
}

// Where a module or feature is written comes before files merely placed in it, so the merged one is located
// at its declaration. Within each kind, path order is kept.
function placedLast<T extends { readonly isPlacement: boolean }>(parts: readonly T[]): T[] {
    return [...parts.filter(part => !part.isPlacement), ...parts.filter(part => part.isPlacement)];
}

// Once merged, a feature is the feature - whether a file was placed in it no longer says anything.
function unplaced(feature: FeatureSyntax): FeatureSyntax {
    return mergeStructuralInteractions({ ...feature, isPlacement: false, features: feature.features.map(unplaced) }, [feature]);
}

// Combines the gates files declare on one module or feature with 'and', never weakening an earlier one. The
// same gate repeated in another file says nothing new and is reported and left out.
function combineAuthorization(declarations: readonly (AuthorizeSyntax | null)[], owner: string, diagnostics: Diagnostic[]): AuthorizeSyntax | null {
    const kept: AuthorizeSyntax[] = [];
    for (const authorization of declarations.filter(declaration => declaration !== null)) {
        const first = kept.find(earlier => earlier.location.path !== authorization.location.path
            && sameMappings(earlier.mappings, authorization.mappings)
            && sameRequirement(earlier.requirement, authorization.requirement));
        if (first !== undefined) {
            diagnostics.push(warning(DiagnosticCodes.DuplicateAuthorizationAcrossFiles,
                `An identical authorization is already declared on the ${owner} in '${describe(first.location.path)}' - this repeated gate is ignored`, authorization.location));
            continue;
        }
        kept.push(authorization);
    }
    const context = new ParserContext(new LineReader([]));
    let combined: AuthorizeSyntax | null = null;
    for (const next of kept) {
        combined = combineAuthorize(combined, next, context);
        if (combined === null) break;
    }
    diagnostics.push(...context.diagnostics);
    return combined;
}

function sameRequirement(first: PolicyRequirementSyntax, second: PolicyRequirementSyntax): boolean {
    const pending = [{ first, second }];
    while (pending.length > 0) {
        const pair = pending.pop()!;
        if (pair.first.kind === 'PolicyReferenceSyntax' && pair.second.kind === 'PolicyReferenceSyntax') {
            if (pair.first.name !== pair.second.name || !sameMappings(pair.first.mappings, pair.second.mappings)) return false;
        } else if (pair.first.kind === 'LogicalPolicyRequirementSyntax' && pair.second.kind === 'LogicalPolicyRequirementSyntax') {
            if (pair.first.operator !== pair.second.operator) return false;
            pending.push({ first: pair.first.left, second: pair.second.left }, { first: pair.first.right, second: pair.second.right });
        } else {
            return false;
        }
    }
    return true;
}

function sameMappings(first?: readonly PolicyInputMappingSyntax[] | null, second?: readonly PolicyInputMappingSyntax[] | null): boolean {
    const left = first ?? [];
    const right = second ?? [];
    return left.length === right.length && left.every((mapping, index) => mapping.input === right[index].input && mapping.property === right[index].property);
}

function firstOfEach<T>(items: readonly T[], key: (item: T) => string): T[] {
    const seen = new Set<string>();
    return items.filter(item => !seen.has(key(item)) && seen.add(key(item)) !== undefined);
}

// Groups by name, keeping the order each name first appears in.
function groupByName<T extends { readonly name: string }>(items: readonly T[]): T[][] {
    const groups = new Map<string, T[]>();
    for (const item of items) {
        groups.set(item.name, [...(groups.get(item.name) ?? []), item]);
    }
    return [...groups.values()];
}

function firstDocumentation(parts: readonly { documentation?: string | null; location: SourceLocation }[], owner: string, diagnostics: Diagnostic[]): string | null {
    const documented = parts.filter(part => part.documentation != null);
    for (const disagreeing of documented.slice(1).filter(part => part.documentation !== documented[0].documentation)) {
        diagnostics.push(warning(DiagnosticCodes.ConflictingDocumentationAcrossFiles,
            `The ${owner} is already documented in '${describe(documented[0].location.path)}' - keeping that documentation`, disagreeing.location));
    }
    return documented[0]?.documentation ?? null;
}

function firstDescription(parts: readonly { description: string | null; location: SourceLocation }[], owner: string, diagnostics: Diagnostic[]): string | null {
    const described = parts.filter(part => part.description !== null);
    for (const disagreeing of described.slice(1).filter(part => part.description !== described[0].description)) {
        diagnostics.push(warning(DiagnosticCodes.ConflictingDescriptionAcrossFiles,
            `The ${owner} is already described in '${describe(described[0].location.path)}' - keeping that description`, disagreeing.location));
    }
    return described[0]?.description ?? null;
}

// Keeps the first declaration of each name; one in another file with the same name is reported and dropped.
// A repeat within one file is left for that file's own checks.
function declaredInOneFile<T extends { readonly name: string; readonly location: SourceLocation }>(
    declarations: readonly T[], keyword: string, diagnostics: Diagnostic[], within?: string, claimed = new Map<string, SourceLocation>()): T[] {
    const kept: T[] = [];
    for (const declaration of declarations) {
        const first = claimed.get(declaration.name);
        if (first !== undefined && first.path !== declaration.location.path) {
            diagnostics.push(error(DiagnosticCodes.RepeatedDeclarationAcrossFiles,
                `Duplicate ${keyword} '${declaration.name}'${within === undefined ? '' : ` in ${within}`} - already declared in '${describe(first.path)}'`, declaration.location));
            continue;
        }
        if (first === undefined) {
            claimed.set(declaration.name, declaration.location);
        }
        kept.push(declaration);
    }
    return kept;
}

const describe = (path: string | undefined): string => path ?? 'another file';
const sameLocation = (left: SourceLocation, right: SourceLocation): boolean => left.path === right.path && left.line === right.line && left.column === right.column;
const error = (code: string, message: string, location: SourceLocation): Diagnostic => ({ severity: 'error', code, message, location });
const warning = (code: string, message: string, location: SourceLocation): Diagnostic => ({ severity: 'warning', code, message, location });

// Composition members are written only when a document declares them, matching the C# canonical JSON.
function presentOnly<TKey extends string, TValue>(key: TKey, values: readonly TValue[]): Partial<Record<TKey, readonly TValue[]>> {
    return values.length === 0 ? {} : { [key]: values } as Partial<Record<TKey, readonly TValue[]>>;
}
