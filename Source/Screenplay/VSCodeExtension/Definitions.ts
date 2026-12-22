// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as vscode from 'vscode';
import { reactionReferenceAt, eventSourceIdentifier, eventSourceReferenceAt, analyzeOperations, fenceMap, languageId, operationReferenceAt, propertyChoiceReferenceAt, scanDocument, withoutComment } from '@cratis/screenplay-language';
import { ApplicationIndex } from './ApplicationIndex';
import { documentHeaders } from './DocumentHeaders';

export function registerDefinitions(context: vscode.ExtensionContext, index: ApplicationIndex): void {
    context.subscriptions.push(vscode.languages.registerDefinitionProvider(languageId, {
        provideDefinition(document, position) {
            const range = document.getWordRangeAtPosition(position);
            if (range === undefined) return [];
            const name = document.getText(range);
            const file = index.fileOf(document.uri);
            const lines = document.getText().split(/\r?\n/);
            if (fenceMap(lines)[position.line] || range.end.character > withoutComment(lines[position.line]).length) return [];
            const symbols = file?.application.symbolsExcept(file.path);
            const reaction = reactionReferenceAt(lines, position.line, range.start.character + 1, range.end.character + 1, symbols);
            const sourceReference = eventSourceReferenceAt(lines, position.line, range.start.character + 1, range.end.character + 1, symbols);
            const choice = propertyChoiceReferenceAt(lines, position.line, { startColumn: range.start.character + 1, endColumn: range.end.character + 1 }, symbols);
            if (choice || reaction || sourceReference) {
                const target = choice ? choice.target : reaction ? reaction.target : sourceReference?.target;
                if (!target) return [];
                const path = target.location.path;
                const source = path === (file?.path ?? 'current.play') ? document.getText() : symbols?.authoringDocuments?.find(document => document.path === path)?.source;
                const location = choice || reaction ? target.location : source && eventSourceIdentifier(target.location, target.name, source);
                const uri = path === (file?.path ?? 'current.play') ? document.uri : file && path ? vscode.Uri.joinPath(file.root, path) : undefined;
                return uri && location ? [new vscode.Location(uri, new vscode.Range(location.line - 1, location.column - 1, location.line - 1, location.column - 1 + target.name.length))] : [];
            }
            const operations = analyzeOperations(lines, symbols);
            const reference = operationReferenceAt(operations, lines, position.line, range.start.character + 1, range.end.character + 1);
            const use = operations.declarations.find(operation => operation.usesLocation?.path === (file?.path ?? 'current.play') &&
                operation.usesLocation.line === position.line + 1 && operation.uses === name &&
                operation.usesLocation.column === range.start.character + 1 && range.end.character - range.start.character === operation.uses.length);
            const target = reference?.declaration?.location ?? (use && operations.systems.filter(system => system.name === use.uses).length === 1 ? operations.systems.find(system => system.name === use.uses)?.location : undefined);
            if ((reference && reference.kind !== 'event') || use) {
                if (!target) return [];
                const uri = target.path === 'current.play' || target.path === file?.path ? document.uri : file && target.path ? vscode.Uri.joinPath(file.root, target.path) : undefined;
                return uri ? [new vscode.Location(uri, new vscode.Position(target.line - 1, target.column - 1))] : [];
            }
            const eventName = reference?.name.split('.').at(-1) ?? name;
            if (file !== undefined) {
                const events = index.eventDefinitions(document.uri, eventName);
                // Anything else the application declares - a concept, a policy, a command, a read model, a screen, a template, a behavior.
                return events.length > 0 ? events : index.declarations(document.uri, name);
            }
            const events = scanDocument(lines).events.filter(event => event.name === eventName)
                .map(event => new vscode.Location(document.uri, new vscode.Position(event.line, 0)));
            if (events.length > 0) return events;
            return documentHeaders(document, lines).filter(declaration => declaration.name === name)
                .map(declaration => new vscode.Location(document.uri, new vscode.Position(declaration.line, declaration.column)));
        },
    }));
}
