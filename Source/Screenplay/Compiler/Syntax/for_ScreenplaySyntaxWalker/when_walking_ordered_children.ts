// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, it } from 'vitest';
import { parse } from '../../ScreenplayCompiler';
import { ScreenplaySyntaxWalker } from '../ScreenplaySyntaxWalker';
import { SyntaxNode } from '../SyntaxNode';
import { ApplicationSyntax } from '../Structure';

class RecordingWalker extends ScreenplaySyntaxWalker {
    readonly nodes: SyntaxNode[] = [];

    override visitNode(node: SyntaxNode): void {
        this.nodes.push(node);
    }
}

function parseConformanceDocument(fileName: string): ApplicationSyntax {
    return parse(readFileSync(resolve(__dirname, '../../Conformance', fileName), 'utf8')).value;
}

describe('when walking ordered children', () => {
    it('should walk a caller and given events before the command and then assertions', () => {
        const application = parseConformanceDocument('constructs.play');
        const specification = application.modules[0].features[0].slices[0].specifications[0];
        const walker = new RecordingWalker();

        walker.visitSpecification(specification);

        const steps = walker.nodes.map(node => node.kind).filter(kind => kind.startsWith('Specification'));
        steps.should.deep.equal([
            'SpecificationSyntax', 'SpecificationCallerSyntax', 'SpecificationEventSyntax',
            'SpecificationCommandSyntax', 'SpecificationEventSyntax', 'SpecificationReadModelSyntax',
            'SpecificationQuerySyntax',
        ]);
    });

    it('should walk the source events and composite key before the projection mappings', () => {
        const application = parseConformanceDocument('constructs.play');
        const projection = application.modules[0].features[1].slices[0].projections[0];
        const walker = new RecordingWalker();

        walker.visitProjectionBlock(projection.blocks[0]);

        const children = walker.nodes.map(node => node.kind).filter(kind => /FromSyntax|EventSpecSyntax|KeySyntax|MappingSyntax/.test(kind));
        children.should.deep.equal([
            'FromSyntax', 'EventSpecSyntax', 'EventSpecSyntax', 'CompositeKeySyntax', 'SetMappingSyntax', 'CountMappingSyntax',
        ]);
    });

    it('should walk workflow timing settings before the outgoing edges', () => {
        const application = parseConformanceDocument('lifecycles.play');
        const [action] = application.workflows![0].nodes.filter(node => node.name === 'ChargeLateFee');
        const walker = new RecordingWalker();

        walker.visitWorkflowNode(action);

        walker.nodes.should.deep.equal([action, action.timeout, action.retryAfter, ...action.edges]);
    });
});
