// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { nameSuggestionSuffix } from '../Diagnostics/NameSuggestions';
import { CaptureSyntax } from '../Syntax/Captures';
import { CommandSyntax } from '../Syntax/Commands';
import { ConstraintSyntax } from '../Syntax/Constraints';
import { EventSyntax, ReadModelSyntax } from '../Syntax/Declarations';
import { ProjectionSyntax } from '../Syntax/Projections';
import { QuerySyntax } from '../Syntax/Queries';
import { ReactionSyntax } from '../Syntax/Reactions';
import { ScreenSyntax } from '../Syntax/Screens';
import { SpecificationExampleSyntax, SpecificationSyntax } from '../Syntax/Specifications';
import { SlicePlacementSyntax, SliceSyntax, SliceType, sliceTypes } from '../Syntax/Structure';
import { parseSlicePlacement } from './SlicePlacementParser';
import { pattern } from '../Text/patterns';
import { TranslationDirection } from '../Syntax/TranslationDirection';
import { parseCapture } from './CaptureParser';
import { parseCommand } from './CommandParser';
import { dependencySources, ReducerSyntax } from '../Syntax/DependencySources';
import { captureReducer } from './DependencySourceParser';
import { parseConstraint } from './ConstraintParser';
import { parseEvent, parseReadModel } from './DeclarationParsers';
import { parseDescription } from './DescriptionParser';
import { PurposeReferenceSyntax } from '../Syntax/Purposes';
import { parseProvide } from './ProvideParser';
import { AvailableSyntax } from '../Syntax/Availability';
import { addAvailabilityGate } from './AvailabilityParser';
import { ProvideSyntax } from '../Syntax/ProvideSyntax';
import { parsePurposeReference } from './PurposeParser';
import { parseDocumentation } from './DocumentationParser';
import { isFileDirective } from './FileReferences';
import { firstWord } from './LineText';

import { ParserContext } from './ParserContext';
import { parseOperation } from './OperationParser';
import { OperationSyntax } from '../Syntax/Operations';
import { parseGraph } from './GraphParser';
import { isGraphQueryHeader, parseGraphQuery } from './GraphQueryParser';
import { isGraphProjectionHeader, parseGraphProjection } from './GraphProjectionParser';
import { parseProjection, pushMapping } from './ProjectionParser';
import { GraphProjectionSyntax, GraphQuerySyntax, GraphSyntax } from '../Syntax/Graphs';
import { parseQuery } from './QueryParser';
import { parseReaction } from './ReactionParser';
import { misplacedReactionIdentity } from './ReactionIdentityParser';
import { parseScreen } from './ScreenParser';
import { isScreenAdoption, parseScreenAdoption } from './ScreenAdoptionParser';
import type { UsesScreenSyntax } from '../Syntax/Shapes';
import { parseExample } from './SpecificationExampleParser';
import { parseSpecification, rejectMisplacedScenario } from './SpecificationParser';
import { locationOf, SourceLine } from './SourceLine';

const directives = [
    'description', 'documentation', 'file', 'purpose', 'available', 'provide', 'shows', 'operation', 'direction', 'public', 'event', 'command',
    'query', 'projection', 'graph', 'capture', 'reaction', 'screen', 'uses', 'template', 'constraint', 'example', 'specification', 'readmodel', 'reducer',
];

const header = pattern('^slice\\s+([A-Za-z]\\w*)\\s+([A-Za-z_]\\w*)$');

// Slice members the C# compiler knows that this compiler does not model yet. They are skipped whole rather
// than reported - the C# compiler and the editor diagnostics remain the authority on whether they are valid.
const opaqueMembers = new Set(['reducer']);

