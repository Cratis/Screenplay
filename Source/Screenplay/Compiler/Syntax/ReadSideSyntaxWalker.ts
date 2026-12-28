// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { CaptureAppendSyntax, CaptureChildrenSyntax, CaptureMapOperationSyntax, CaptureNestedSyntax, CaptureSourceSettingSyntax, CaptureSourceSyntax, CaptureSyntax } from './Captures';
import type { ConstraintSyntax } from './Constraints';
import type { ReadModelSyntax } from './Declarations';
import { ExecutionSyntaxWalker } from './ExecutionSyntaxWalker';
import type { GraphEdgeBlockSyntax, GraphHandlerSyntax, GraphNodeBlockSyntax, GraphProjectionSyntax, GraphQuerySyntax, GraphSyntax } from './Graphs';
import type {
    ChildrenSyntax, EventSpecSyntax, FromSyntax, JoinEventSyntax, KeySyntax, MappingSyntax, ProjectionBlockSyntax,
    ProjectionEntersOnSyntax, ProjectionSyntax, RemoveViaJoinSyntax, RemoveWithSyntax,
} from './Projections';
import type { QueryComputedFieldSyntax, QueryParameterSyntax, QueryRowFilterSyntax, QuerySyntax } from './Queries';
import type { QueryToneCaseSyntax, QueryToneSyntax } from './QueryTones';

/** Walks captured data and the views and graphs built from events. */
export abstract class ReadSideSyntaxWalker extends ExecutionSyntaxWalker {
    visitReadModel(syntax: ReadModelSyntax): void {
        this.visitNode(syntax);
        if (syntax.stream != null) this.visitCommandStream(syntax.stream);
        syntax.streamCandidates?.forEach(candidate => this.visitCommandStream(candidate));
        syntax.properties.forEach(node => this.visitProperty(node));
    }

    visitGraph(syntax: GraphSyntax): void {
        this.visitNode(syntax);
        syntax.nodes.forEach(node => { this.visitNode(node); node.properties.forEach(property => this.visitProperty(property)); });
        syntax.edges.forEach(edge => { this.visitNode(edge); edge.properties.forEach(property => this.visitProperty(property)); });
    }

    visitGraphQuery(syntax: GraphQuerySyntax): void {
        this.visitNode(syntax);
        this.visitTypeRef(syntax.returnType);
        if (syntax.by !== null) this.visitQueryParameter(syntax.by);
        syntax.filters.forEach(filter => this.visitQueryParameter(filter));
        if (syntax.authorize !== null) this.visitAuthorize(syntax.authorize);
        for (const match of syntax.matches) this.walkGraphMatch(match);
        for (const condition of syntax.conditions) {
            this.visitNode(condition);
            this.visitExpression(condition.value);
        }
        syntax.returns.forEach(node => this.visitNode(node));
        for (const collect of syntax.collects ?? []) this.walkGraphCollect(collect);
    }

    private walkGraphMatch(syntax: GraphQuerySyntax['matches'][number]): void {
        this.visitNode(syntax);
        this.visitNode(syntax.start);
        for (const hop of syntax.hops) {
            this.visitNode(hop);
            this.visitNode(hop.node);
        }
    }

    private walkGraphCollect(syntax: NonNullable<GraphQuerySyntax['collects']>[number]): void {
        this.visitNode(syntax);
        this.visitNode(syntax.hop);
        this.visitNode(syntax.hop.node);
        syntax.returns.forEach(node => this.visitNode(node));
    }

    visitGraphProjection(syntax: GraphProjectionSyntax): void {
        this.visitNode(syntax);
        syntax.blocks.forEach(block => this.visitGraphBlock(block));
    }

    visitGraphBlock(syntax: GraphNodeBlockSyntax | GraphEdgeBlockSyntax | GraphHandlerSyntax): void {
        this.visitNode(syntax);
        switch (syntax.kind) {
            case 'GraphNodeBlockSyntax':
            case 'GraphEdgeBlockSyntax':
                syntax.blocks.forEach(handler => this.visitGraphBlock(handler));
                break;
            case 'GraphFromSyntax':
                this.walkGraphEndpoints(syntax);
                syntax.mappings.forEach(node => this.visitMapping(node));
                break;
            case 'GraphRemoveSyntax':
                this.walkGraphEndpoints(syntax);
                break;
            case 'EverySyntax':
                syntax.mappings.forEach(node => this.visitMapping(node));
                break;
        }
    }

