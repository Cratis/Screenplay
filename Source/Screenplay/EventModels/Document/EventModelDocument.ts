// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { TranslationDirection } from '@cratis/screenplay-compiler';

// The JSON document the event model board reads (@cratis/event-models' event-model-document.schema.json).
// It is plain data - string ids, numeric enumerations, JSON Schema objects - so it can cross into a webview
// as-is and be read there with readEventModelDocument. Members the board defaults when absent are left out.

export type JsonSchemaObject = Record<string, unknown>;

export const SliceType = { stateChange: 0, stateView: 1, automation: 2, translator: 3 } as const;
export const SliceStatus = { notStarted: 0 } as const;
export const AutomationTriggerType = { timer: 0, event: 1, custom: 2, none: 3 } as const;
export const ActorType = { uiRole: 0, systemRole: 1 } as const;
export const PrototypeLayout = { absolute: 0 } as const;
export const PrototypeVisibility = { visible: 0 } as const;
export const EventItemVisibility = { private: 0, public: 1 } as const;
export const PrototypeAnchoring = { none: 0 } as const;
export const QueryParameterType = { text: 0, number: 1, boolean: 2, date: 3, time: 4, uniqueId: 5 } as const;

export interface EventModelDocument {
    id: string;
    name: string;
    collections: ModuleCollectionDocument[];
    stickyNotes: [];
    links: [];
}

export interface ModuleCollectionDocument {
    id: string;
    position: { x: number; y: number };
    modules: ModuleDocument[];
    actors: ActorDocument[];
}

// Someone the model is drawn for. A UI role gets a row of screens on the board.
export interface ActorDocument {
    id: string;
    name: string;
    actorType: number;
    description: string;
    persona?: { id: string; name: string };
}

// What a UI role has in one slice: that it has a screen, and the window the screen was designed in. The board
// draws nothing of a screen itself. A host that can draw one hands it the Scene document through the board's
// `screens` hook; otherwise the board draws a placeholder window (Cratis/Studio decisions 0026 and 0027).
export interface UserExperienceActorDocument {
    id: string;
    type: number;
    hasScreen: boolean;
    layout: number;
    windowWidth: number;
    windowHeight: number;
}

export interface ModuleDocument {
    id: string;
    name: string;
    description?: string;
    documentation?: string;
    features: FeatureDocument[];
    collapsed: boolean;
    sortOrder: number;
    commentCount: number;
}

export interface FeatureDocument {
    id: string;
    name: string;
    description?: string;
    documentation?: string;
    subFeatures: FeatureDocument[];
    slices: SliceDocument[];
    collapsed: boolean;
    rowCollapsed: boolean;
    enabled: boolean;
    commentCount: number;
}

export interface SliceDocument {
    direction?: TranslationDirection;
    id: string;
    name: string;
    sliceType: number;
    description: string;
    documentation?: string;
    status: number;
    collapsed: boolean;
    sortOrder: number;
    command?: CommandItemDocument;
    readModel?: ReadModelItemDocument;
    additionalReadModels?: ReadModelItemDocument[];
    externalEvents: ExternalEventItemDocument[];
    events: EventItemDocument[];
    queries: QueryItemDocument[];
    actors: UserExperienceActorDocument[];
    automationTrigger?: AutomationTriggerDocument;
    operations?: OperationItemDocument[];
    specifications: SliceSpecificationDocument[];
    annotations?: SliceAnnotationDocument[];
    commentCount: number;
}

// An operation of an external system a slice declares. The board draws operations only in the system row of an
// automation slice; on any other slice they are in the document but not drawn.
export interface OperationItemDocument {
    id: string;
    system: string;
    name: string;
    signature: string;
    description?: string;
}

// A finding the board draws in the slice header. Specification-targeted information also shows authored routing
// beside the specification without lengthening its title; timeline findings target only the slice header.
export interface SliceAnnotationDocument {
    severity: 'information' | 'warning' | 'error';
    message: string;
    code?: string;
    specificationId?: string;
}

