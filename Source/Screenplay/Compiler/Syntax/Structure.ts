// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { SourceLocation } from '../Diagnostics/SourceLocation';
import { StorylineSyntax } from './Storylines';
import type { AgentsSyntax, PlatformSyntax } from './Agents';
import type { AudienceSyntax, AvailabilitySyntax, AvailableSyntax } from './Availability';
import type { RehearsalSyntax } from './Rehearsal';
import type { RoleSyntax } from './Role';
import type { GroupSyntax } from './Group';
import type { DefaultLocaleSyntax, TimeZoneSyntax } from './Calendar';
import { CommandReadMode } from './CommandReadMode';
import type { DesignProfileFacts, DesignSystemSyntax, ThemeSyntax } from './DesignSystemSyntax';
import { ReactionProductionMode } from './ReactionProductionMode';
import type { IdentitySyntax } from './IdentitySyntax';
import type { ExposureSyntax, InstanceContributionsSyntax } from './CompositionSyntax';
import { AuthorizeSyntax, PersonaSyntax, StickyNoteSyntax, UserSyntax } from './Authorization';
import { ServiceSyntax } from './Services';
import { SinkSyntax } from './Sinks';
import { SecretSyntax } from './Operations';
import { CaptureSyntax } from './Captures';
import { CommandSyntax } from './Commands';
import { ConstraintSyntax } from './Constraints';
import { GraphProjectionSyntax, GraphQuerySyntax, GraphSyntax } from './Graphs';
import { ConceptSyntax, DomainSyntax, EventSyntax, ImportSyntax, PropertySyntax, ReadModelSyntax, TypeSyntax } from './Declarations';
import { ProjectionSyntax } from './Projections';
import { PolicySyntax } from './Policies';
import { SeedSyntax } from './Seeds';
import { EventSourceSyntax } from './EventSources';
import { OperationSyntax, SystemSyntax } from './Operations';
import { StateMachineSyntax, WorkflowSyntax } from './Lifecycles';
import { QuerySyntax } from './Queries';
import { ReactionSyntax } from './Reactions';
import { ScreenSyntax } from './Screens';
import type { ShapeSyntax, UsesScreenSyntax } from './Shapes';
import type { OutletSyntax } from './Outlets';
import { ScenarioSyntax, SpecificationExampleSyntax, SpecificationSyntax } from './Specifications';
import { SyntaxNode } from './SyntaxNode';
import { BehaviorSyntax } from './Interactions';
import type { ContributionSyntax, DialogTemplateSyntax, LayoutSyntax, ScreenTemplateSyntax } from './Layouts';
import { SourceOptions } from './SourceOptions';
import { TranslationDirection } from './TranslationDirection';
import { PurposeReferenceSyntax, PurposeSyntax } from './Purposes';
import type { ProvideSyntax } from './ProvideSyntax';

// The four kinds of slice. The names are the C# SliceType members, which is also how SyntaxJson writes them.
export type SliceType = 'StateChange' | 'StateView' | 'Automation' | 'Translate';

export const sliceTypes: readonly SliceType[] = ['StateChange', 'StateView', 'Automation', 'Translate'];

// 'shows event|readmodel <Name>' - a linked copy of an element declared in another slice.
export type SlicePlacementKind = 'Event' | 'ReadModel';

export interface SlicePlacementSyntax extends SyntaxNode {
    readonly kind: 'SlicePlacementSyntax';
    readonly syntaxKind: SlicePlacementKind;
    readonly name: string;
}