    private walkGraphEndpoints(syntax: Extract<GraphHandlerSyntax, { kind: 'GraphFromSyntax' | 'GraphRemoveSyntax' }>): void {
        [syntax.key, syntax.source, syntax.target, syntax.identity].forEach(expression => { if (expression != null) this.visitExpression(expression); });
    }

    visitConstraint(syntax: ConstraintSyntax): void {
        this.visitNode(syntax);
        if (syntax.kind === 'FileConstraintSyntax') this.visitNode(syntax.file);
        syntax.additionalRules.forEach(node => this.visitConstraint(node));
    }

    visitQuery(syntax: QuerySyntax): void {
        this.visitNode(syntax);
        syntax.available?.forEach(node => this.visitAvailable(node));
        this.visitTypeRef(syntax.returnType);
        this.walkQueryParameters(syntax);
        if (syntax.calendar != null) this.visitCommandCalendar(syntax.calendar);
        if (syntax.authorize !== null) this.visitAuthorize(syntax.authorize);
        syntax.tones?.forEach(tone => this.visitQueryTone(tone));
        syntax.computedFields?.forEach(field => this.visitQueryComputedField(field));
        if (syntax.narrow !== undefined) this.visitNode(syntax.narrow);
    }

    private walkQueryParameters(syntax: QuerySyntax): void {
        if (syntax.by !== null) this.visitQueryParameter(syntax.by);
        syntax.byParts?.forEach(part => this.visitQueryParameter(part));
        syntax.filters.forEach(node => this.visitQueryParameter(node));
        syntax.rowFilters?.forEach(filter => this.visitQueryRowFilter(filter));
    }

    visitQueryRowFilter(syntax: QueryRowFilterSyntax): void {
        this.visitNode(syntax);
        this.visitCondition(syntax.condition);
    }

    visitQueryComputedField(syntax: QueryComputedFieldSyntax): void {
        this.visitNode(syntax);
    }

    visitQueryTone(syntax: QueryToneSyntax): void {
        this.visitNode(syntax);
        syntax.cases.forEach(toneCase => this.visitQueryToneCase(toneCase));
        if (syntax.otherwise !== null) this.visitQueryToneCase(syntax.otherwise);
    }

    visitQueryToneCase(syntax: QueryToneCaseSyntax): void {
        this.visitNode(syntax);
        if (syntax.condition !== null) this.visitCondition(syntax.condition);
    }

    visitQueryParameter(syntax: QueryParameterSyntax): void {
        this.visitNode(syntax);
        this.visitTypeRef(syntax.type);
        if (syntax.source != null) this.visitExpression(syntax.source);
        if (syntax.matching != null) this.visitCondition(syntax.matching);
    }

    visitKey(syntax: KeySyntax): void {
        this.visitNode(syntax);
        if (syntax.kind === 'ExpressionKeySyntax') this.visitExpression(syntax.expression);
        else syntax.parts.forEach(part => { this.visitNode(part); this.visitExpression(part.expression); });
    }

    visitProjection(syntax: ProjectionSyntax): void {
        this.visitNode(syntax);
        if (syntax.key != null) this.visitKey(syntax.key);
        syntax.blocks.forEach(node => this.visitProjectionBlock(node));
    }

    visitProjectionBlock(syntax: ProjectionBlockSyntax): void {
        this.visitNode(syntax);
        switch (syntax.kind) {
            case 'FromSyntax': this.walkProjectionSource(syntax); break;
            case 'EverySyntax':
            case 'AllSyntax': syntax.mappings.forEach(node => this.visitMapping(node)); break;
            case 'JoinSyntax': syntax.events.forEach(node => this.visitJoinEvent(node)); break;
            case 'ProjectionVariantSyntax':
                syntax.entersOn.forEach(node => this.walkProjectionEvent(node));
                syntax.blocks.forEach(node => this.visitProjectionBlock(node));
                break;
            case 'ChildrenSyntax': this.walkProjectionChildren(syntax); break;
            case 'NestedSyntax': syntax.blocks.forEach(node => this.visitProjectionBlock(node)); break;
            case 'RemoveWithSyntax':
            case 'RemoveViaJoinSyntax': this.walkProjectionRemoval(syntax); break;
        }
    }

