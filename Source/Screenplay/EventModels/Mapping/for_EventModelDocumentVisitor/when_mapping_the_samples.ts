// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, relative, resolve } from 'node:path';
import { describe, beforeAll, expect, it } from 'vitest';
import { compileApplication, eventDeclarations, type ApplicationSyntax, type FeatureSyntax, type SliceSyntax } from '@cratis/screenplay-compiler';
import { EventModelDocument, FeatureDocument, SliceDocument, SliceType } from '../../Document/EventModelDocument';
import { userActor } from '../../Prototypes/toUserExperience';
import { toEventModelDocument } from '../EventModelDocumentVisitor';
import { problems_the_board_finds_in } from './given/the_board_schema';

// The samples at the root of the repository - each folder one application, composed by its imports.
const samples = resolve(__dirname, '../../../../../Samples');

function playFiles(folder: string): string[] {
    return readdirSync(folder).flatMap(entry => {
        const path = join(folder, entry);
        return statSync(path).isDirectory() ? playFiles(path) : path.endsWith('.play') ? [path] : [];
    });
}

function slicesOf(document: EventModelDocument): SliceDocument[] {
    const slices = (features: FeatureDocument[]): SliceDocument[] => features.flatMap(feature => [...feature.slices, ...slices(feature.subFeatures)]);
    return document.collections.flatMap(collection => collection.modules).flatMap(module => slices(module.features));
}