export interface SliceSyntax extends SyntaxNode {
    readonly purposes?: readonly PurposeReferenceSyntax[];
    readonly provides?: readonly ProvideSyntax[];
    readonly placements?: readonly SlicePlacementSyntax[];
    readonly kind: 'SliceSyntax';
    // The screens the slice adopts with 'uses screen', written only when present.
    readonly usedScreens?: readonly UsesScreenSyntax[];
    // The 'available' gates, written only when present.
    readonly available?: readonly AvailableSyntax[];
    readonly direction?: TranslationDirection | null;
    readonly documentation?: string | null;
    readonly examples?: readonly SpecificationExampleSyntax[];
    readonly type: SliceType;
    readonly name: string;
    readonly description: string | null;
    readonly events: readonly EventSyntax[];
    readonly operations?: readonly OperationSyntax[];
    readonly commands: readonly CommandSyntax[];
    readonly queries: readonly QuerySyntax[];
    readonly projections: readonly ProjectionSyntax[];
    readonly captures: readonly CaptureSyntax[];
    readonly reactions: readonly ReactionSyntax[];
    readonly constraints: readonly ConstraintSyntax[];
    readonly specifications: readonly SpecificationSyntax[];
    readonly readModels: readonly ReadModelSyntax[];
    readonly graphs?: readonly GraphSyntax[];
    readonly graphProjections?: readonly GraphProjectionSyntax[];
    readonly graphQueries?: readonly GraphQuerySyntax[];
    readonly screens: readonly ScreenSyntax[];
}

// An 'import "<pattern>"' of other .play files. Where it is written decides where what it imports belongs:
// at the top level of a document it brings in whole documents; inside a module or feature it places each
// imported file there, so the file's top level is that module's or feature's body.
export interface FileImportSyntax extends SyntaxNode {
    readonly kind: 'FileImportSyntax';
    readonly pattern: string;
}

export interface DependsOnSyntax extends SyntaxNode {
    readonly kind: 'DependsOnSyntax';
    readonly target: string;
}

export interface FeatureSyntax extends SyntaxNode {
    readonly contributions?: readonly ContributionSyntax[];
    readonly purposes?: readonly PurposeReferenceSyntax[];
    readonly provides?: readonly ProvideSyntax[];
    readonly dependsOn?: readonly DependsOnSyntax[];
    readonly kind: 'FeatureSyntax';
    // The screens declared in the feature itself, written only when present.
    readonly screens?: readonly ScreenSyntax[];
    // The 'available' gates, written only when present.
    readonly available?: readonly AvailableSyntax[];
    readonly documentation?: string | null;
    readonly examples?: readonly SpecificationExampleSyntax[];
    readonly name: string;
    readonly description: string | null;
    readonly authorize: AuthorizeSyntax | null;
    readonly features: readonly FeatureSyntax[];
    readonly slices: readonly SliceSyntax[];
    readonly scenarios?: readonly ScenarioSyntax[];
    readonly outlets?: readonly OutletSyntax[];
    readonly fileImports: readonly FileImportSyntax[];

    // Whether the feature is not written in the document but places it - the document was imported into
    // the feature, so its top level is the feature's body.
    readonly isPlacement: boolean;
}

export interface ModuleSyntax extends SyntaxNode {
    readonly screenTemplates?: readonly ScreenTemplateSyntax[];
    readonly dialogTemplates?: readonly DialogTemplateSyntax[];
    readonly contributions?: readonly ContributionSyntax[];
    readonly purposes?: readonly PurposeReferenceSyntax[];
    readonly provides?: readonly ProvideSyntax[];
    readonly dependsOn?: readonly DependsOnSyntax[];
    readonly kind: 'ModuleSyntax';
    // The screens declared in the module itself, written only when present.
    readonly screens?: readonly ScreenSyntax[];
    // The 'available' gates, written only when present.
    readonly available?: readonly AvailableSyntax[];
    readonly documentation?: string | null;
    readonly examples?: readonly SpecificationExampleSyntax[];
    readonly name: string;
    readonly description: string | null;
    readonly authorize: AuthorizeSyntax | null;
    readonly features: readonly FeatureSyntax[];
    readonly outlets?: readonly OutletSyntax[];
    readonly fileImports: readonly FileImportSyntax[];

    // Whether the module is not written in the document but places it - the document was imported into
    // the module, so its top level is the module's body.
    readonly isPlacement: boolean;
}

export interface ApplicationContextSyntax extends SyntaxNode {
    readonly kind: 'ApplicationContextSyntax';
    readonly members: readonly ContextMemberSyntax[];
    readonly description: string | null;
}

