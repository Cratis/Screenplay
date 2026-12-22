// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { SubLanguageDefinition } from '../sub-language-registry';

// Projection Declaration Language (PDL) — embedded inside `projection` blocks.
// See https://www.cratis.io/chronicle/projections/projection-declaration-language/grammar/
export const pdl: SubLanguageDefinition = {
    tokens: [
        [/^\s*include unmatched joins(?=\s*(?:\/\/|$))/, 'keyword'],
        [
            /\b(?:description|from|every|all|nested|join|children|identified|by|key|parent|with|remove|via|clear|on|sequence|automap|no|exclude|literal|set|increment|decrement|add|subtract|count)\b/,
            'keyword',
        ],
    ],
    completions: [
        { label: 'description', insertText: 'description "${1:builder intent}"', documentation: 'Report-only description on a projection header, not on its nested blocks or variants.' },
        {
            label: 'key',
            insertText: 'key ${1:property}',
            documentation: 'Declares which property identifies the read model instance.',
        },
        {
            label: 'key parts',
            insertText: 'key\n  ${1:part} = ${2:source}\n  ${3:part} = ${4:source}',
            documentation: 'Names every flat read-model key part in a from or remove with block. Part order does not affect identity.',
        },
        {
            label: 'from',
            insertText: 'from ${1:EventType}',
            documentation: 'Maps properties from an event onto the read model.',
        },
        {
            label: 'join',
            insertText: 'join ${1:property} on ${2:key}',
            documentation: 'Joins related state onto the read model by a key property.',
        },
        {
            label: 'children',
            insertText: 'children ${1:collection} identified by ${2:key}',
            documentation: 'Projects events into a child collection on the read model.',
        },
        {
            label: 'remove with',
            insertText: 'remove with ${1:EventType}',
            documentation: 'Removes the read model instance when the event occurs. A child key block names composite read-model key parts.',
        },
        {
            label: 'parent',
            insertText: 'parent ${1:property}',
            documentation: 'Declares the property that identifies the parent of a child.',
        },
        {
            label: 'clear',
            insertText: 'clear ${1:property}',
            documentation: 'Removes the value a property holds when the event occurs.',
        },
        {
            label: 'increment',
            insertText: 'increment ${1:property}',
            documentation: 'Increments a numeric property when the event occurs.',
        },
        {
            label: 'decrement',
            insertText: 'decrement ${1:property}',
            documentation: 'Decrements a numeric property when the event occurs.',
        },
    ],
    hovers: {
        description: 'Report-only projection-header description, as quoted or fenced text; adds no executable bytes.',
        from: 'PDL — maps properties from an event onto the read model.',
        every: 'PDL — applies property mappings for every event type in the projection.',
        join: 'PDL — joins related state onto the read model by a key property.',
        children: 'PDL — projects events into a child collection on the read model.',
        identified: 'PDL — introduces the identifying key of a child collection.',
        key: 'PDL — identifies the read-model instance. An untyped child block maps every flat key part by name in from and remove with; a typed block constructs a composite value.',
        parent: 'PDL — declares the property that identifies the parent of a child.',
        remove: 'PDL — removes the read model instance when an event occurs.',
        clear: 'PDL — clear <property> removes the value a property holds; clear with <EventType> nulls a nested object.',
        increment: 'PDL — increments a numeric property when the event occurs.',
        decrement: 'PDL — decrements a numeric property when the event occurs.',
    },
};
