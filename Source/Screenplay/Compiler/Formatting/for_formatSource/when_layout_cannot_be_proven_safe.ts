// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeEach, describe, it, vi } from 'vitest';
import { formatSource } from '../../index';
import { InvalidSyntaxJson } from '../../Syntax/InvalidSyntaxJson';
import { toCompleteSyntaxJson } from '../../Syntax/SyntaxJson';
import { layoutSource } from '../SourceLayout';

vi.mock('../SourceLayout', () => ({ layoutSource: vi.fn() }));
vi.mock('../../Syntax/SyntaxJson', async importOriginal => {
    const actual = await importOriginal<typeof import('../../Syntax/SyntaxJson')>();
    return { ...actual, toCompleteSyntaxJson: vi.fn(actual.toCompleteSyntaxJson) };
});

const source = 'type Original\n  // Keep this  gap\n  field String\n';
const layout = vi.mocked(layoutSource);
const projection = vi.mocked(toCompleteSyntaxJson);

function shouldRefuse(text: string): void {
    const result = formatSource(text);
    (result.success ? '' : result.reason).should.not.be.empty;
    Object.hasOwn(result, 'text').should.be.false;
}

describe('when the formatter cannot prove that layout is safe', () => {
    beforeEach(() => {
        layout.mockReset().mockReturnValue(source);
        projection.mockReset();
    });

    it.each([
        source.replace('Original', 'Different'),
        source.replace('this  gap', 'this gap'),
        source.replace('  field', 'field'),
        source + '// Extra comment\n',
    ])('should refuse edits that change lexemes, comments, or syntax (%s)', candidate => {
        layout.mockReturnValue(candidate);
        shouldRefuse(source);
    });

    it('should refuse invalid source', () => shouldRefuse('type Original\n  ???\n'));

    it('should refuse unstable edits', () => {
        layout.mockReturnValueOnce(source).mockReturnValueOnce(source.replace('field String', 'field  String'));
        shouldRefuse(source);
    });

    it('should refuse edits when syntax cannot be projected for comparison', () => {
        projection.mockImplementationOnce(() => { throw new InvalidSyntaxJson('The syntax projection failed.'); });
        shouldRefuse(source);
    });

    it('should not mask an unexpected projection failure as a refusal', () => {
        const failure = new Error('Unexpected projection failure');
        projection.mockImplementationOnce(() => { throw failure; });
        (() => formatSource(source)).should.throw(failure);
    });
});