export interface ContextMemberSyntax extends SyntaxNode {
    readonly kind: 'ContextMemberSyntax';
    readonly name: string;
}

export interface ApplicationSyntax extends SyntaxNode {
    readonly behaviors?: readonly BehaviorSyntax[];
    readonly layouts?: readonly LayoutSyntax[];
    readonly agents?: AgentsSyntax | null;
    // The 'audience' and 'availability' declarations, written only when present.
    readonly audiences?: readonly AudienceSyntax[];
    readonly availabilities?: readonly AvailabilitySyntax[];
    // The 'rehearsal' declarations, written only when present.
    readonly rehearsals?: readonly RehearsalSyntax[];
    // The 'role' declarations, written only when present.
    readonly roles?: readonly RoleSyntax[];

    // The 'group' declarations, written only when present.
    readonly groups?: readonly GroupSyntax[];
    readonly reactionProductionMode?: ReactionProductionMode | null;
    readonly commandReadMode?: CommandReadMode | null;
    readonly timeZone?: TimeZoneSyntax | null;
    readonly defaultLocale?: DefaultLocaleSyntax | null;
    readonly platform?: PlatformSyntax | null;
    readonly context?: ApplicationContextSyntax | null;
    readonly identity?: IdentitySyntax | null;
    readonly purposes?: readonly PurposeSyntax[];
    readonly provides?: readonly ProvideSyntax[];
    readonly kind: 'ApplicationSyntax';
    readonly examples?: readonly SpecificationExampleSyntax[];
    readonly sourceOptions?: SourceOptions;
    readonly domain: DomainSyntax | null;
    readonly policies?: readonly PolicySyntax[];
    readonly seeds?: readonly SeedSyntax[];
    readonly systems?: readonly SystemSyntax[];
    readonly stateMachines?: readonly StateMachineSyntax[];
    readonly workflows?: readonly WorkflowSyntax[];
    readonly eventSources?: readonly EventSourceSyntax[];
    readonly imports: readonly ImportSyntax[];
    readonly concepts: readonly ConceptSyntax[];
    readonly types: readonly TypeSyntax[];
    readonly modules: readonly ModuleSyntax[];
    readonly personas: readonly PersonaSyntax[];

    // Parser-owned typed trigger shapes for consistency checks, not part of the syntax wire projection.
    readonly declaredTriggers?: readonly { readonly name: string; readonly data: readonly PropertySyntax[]; readonly untypedValues?: readonly string[]; readonly location?: SourceLocation }[];

    // The files the document imports at its top level - whole documents, merged into the application.
    readonly fileImports: readonly FileImportSyntax[];

    // What layouts and templates expose, and what instances store for it - written only when present.
    readonly exposures?: readonly ExposureSyntax[];
    readonly instanceContributions?: readonly InstanceContributionsSyntax[];

    // The development and test users - written only when present.
    readonly users?: readonly UserSyntax[];

    // The storylines: named, ordered paths through the model - written only when present.
    readonly storylines?: readonly StorylineSyntax[];

    // The top-level shapes and the screens declared free of any slice - written only when present.
    readonly shapes?: readonly ShapeSyntax[];
    readonly screens?: readonly ScreenSyntax[];

    // The named sinks read models and graphs may choose - written only when present.
    readonly sinks?: readonly SinkSyntax[];
    // The external services a sink may store read models in - written only when present.
    readonly services?: readonly ServiceSyntax[];
    // The named secrets system settings map from - written only when present.
    readonly secrets?: readonly SecretSyntax[];

    // The sticky notes on the personas canvas - written only when present.
    readonly stickyNotes?: readonly StickyNoteSyntax[];

    // The themes and the design system they implement - written only when present.
    readonly themes?: readonly ThemeSyntax[];
    readonly designSystems?: readonly DesignSystemSyntax[];

    // Parser-owned: the theme each ui profile selects, for the design system checks. Not part of the syntax wire projection.
    readonly designProfiles?: readonly DesignProfileFacts[];
}
