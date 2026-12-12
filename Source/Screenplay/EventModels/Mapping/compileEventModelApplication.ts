// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { ApplicationCompilation, compileApplication, discoverImports, normalizePlayPath, PlayFileSource } from '@cratis/screenplay-compiler';

// Always compile every folder document in the original path order. The compiler's ordering-root helper
// supplies presentation ranks only. A board with application.play does not search for another root.
export function compileEventModelApplication(files: readonly PlayFileSource[], orderingRoot?: string): ApplicationCompilation {
    const documents = new Map(files.map(file => [normalizePlayPath(file.path), file.source]));
    return compileApplication(documents, undefined, undefined, eventModelPresentationRoot(documents, orderingRoot));
}

// The presentation root the board compiles a folder with: the ordering root when it imports anything, no
// presentation order when it imports nothing, and the compiler's own choice when there is no root. Callers
// that hold the documents already pass this to compileApplication to compile exactly what the board draws.
export function eventModelPresentationRoot(documents: ReadonlyMap<string, string>, orderingRoot?: string): string | null | undefined {
    const root = orderingRoot ?? (documents.has('application.play') ? 'application.play' : undefined);
    return root !== undefined && discoverImports(documents.get(root) ?? '', root).length === 0 ? null : root;
}
