// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, beforeEach, it } from 'vitest';
import { diagnosticCodes } from '../../diagnostic-codes';
import { eventContextPaths } from '../../event-context';
import { ValidationIssue, validateLines } from '../../validation';

function validate(...mappings: string[]): ValidationIssue[] {
    return validateLines([
        'projection Statistics => StatisticsReadModel',
        '  from Happened',
        ...mappings.map((mapping) => `    ${mapping}`),
    ]);
}

describe('when validating every event context path the catalog lists', () => {
    let issues: ValidationIssue[];

    beforeEach(() => {
        issues = validate(
            ...eventContextPaths.map((path, index) => `value${index} = $eventContext.${path.path}`),
            ...eventContextPaths.map((path) => `count countBy.$eventContext.${path.path}`),
            'week = $eventContext.occurred.Week()',
            'type = $eventContext.EventType.Id',
        );
    });

    it('should report nothing', () => {
        issues.should.be.empty;
    });
});

describe('when validating a projection with an unknown caused-by property', () => {
    it('should show the shared error once', () => {
        const issues = validateLines([
            'module M',
            '  feature F',
            '    slice StateView S',
            '      event E',
            '      projection P',
            '        from E',
            '          owner = $causedBy.owner',
        ]);

        issues.filter(issue => issue.line === 6).map(issue => [issue.code, issue.severity, issue.startColumn])
            .should.deep.equal([[diagnosticCodes.unknownCausedByProperty, 'error', 11]]);
    });
});

describe('when validating an unknown event context member', () => {
    let issues: ValidationIssue[];

    beforeEach(() => {
        issues = validate('cause = $eventContext.causationId');
    });

    it('should warn with the compiler code', () => {
        issues.map((issue) => [issue.code, issue.severity]).should.deep.equal([[diagnosticCodes.unknownEventContextMember, 'warning']]);
    });

    it('should squiggle the whole path', () => {
        const [issue] = issues;
        [issue.startColumn, issue.endColumn].should.deep.equal([13, 13 + '$eventContext.causationId'.length]);
    });
});

describe('when validating an unknown event context sub-path', () => {
    let issues: ValidationIssue[];

    beforeEach(() => {
        issues = validate('week = $eventContext.occurred.week');
    });

    it('should warn with the compiler code', () => {
        issues.map((issue) => [issue.code, issue.severity]).should.deep.equal([[diagnosticCodes.unknownEventContextPath, 'warning']]);
    });
});

describe('when validating a path below an event context collection', () => {
    let issues: ValidationIssue[];

    beforeEach(() => {
        issues = validate('count byTag.$eventContext.tags.value');
    });

    it('should report an error with the compiler code', () => {
        issues.map((issue) => [issue.code, issue.severity]).should.deep.equal([[diagnosticCodes.eventContextPathBelowCollection, 'error']]);
    });
});

describe('when validating a dynamic key naming no event context member', () => {
    let issues: ValidationIssue[];

    beforeEach(() => {
        issues = validate('count byNothing.$eventContext');
    });

    it('should report an error with the compiler code', () => {
        issues.map((issue) => [issue.code, issue.severity]).should.deep.equal([[diagnosticCodes.missingEventContextPath, 'error']]);
    });
});

describe('when validating a dynamic key naming another source', () => {
    let issues: ValidationIssue[];

    beforeEach(() => {
        issues = validate('count bySource.$eventSourceId');
    });

    it('should warn with the compiler code', () => {
        issues.map((issue) => [issue.code, issue.severity]).should.deep.equal([[diagnosticCodes.unresolvedDynamicKeySource, 'warning']]);
    });
});

describe('when validating dynamic keys from the event content and who caused it', () => {
    let issues: ValidationIssue[];

    beforeEach(() => {
        issues = validate(
            'slots.$eventContent.slot.name = series',
            'count byUser.$causedBy.userName',
            'set once owners.$causedBy.subject = $causedBy.name',
            'remove slots.$eventContent.slot',
            'remove @with.$eventContent.slot',
        );
    });

    it('should report nothing', () => {
        issues.should.be.empty;
    });
});

describe('when validating malformed dynamic keys', () => {
    let issues: ValidationIssue[];

    beforeEach(() => {
        issues = validate('count bySlot.$eventContent', 'count byUser.$causedBy.email');
    });

    it('should report each with the compiler code', () => {
        issues.map((issue) => [issue.code, issue.severity]).should.deep.equal([
            [diagnosticCodes.invalidDynamicKey, 'error'],
            [diagnosticCodes.invalidDynamicKey, 'error'],
        ]);
    });
});

describe('when validating a remove line without a dynamic key', () => {
    let issues: ValidationIssue[];

    beforeEach(() => {
        issues = validate('remove slots');
    });

    it('should report an error with the compiler code', () => {
        issues.map((issue) => [issue.code, issue.severity]).should.deep.equal([[diagnosticCodes.removeKeyWithoutDynamicKey, 'error']]);
    });
});

describe('when validating a clear line with a dynamic key', () => {
    let issues: ValidationIssue[];

    beforeEach(() => {
        issues = validate('clear slots.$eventContent.slot', 'clear slots');
    });

    it('should report an error pointing at remove with the compiler code', () => {
        issues.map((issue) => [issue.code, issue.severity]).should.deep.equal([[diagnosticCodes.clearDynamicKey, 'error']]);
    });
});