    private walkProjectionSource(syntax: FromSyntax): void {
        syntax.events.forEach(node => this.walkProjectionEvent(node));
        if (syntax.key != null) this.visitKey(syntax.key);
        if (syntax.parentKey != null) this.visitExpression(syntax.parentKey);
        syntax.mappings.forEach(node => this.visitMapping(node));
    }

    private walkProjectionEvent(syntax: EventSpecSyntax | ProjectionEntersOnSyntax): void {
        this.visitNode(syntax);
        if (syntax.key != null) this.visitExpression(syntax.key);
    }

    private walkProjectionChildren(syntax: ChildrenSyntax): void {
        if (syntax.identifiedBy !== undefined) this.visitExpression(syntax.identifiedBy);
        if (syntax.ordering != null) this.visitNode(syntax.ordering);
        syntax.blocks.forEach(node => this.visitProjectionBlock(node));
    }

    private walkProjectionRemoval(syntax: RemoveWithSyntax | RemoveViaJoinSyntax): void {
        if (syntax.kind === 'RemoveWithSyntax') {
            if (syntax.partsKey != null) this.visitKey(syntax.partsKey);
            if (syntax.parentKey != null) this.visitExpression(syntax.parentKey);
        }
        if (syntax.key != null) this.visitExpression(syntax.key);
    }

    visitJoinEvent(syntax: JoinEventSyntax): void {
        this.visitNode(syntax);
        syntax.mappings.forEach(node => this.visitMapping(node));
    }

    visitMapping(syntax: MappingSyntax): void {
        this.visitNode(syntax);
        if (syntax.source !== undefined) this.visitExpression(syntax.source);
        if (syntax.value !== undefined) this.visitExpression(syntax.value);
    }

    visitCapture(syntax: CaptureSyntax): void {
        this.visitNode(syntax);
        if (syntax.source !== null) this.visitCaptureSource(syntax.source);
        syntax.map?.forEach(node => this.visitCaptureMap(node));
        syntax.appends.forEach(node => this.visitCaptureAppend(node));
        syntax.children.forEach(node => this.visitCaptureChildren(node));
        syntax.nested.forEach(node => this.visitCaptureNested(node));
    }

    visitCaptureSource(syntax: CaptureSourceSyntax): void {
        this.visitNode(syntax);
        syntax.settings.forEach(node => this.visitCaptureSourceSetting(node));
    }

    visitCaptureSourceSetting(syntax: CaptureSourceSettingSyntax): void {
        this.visitNode(syntax);
    }

    visitCaptureMap(syntax: CaptureMapOperationSyntax): void {
        this.visitNode(syntax);
        this.visitExpression(syntax.source);
        if (syntax.kind === 'CaptureMapEntrySyntax') syntax.translations.forEach(node => this.visitNode(node));
    }

    visitCaptureAppend(syntax: CaptureAppendSyntax): void {
        this.visitNode(syntax);
        if (syntax.when != null) this.visitNode(syntax.when);
        syntax.mappings?.forEach(node => this.visitPropertyMapping(node));
        syntax.tags?.forEach(node => this.visitTag(node));
    }

    visitCaptureChildren(syntax: CaptureChildrenSyntax): void {
        this.visitNode(syntax);
        syntax.map?.forEach(node => this.visitCaptureMap(node));
        syntax.appends.forEach(node => this.visitCaptureAppend(node));
    }

    visitCaptureNested(syntax: CaptureNestedSyntax): void {
        this.visitNode(syntax);
        syntax.map?.forEach(node => this.visitCaptureMap(node));
        syntax.appends.forEach(node => this.visitCaptureAppend(node));
    }
}
