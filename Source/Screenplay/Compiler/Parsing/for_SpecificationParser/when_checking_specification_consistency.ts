// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { parse } from '../../ScreenplayCompiler';

const findings = (source: string, ...codes: string[]) => parse(source).diagnostics.filter(diagnostic => codes.includes(diagnostic.code)).map(diagnostic => diagnostic.code);

const commandFixture = (type: string, assignment: string) => `concept Status : Enum
  ready
concept Token : String
type Detail
  status Status
module Records
  feature Entries
    slice Automation Record
      command RecordEntry
        value ${type}
      specification Records
        when RecordEntry
          ${assignment}`;

describe('when checking specification value shapes', () => {
    it.each([
        ['Detail', 'value\n            status = "bogus"', 'PLAY0286'],
        ['Detail[]', 'value\n            item\n              status = "ready"\n            item\n              status = "bogus"', 'PLAY0286'],
        ['Status', 'value = false', 'PLAY0286'],
        ['Status', 'value = 0.00001', 'PLAY0286'],
        ['Status', 'value = -0', 'PLAY0286'],
        ['Status', 'value = null', 'PLAY0286'],
        ['Status', 'value = Status.ready', undefined],
        ['Detail optional', 'value = null', undefined],
        ['Detail', 'value\n            item 1', 'PLAY0293'],
        ['Detail[]', 'value\n            status = "ready"', 'PLAY0293'],
        ['String[]', 'value = "record"', 'PLAY0293'],
        ['Token', 'value\n            status = "ready"', 'PLAY0293'],
        ['UnresolvedType', 'value\n            item 1', undefined],
        ['UnresolvedType', 'value\n            status = "ready"', undefined],
    ])('checks a %s assignment of %s against its declared shape', (type, assignment, code) => {
        expect(findings(commandFixture(type, assignment), 'PLAY0286', 'PLAY0292', 'PLAY0293')).toEqual(code === undefined ? [] : [code]);
    });

    it('reports the exact enum fixture value without rounding it', () => {
        const source = `numbers exact\n${commandFixture('Status', 'value = 9007199254740993')}`;
        const messages = parse(source).diagnostics.filter(diagnostic => diagnostic.code === 'PLAY0286').map(diagnostic => diagnostic.message);
        expect(messages).toEqual(["Value '9007199254740993' for 'value' is not a declared member of enum 'Status'"]);
    });

    it('uses the owning types of query arguments and result rows', () => {
        const source = `concept DisplayState : Enum
  visible
concept FilterState : Enum
  requested
module Records
  feature Entries
    slice StateView Browse
      readmodel Row
        status DisplayState
      query Lookup => Row
        filter status FilterState
      specification ReadsEntries
        given readmodel Row
          status = requested
        when query Lookup
          status = visible
        then result
          status = requested
      specification ChecksQuery
        then readmodel Row
          status = requested
        then query Lookup
          arguments
            status = visible
          result
            status = requested`;
        expect(findings(source, 'PLAY0286')).toEqual(Array<string>(6).fill('PLAY0286'));
        const valid = source.replace(/status = (requested|visible)/g, (_, state: string) => `status = ${state === 'requested' ? 'visible' : 'requested'}`);
        expect(findings(valid, 'PLAY0286')).toEqual([]);
    });
});

const conditionalFixture = (condition: string, assignments: string, mode: string) => `${mode}module Records
  feature Entries
    slice Automation Record
      command RecordEntry
        count Decimal
        other Decimal
        produces when ${condition}
          EntryRecorded
      event EntryRecorded
      specification Records
        when RecordEntry
          ${assignments}
        then EntryRecorded`;

