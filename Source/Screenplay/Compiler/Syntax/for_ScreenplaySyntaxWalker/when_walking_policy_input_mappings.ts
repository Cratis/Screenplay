// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { parse } from '../../ScreenplayCompiler';
import type { PolicyInputMappingSyntax, PolicyReferenceSyntax } from '../Authorization';
import { ScreenplaySyntaxWalker } from '../ScreenplaySyntaxWalker';
import type { SyntaxNode } from '../SyntaxNode';

class RecordingWalker extends ScreenplaySyntaxWalker {
    readonly order: string[] = [];

    override visitNode(node: SyntaxNode): void {
        if (node.kind === 'PolicyReferenceSyntax') this.order.push((node as PolicyReferenceSyntax).name);
        else if (node.kind === 'PolicyInputMappingSyntax') this.order.push((node as PolicyInputMappingSyntax).property);
        else this.order.push(node.kind);
    }
}

describe('when walking policy input mappings', () => {
    it.each([
        ['', ['AuthorizeSyntax', 'homeRegion', 'Primary']],
        ['\n  authorize Secondary\n    region = workRegion', ['AuthorizeSyntax', 'LogicalPolicyRequirementSyntax', 'Primary', 'homeRegion', 'Secondary', 'workRegion']],
    ])('should visit the gate and its mapped references in C# walker order', (lines, order) => {
        const gate = parse(`module Directory\n  authorize Primary\n    region = homeRegion${lines}`).value.modules[0].authorize!;
        const walker = new RecordingWalker();

        walker.visitAuthorize(gate);

        expect(walker.order).toEqual(order);
    });
});
