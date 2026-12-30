// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { SubLanguageDefinition } from '../sub-language-registry';

// Change Data Capture Language (CDL) — embedded inside `capture` blocks. This is the
// lightweight definition mixed into the composite `.play` tokenizer; the full standalone
// CDL language (its own tokenizer, context-aware completions, hover, and validation) lives
// in `./capture` and is what `@cratis/screenplay-language/capture` exposes to consumers.
export const cdl: SubLanguageDefinition = {
    tokens: [
        [
            /\b(?:source|api|route|poll|response|paging|pages|url|token|link|path|topic|key|map|translate|split|append|tag|when|children|nested|identified|by|from|to|and|or|added|removed|is|event)\b/,
            'keyword',
        ],
    ],
    completions: [
        {
            label: 'source',
            insertText: 'source ${1:api}',
            documentation: 'Declares where the captured data comes from.',
        },
        {
            label: 'key',
            insertText: 'key ${1:property}',
            documentation: 'Declares which source property identifies an instance.',
        },
        {
            label: 'map',
            insertText: 'map\n    ${1:property} = ${2:source}',
            documentation: 'Maps and translates source values before events are appended.',
        },
        {
            label: 'append',
            insertText: 'append ${1:EventType}\n    when ${2:property}',
            documentation: 'Appends an event when the source data changes.',
        },
        {
            label: 'translate',
            insertText: 'translate\n    "${1:source}" => ${2:target}',
            documentation: 'Translates source values into Screenplay values.',
        },
        {
            label: 'children',
            insertText: 'children ${1:collection} identified by ${2:key}',
            documentation: 'Captures changes in a child collection of the source data.',
        },
        {
            label: 'when added',
            insertText: 'when added',
            documentation: 'Appends the event when a new item appears in the source.',
        },
        {
            label: 'when removed',
            insertText: 'when removed',
            documentation: 'Appends the event when an item disappears from the source.',
        },
    ],
    hovers: {
        source: 'CDL — declares where the captured data comes from.',
        api: 'CDL — as a source type, polls an HTTP API; as a source property (`api <ServiceName>`), references a named External Service for the base URL and authentication.',
        route: 'CDL — optional path appended to an API source\'s External Service base URL.',
        poll: 'CDL — the polling interval for an API source, e.g. 5m.',
        response: 'CDL — on an API source, the dot-separated path to the list (or single instance) in each response, e.g. `response data.items`.',
        paging: 'CDL — on an API source, how the next page is found: `paging url <path>`, `paging token <path> as <parameter>` or `paging link`.',
        pages: 'CDL — on an API source, the most pages a poll follows, e.g. `pages 20`. Only lowers the Chronicle limit.',
        path: 'CDL — the inbound path a webhook source listens on.',
        topic: 'CDL — the topic a message source subscribes to.',
        key: 'CDL — declares which source property identifies an instance. On a `source events` capture, `key <property> is event source` promises each captured event is sourced by that key.',
        is: 'CDL — in `key <property> is event source`, marks the key as the event source of every captured event.',
        map: 'CDL — maps and translates source values before events are appended.',
        translate: 'CDL — translates source values into Screenplay values.',
        append: 'CDL — appends an event when the source data changes.',
        when: 'CDL — the change condition: a property change, added, or removed.',
        added: 'CDL — matches items that appear in the source.',
        removed: 'CDL — matches items that disappear from the source.',
        children: 'CDL — captures changes in a child collection of the source data.',
        identified: 'CDL — introduces the identifying key of a child collection.',
    },
};
