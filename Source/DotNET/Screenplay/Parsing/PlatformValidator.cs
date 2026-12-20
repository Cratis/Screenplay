// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>Checks the declared realization profile without adding any syntax or agent exposure.</summary>
internal static class PlatformValidator
{
    public static void Validate(ApplicationSyntax application, ParserContext context, bool deferImportedReferences)
    {
        if (application.Platform is not { } platform) return;
        if (platform.Preset == PlatformPreset.StandardOAuth)
        {
            context.Error(DiagnosticCodes.UnsupportedPlatformPreset, "'platform standard-oauth' is not supported until OAuth agent tokens ship; use 'platform standard'.", platform.Location);
            return;
        }

        // Only an absent agents block can be supplied by another file. Its tokens cannot be split out.
        switch (application.Agents)
        {
            case { Tokens.Kind: AgentTokenKind.Personal }:
            case null when deferImportedReferences && application.FileImports.Any():
                return;
        }

        context.Error(DiagnosticCodes.PlatformRequiresPersonalAgentTokens, "'platform standard' requires an explicit agents block with 'tokens personal'; the preset never adds agent exposure.", platform.Location);
    }
}