// Something from outside the model a translation turns into events - for a capture, the system it reads.
export interface ExternalEventItemDocument {
    id: string;
    name: string;
}

export interface EventConstraintDocument {
    name: string;
    message: string;
}

export interface EventItemDocument {
    visibility?: number;
    origin?: string;
    id: string;
    name: string;
    description?: string;
    documentation?: string;
    schema: JsonSchemaObject;
    sourceEventId?: string;
    constraints?: { unique?: EventConstraintDocument; uniqueEventType?: EventConstraintDocument; noOverlap?: EventConstraintDocument };
}

export interface CommandRuleDocument {
    errorMessage: string;
    ruleType: string;
}

export interface CommandItemDocument {
    id: string;
    name: string;
    description?: string;
    documentation?: string;
    schema: JsonSchemaObject;
    stateSchema: JsonSchemaObject;
    logicDescription: string;
    rules: { propertyName: string; rules: CommandRuleDocument[] }[];
}

export interface ReadModelItemDocument {
    id: string;
    name: string;
    description?: string;
    documentation?: string;
    schema: JsonSchemaObject;
    materializes: boolean;
}

export interface QueryItemDocument {
    id: string;
    name: string;
    description?: string;
    parameters: { name: string; type: number }[];
}

export interface AutomationTriggerDocument {
    type: number;
    description: string;
    eventId?: string;
    schedule?: {
        intervalMinutes: number;
        intervalHours: number;
        timeOfDay: string;
        dayOfWeek: number;
        dayOfMonth: number;
        description: string;
    };
}

export interface SpecificationStepDocument {
    id: string;
    name: string;
    eventId: string;
    values: Record<string, unknown>;
}

// The one event a specification appends as its action; the board shows only this event in the When row.
export interface SpecificationWhenEventDocument {
    id: string;
    name: string;
    eventId: string;
    eventSourceId?: string;
    values: Record<string, unknown>;
}

// A read model a specification starts from or expects, pointing at the read model item it is about.
export interface SpecificationReadModelDocument {
    id: string;
    readModelItemId: string;
    name: string;
    values: Record<string, unknown>;
}

export interface SpecificationCallerDocument {
    authenticated: boolean;
    roles: string[];
    claims: Record<string, string>;
}

// Read model fixtures (with exactly) and actions or expectations not fully represented by board cards.
export interface SpecificationScreenplayMetadata {
    givenReadModels?: { name: string; values: Record<string, unknown>; exactly: boolean }[];
    thenReadModels?: { name: string; values: Record<string, unknown>; exactly: boolean }[];
    whenRedelivered?: { eventType: string; reaction: string; values: Record<string, unknown>; for?: unknown };
    thenNoEvents?: boolean;
    thenNoResult?: boolean;
}

export interface SliceSpecificationDocument {
    id: string;
    name: string;
    description?: string;
    given: SpecificationStepDocument[];
    when?: { id: string; commandId?: string; name: string; values: Record<string, unknown>; generatedValues?: Record<string, unknown> };
    whenEvent?: SpecificationWhenEventDocument;
    // The query a specification performs - its own When card, never a command's.
    whenQuery?: { queryItemId: string; name: string; arguments: Record<string, unknown> };
    caller?: SpecificationCallerDocument;
    givenReadModel?: SpecificationReadModelDocument;
    thenEvents: SpecificationStepDocument[];
    thenReadModel?: SpecificationReadModelDocument;
    thenReadModels?: SpecificationReadModelDocument[];
    thenNoEvents?: boolean;
    thenEventsInAnyOrder?: boolean;
    thenErrors: { id: string; name: string; message?: string }[];
    // Screenplay-only metadata, kept beneath one name so it never collides with fields the board reader recognizes.
    screenplay?: SpecificationScreenplayMetadata;
    thenReturns?: { value: unknown } | { fields: Record<string, unknown> };
    thenAbsentReadModels?: { name: string; key: unknown }[];
    collapsed: boolean;
}