describe('when mapping the samples', () => {
    const documents = new Map<string, EventModelDocument>();
    const applications = new Map<string, ApplicationSyntax>();
    let problems: string[];

    beforeAll(() => {
        for (const sample of readdirSync(samples).filter(entry => statSync(join(samples, entry)).isDirectory())) {
            const folder = join(samples, sample);
            const files = new Map(playFiles(folder).map(file => [relative(folder, file).split('\\').join('/'), readFileSync(file, 'utf8')]));
            const application = compileApplication(files).value!;
            applications.set(sample, application);
            documents.set(sample, toEventModelDocument(application, sample));
        }
        problems = [...documents].flatMap(([sample, document]) => problems_the_board_finds_in(document).map(problem => `${sample}: ${problem}`));
    });

    it('should find the samples', () => documents.size.should.be.greaterThan(3));
    it('should map every sample into a document the board can read', () => problems.should.deep.equal([]));

    it('should show the payment consumed by the update-only invoice-balance projection', () => {
        const slices = slicesOf(documents.get('Invoicing')!);
        const payment = slices.flatMap(slice => slice.events).find(event => event.name === 'PaymentRecorded' && !event.sourceEventId)!;
        const consumed = slices.find(slice => slice.name === 'InvoiceBalances')!.events.find(event => event.name === 'PaymentRecorded')!;
        consumed.sourceEventId!.should.equal(payment.id);
    });

    it('should show the organization graph and link the events that update or remove its nodes and edges', () => {
        const slices = slicesOf(documents.get('Organization')!);
        const chart = slices.find(slice => slice.name === 'OrganizationChart')!;
        const produced = new Map(slices.flatMap(slice => slice.events.filter(event => !event.sourceEventId).map(event => [event.name, event.id] as const)));
        chart.readModel!.name.should.equal('Organization');
        chart.events.map(event => [event.name, event.sourceEventId ?? null]).should.deep.equal(
            ['PersonRegistered', 'PersonRemoved', 'GroupCreated', 'MemberAdded', 'MemberRemoved', 'GroupNested', 'RoleAssigned', 'RoleRevoked']
                .map(name => [name, produced.get(name)]),
        );
    });

    it('should show the organization graph queries and their parameters', () => {
        const views = slicesOf(documents.get('Organization')!).find(slice => slice.name === 'OrganizationViews')!;
        views.readModel!.name.should.equal('PersonWithGroups');
        views.queries!.map(query => [query.name, query.parameters.map(parameter => parameter.name)]).should.deep.equal([
            ['PeopleWithGroups', ['groupId']], ['GroupsWithMembers', []], ['GroupsWithParent', []], ['RolesOf', ['personId']],
        ]);
    });

    it('should show a specification’s starting graph and expected graph changes', () => {
        const chart = slicesOf(documents.get('Organization')!).find(slice => slice.name === 'OrganizationChart')!;
        const removal = chart.specifications.find(specification => specification.whenEvent?.name === 'PersonRemoved')!;
        removal.name.should.contain('given graph Organization (has node Person');
        removal.name.should.contain('has edge MEMBER_OF');
        removal.name.should.contain('then graph Organization (no node Person');
    });

    it('should retain every authored module and feature description', () => {
        const descriptionOf = (node: { description?: string | null }) => node.description?.trim() ? node.description : undefined;
        const checkFeatures = (features: readonly FeatureSyntax[], mapped: FeatureDocument[], path: string[]): void => {
            for (const feature of features) {
                const document = mapped.find(candidate => candidate.name === feature.name)!;
                const at = [...path, feature.name];
                ({ path: at, description: document.description }).should.deep.equal({ path: at, description: descriptionOf(feature) });
                checkFeatures(feature.features, document.subFeatures, at);
            }
        };
        for (const [sample, application] of applications) {
            const modules = documents.get(sample)!.collections.flatMap(collection => collection.modules);
            for (const module of application.modules) {
                const document = modules.find(candidate => candidate.name === module.name)!;
                const path = [sample, module.name];
                ({ path, description: document.description }).should.deep.equal({ path, description: descriptionOf(module) });
                checkFeatures(module.features, document.features, path);
            }
        }
    });

    // Every description and documentation the author wrote on a construct the board has a field for reaches the document,
    // matched by name within its slice. The counts keep the walk from passing without matching anything.
    it('should carry every authored prose on supported constructs into the document', () => {
        type Prose = { description?: string; documentation?: string };
        const proseOf = (node: { description?: string | null; documentation?: string | null } | undefined) =>
            ({ description: node?.description?.trim() ? node.description : undefined, documentation: node?.documentation?.trim() ? node.documentation : undefined });
        const found: { path: string[]; kind: string; name: string; description?: string; documentation?: string }[] = [];
        const expected: typeof found = [];
        const record = (path: string[], kind: string, name: string, authored: Prose, mapped: Prose) => {
            expected.push({ path, kind, name, ...authored });
            found.push({ path, kind, name, ...mapped });
        };
        const checkFeatures = (features: readonly FeatureSyntax[], mapped: FeatureDocument[], path: string[]): void => {
            for (const feature of features) {
                const document = mapped.find(candidate => candidate.name === feature.name)!;
                const at = [...path, feature.name];
                for (const slice of feature.slices) {
                    const target = document.slices.find(candidate => candidate.name === slice.name)!;
                    const where = [...at, slice.name];
                    // The slice description is joined with reducer lines, so only its start is the authored text.
                    if (slice.description?.trim()) record(where, 'slice description', slice.name, { description: slice.description }, { description: target.description.startsWith(slice.description) ? slice.description : target.description });
                    record(where, 'slice documentation', slice.name, { documentation: proseOf(slice).documentation }, { documentation: target.documentation });
                    // The board only shows the first authored command, and only outside a state view.
                    const primaryCommand = slice.type === 'StateView' ? undefined : slice.commands[0];
                    if (primaryCommand?.description?.trim() || primaryCommand?.documentation?.trim()) {
                        expect(target.command?.name, `${where.join('.')}: primary command`).toBe(primaryCommand.name);
                        record(where, 'command', primaryCommand.name, proseOf(primaryCommand), proseOf(target.command));
                    }
                    for (const event of eventDeclarations(slice).filter(candidate => candidate.description?.trim() || candidate.documentation?.trim())) {
                        const item = target.events.find(candidate => candidate.name === event.name);
                        expect(item, `${where.join('.')}: event ${event.name}`).toBeDefined();
                        record(where, 'event', event.name, proseOf(event), proseOf(item));
                    }
                    for (const readModel of slice.type === 'StateView' ? slice.readModels : []) {
                        record(where, 'read model', readModel.name, proseOf(readModel), proseOf([target.readModel, ...target.additionalReadModels ?? []].find(candidate => candidate?.name === readModel.name)));
                    }
                    if (target.automationTrigger !== undefined && slice.reactions.length > 0) {
                        for (const { description } of slice.reactions.flatMap(reaction => [reaction, ...reaction.triggers]).filter(candidate => candidate.description?.trim())) {
                            record(where, 'reaction', slice.name, { description: description! }, { description: target.automationTrigger.description.includes(description!) ? description! : undefined });
                        }
                    }
                    for (const query of [...slice.queries, ...slice.graphQueries ?? []]) record(where, 'query', query.name, { description: proseOf(query).description }, { description: target.queries.find(candidate => candidate.name === query.name)?.description });
                    // The board retitles a specification (humanized, with off-card details, one per table case), so each
                    // authored description is looked for among the mapped ones of its slice.
                    for (const specification of slice.specifications.filter(candidate => candidate.description?.trim())) {
                        const mapped = target.specifications.find(candidate => candidate.description === specification.description);
                        record(where, 'specification', specification.name, { description: specification.description! }, { description: mapped?.description });
                    }
                }
                checkFeatures(feature.features, document.subFeatures, at);
            }
        };
        for (const [sample, application] of applications) {
            const modules = documents.get(sample)!.collections.flatMap(collection => collection.modules);
            for (const module of application.modules) {
                checkFeatures(module.features, modules.find(candidate => candidate.name === module.name)!.features, [sample, module.name]);
            }
        }
        found.should.deep.equal(expected);
        for (const kind of ['command', 'event', 'read model', 'specification']) found.filter(entry => entry.kind === kind).length.should.be.greaterThan(0);
    });

    // A screen is drawn in the row of every persona allowed to use it; the samples gate every screen so that
    // one is, and none falls to the generic user.
    it('should draw every screen for a persona', () =>
        [...documents].flatMap(([sample, document]) => slicesOf(document)
            .filter(slice => slice.actors.some(actor => actor.id === userActor.id))
            .map(slice => `${sample}: ${slice.name}`)).should.deep.equal([]));

    // A state change needs a UI issuer (an action on a screen its persona already works in), held by the input-surface
    // completeness check (PLAY0533), not a screen of its own. A state view something watches - one with an observable
    // query - keeps its screen; a view only protected reads use is state, not a screen. Mirrors the C# sample harness.
    it('should give every watched state view slice a screen', () => {
        const slices = (features: readonly FeatureSyntax[]): SliceSyntax[] => features.flatMap(feature => [...feature.slices, ...slices(feature.features)]);
        return [...applications].flatMap(([sample, application]) => application.modules.flatMap(module => slices(module.features))
            .filter(slice => slice.type === 'StateView' && slice.queries.some(query => query.isObservable) && slice.screens.length === 0)
            .map(slice => `${sample}: ${slice.name}`)).should.deep.equal([]);
    });

    // Only a read of state no event builds may be specified without an action - 'then query' runs the query itself.
    it('should show what sets off every specification outside a state view', () =>
        [...documents].flatMap(([sample, document]) => slicesOf(document)
            .filter(slice => slice.sliceType !== SliceType.stateView)
            .flatMap(slice => slice.specifications.filter(specification => specification.when === undefined && specification.whenEvent === undefined).map(specification => `${sample}: ${slice.name}.${specification.name}`)))
            .should.deep.equal([]));
});