export function parseSlice(context: ParserContext, line: SourceLine): SliceSyntax {
    const match = header.exec(line.content);
    let type: SliceType = 'StateChange';
    let name = '';
    if (match === null) {
        context.error(DiagnosticCodes.InvalidSliceDeclaration, `Invalid slice declaration '${line.content}' - expected 'slice <Type> <Name>'`, locationOf(line));
    } else {
        name = match[2];
        if ((sliceTypes as readonly string[]).includes(match[1])) {
            type = match[1] as SliceType;
        } else {
            context.error(DiagnosticCodes.UnknownSliceType, `Unknown slice type '${match[1]}' - expected StateChange, StateView, Automation or Translate`, locationOf(line));
        }
    }
    const previous = context.scope;
    context.scope = [...previous, name];
    let direction: TranslationDirection | null = null;
    let hasDirection = false;
    let description: string | null = null;
    let documentation: string | null = null;
    const events: EventSyntax[] = [];
    const operations: OperationSyntax[] = [];
    const commands: CommandSyntax[] = [];
    const queries: QuerySyntax[] = [];
    const projections: ProjectionSyntax[] = [];
    const reactions: ReactionSyntax[] = [];
    const captures: CaptureSyntax[] = [];
    const constraints: ConstraintSyntax[] = [];
    const specifications: SpecificationSyntax[] = [];
    const examples: SpecificationExampleSyntax[] = [];
    const purposes: PurposeReferenceSyntax[] = [];
    const provides: ProvideSyntax[] = [];
    const available: AvailableSyntax[] = [];
    const placements: SlicePlacementSyntax[] = [];
    const readModels: ReadModelSyntax[] = [];
    const graphs: GraphSyntax[] = [];
    const graphProjections: GraphProjectionSyntax[] = [];
    const graphQueries: GraphQuerySyntax[] = [];
    const screens: ScreenSyntax[] = [];
    const usedScreens: UsesScreenSyntax[] = [];
    const reducers: ReducerSyntax[] = [];
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        if (isFileDirective(child)) {
            continue;
        }
        const metadataWord = child.content.split(/[ \t]/, 1)[0];
        const keyword = metadataWord === 'public' || metadataWord === 'direction' ? metadataWord : firstWord(child.content);
        if (keyword === 'description') {
            description = parseDescription(context, child, description, `Slice '${name}'`);
        } else if (keyword === 'documentation') {
            documentation = parseDocumentation(context, child, documentation, `Slice '${name}'`);
        } else if (keyword === 'purpose') {
            parsePurposeReference(context, child, purposes);
        } else if (keyword === 'available') {
            addAvailabilityGate(context, child, available);
        } else if (keyword === 'provide') {
            parseProvide(context, child, provides);
        } else if (keyword === 'shows') {
            const placement = parseSlicePlacement(context, child);
            if (placement !== undefined) placements.push(placement);
        } else if (keyword === 'operation') {
            operations.push(parseOperation(context, child).operation);
        } else if (keyword === 'direction') {
            const directionMatch = /^direction\s+(inbound|outbound)$/.exec(child.content);
            if (hasDirection || type !== 'Translate' || directionMatch === null) {
                context.error(DiagnosticCodes.InvalidSliceDeclaration, 'Declare direction inbound or direction outbound once, inside a Translate slice only', locationOf(child));
            } else {
                direction = directionMatch[1] === 'inbound' ? TranslationDirection.Inbound : TranslationDirection.Outbound;
            }
            hasDirection = true;
        } else if (keyword === 'event' || keyword === 'public') {
            events.push(parseEvent(context, child));
        } else if (keyword === 'command') {
            commands.push(parseCommand(context, child));
        } else if (keyword === 'query') {
            if (isGraphQueryHeader(child.content)) graphQueries.push(parseGraphQuery(context, child));
            else queries.push(parseQuery(context, child));
        } else if (keyword === 'projection') {
            if (isGraphProjectionHeader(child.content)) graphProjections.push(parseGraphProjection(context, child, pushMapping));
            else projections.push(parseProjection(context, child));
        } else if (keyword === 'graph') {
            graphs.push(parseGraph(context, child));
        } else if (keyword === 'capture') {
            captures.push(parseCapture(context, child));
        } else if (keyword === 'scenario' || keyword === 'step') {
            rejectMisplacedScenario(context, child);
        } else if (keyword === 'runs') {
            misplacedReactionIdentity(context, child);
        } else if (keyword === 'reaction') {
            reactions.push(parseReaction(context, child));
        } else if (keyword === 'constraint') {
            constraints.push(parseConstraint(context, child));
        } else if (keyword === 'example') {
            examples.push(parseExample(context, child));
        } else if (keyword === 'specification') {
            specifications.push(parseSpecification(context, child));
        } else if (keyword === 'readmodel') {
            readModels.push(parseReadModel(context, child));
        } else if (keyword === 'screen') {
            screens.push(parseScreen(context, child));
        } else if (keyword === 'uses' && isScreenAdoption(child.content)) {
            usedScreens.push(parseScreenAdoption(context, child));
        } else if (opaqueMembers.has(keyword)) {
            reducers.push(captureReducer(context, child));
            context.skipOpaqueBlock(child.indent);
        } else {
            context.warning(DiagnosticCodes.UnknownSliceDirective, `Unknown construct '${keyword}' in slice '${name}' - expected ${directives.join(', ')}${nameSuggestionSuffix(keyword, directives)}`, locationOf(child));
            context.skipBlock(child.indent);
        }
    }
    context.scope = previous;
    const syntax: SliceSyntax = {
        kind: 'SliceSyntax', type, name, direction, description, documentation, examples, purposes, ...(provides.length > 0 ? { provides } : {}), ...(available.length > 0 ? { available } : {}), ...(placements.length > 0 ? { placements } : {}), ...(usedScreens.length > 0 ? { usedScreens } : {}), events, operations, commands, queries, projections, captures, reactions, constraints, specifications, readModels, ...(graphs.length > 0 ? { graphs } : {}), ...(graphProjections.length > 0 ? { graphProjections } : {}), ...(graphQueries.length > 0 ? { graphQueries } : {}), screens,
        location: locationOf(line),
    };
    dependencySources.set(syntax, { reducers });
    return syntax;
}
