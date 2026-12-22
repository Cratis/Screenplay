// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { ApplicationSyntax } from '../Syntax/Structure';
import type { ParserContext } from './ParserContext';

export function validatePlatform(application: ApplicationSyntax, context: ParserContext, deferImportedReferences = false): void {
    const { platform, agents, fileImports } = application;
    if (platform == null) return;
    if (platform.preset === 'StandardOAuth') {
        context.error(DiagnosticCodes.UnsupportedPlatformPreset, "'platform standard-oauth' is not supported until OAuth agent tokens ship; use 'platform standard'.", platform.location);
        return;
    }

    // Only an absent agents block can be supplied by another file. Its tokens cannot be split out.
    if (agents == null && deferImportedReferences && (fileImports?.length ?? 0) > 0) return;
    if (agents?.tokens?.syntaxKind !== 'Personal') {
        context.error(DiagnosticCodes.PlatformRequiresPersonalAgentTokens, "'platform standard' requires an explicit agents block with 'tokens personal'; the preset never adds agent exposure.", platform.location);
    }
}