describe('when proving a conditional specification outcome unreachable', () => {
    it.each([
        ['count > 3', 'count = 3', 'numbers exact\n', false],
        ['count >= 3', 'count = 3', 'numbers exact\n', true],
        ['count < 3', 'count = 3', 'numbers exact\n', false],
        ['count <= 3', 'count = 3', 'numbers exact\n', true],
        ['count != 3', 'count = 3', '', false],
        ['count != 3', 'count = 4', '', true],
        ['count > 3', 'count = 2', '', true],
        ['count == 3 and other == 2', 'count = 4', '', false],
        ['count == 3 and other == 2', 'count = 3', '', true],
        ['count == 3 and other == 2', 'count = 3\n          other = 2', '', true],
        ['count == 3 or other == 2', 'count = 3', '', true],
        ['count == 3 or other == 2', 'count = 4', '', true],
        ['count == 3 or other == 2', 'count = 4\n          other = 4', '', false],
        ['count + 1 == 3', 'count = 3', '', true],
        ['count == other', 'count = 3\n          other = 4', '', false],
    ])('evaluates %s only with facts known from %s', (condition, assignments, mode, reachable) => {
        expect(findings(conditionalFixture(condition, assignments, mode), 'PLAY0285')).toEqual(reachable ? [] : ['PLAY0285']);
    });
});

const reactionFixture = (route: string) => `reaction Claimer
        when Approved
          ${route}
      reaction Settler
        when Refused
          produces Settled
      specification Approving
        when Approve
        then Settled`;

const routesFixture = (route: string) => `module Records
  feature Entries
    slice Automation Record
      command Approve
        produces Approved
      command Claim
        produces Claimed
      event Approved
      event Claimed
      event Refused
      event Settled
      ${reactionFixture(route)}`;

describe('when considering other paths to an asserted event', () => {
    it.each([
        ['produces Refused', true],
        ['invokes Claim\n          invokes Claim\n            on refused\n              produces Refused', true],
        ['file Reactions/Claim.cs', true],
        ['invokes Claim', false],
        ['invokes Approve', false],
        ['invokes MissingCommand', true],
        ['produces UnresolvedEvent', true],
    ])('accounts for the reachable reaction route %s', (route, reachable) => {
        expect(findings(routesFixture(route), 'PLAY0285')).toEqual(reachable ? [] : ['PLAY0285']);
    });

    it.each([
        ['Packed', 'Shipped', true],
        ['Packed', 'Settled', true],
        ['Unrelated', 'Shipped', false],
    ])('follows publications from %s when the specification expects %s', (occurrence, expected, reachable) => {
        const source = `module Orders
  feature Translation
    slice Translate Publish
      direction outbound
      command Pack
        produces Packed
      event Packed
      event Unrelated
      event Settled
      public event Shipped
      projection Shipment => Shipped
        from ${occurrence}
      reaction SettleShipment
        when Shipped
          produces Settled
      specification Publishes
        when Pack
        then ${expected}`;
        expect(findings(source, 'PLAY0285')).toEqual(reachable ? [] : ['PLAY0285']);
    });

    it('does not infer invocations from an opaque reaction body', () => {
        const fixture = routesFixture('file Reactions/Claim.cs').replace('then Settled', 'then invokes Claim');
        expect(findings(fixture, 'PLAY0816')).toEqual([]);
        const declarative = fixture.replace('file Reactions/Claim.cs', 'produces Refused');
        expect(findings(declarative, 'PLAY0816')).toEqual(['PLAY0816']);
    });

    it('does not use the command of another slice to prove a local event reachable', () => {
        const source = `${routesFixture('invokes External')}
    slice Automation Elsewhere
      command External
        produces Settled`;
        expect(findings(source, 'PLAY0285')).toEqual(['PLAY0285']);
    });
});

describe('when a specification leaves a command value out', () => {
    const omitted = (condition: string) => `type Detail
  text String optional
module Recording
  feature Entries
    slice Automation Record
      command AddNote
        id String
        title String
        note String optional
        detail Detail optional
        produces when ${condition}
          NoteRecorded
            id = id
      event NoteRecorded
        id String
      specification RecordsTheNote
        when AddNote
          id = "one"
        then NoteRecorded
          id = "one"`;

    it.each([
        ['note != null', true],
        ['note == null', false],
        ['note != null and id == "one"', true],
        ['note != null and title == "text"', true],
        ['note != null or id == "one"', false],
        ['note != null or id == "two"', true],
        ['note != null or title == "text"', false],
        ['note == "text"', false],
        ['note != "text"', false],
        ['title != null', false],
        ['detail.text != null', false],
    ])('decides whether %s can hold', (condition, unreachable) => {
        expect(findings(omitted(condition), 'PLAY0285')).toEqual(unreachable ? ['PLAY0285'] : []);
    });
});
