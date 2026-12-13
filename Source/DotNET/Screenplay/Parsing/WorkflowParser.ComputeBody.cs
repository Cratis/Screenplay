// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class WorkflowParser
{
    sealed class ComputeBody(List<PropertySyntax> returns)
    {
        bool _returnsSeen;

        internal FileReferenceSyntax? File { get; private set; }

        internal CodeBlockSyntax? Code { get; private set; }

        internal bool TryParse(ParserContext context, SourceLine header, SourceLine line)
        {
            if (line.Content == "returns")
            {
                if (_returnsSeen) context.Error(DiagnosticCodes.InvalidComputeDeclaration, $"Compute '{header.Content}' repeats 'returns'.", line.Location);
                _returnsSeen = true;
                OperationParser.ParseAbilityReturns(context, line, header.Content, returns);
                return true;
            }

            if (!FileReferenceParser.IsDirective(line) && !line.Content.StartsWith("```", StringComparison.Ordinal)) return false;
            ParsePayload(context, line);
            return true;
        }

        void ParsePayload(ParserContext context, SourceLine line)
        {
            var parsedFile = FileReferenceParser.IsDirective(line) ? FileReferenceParser.Parse(context, line) : null;
            var parsedCode = parsedFile is null ? CodeBlockParser.Parse(context, line) : null;
            if (File is not null || Code is not null)
            {
                context.Error(DiagnosticCodes.ConflictingImplementationSources, "A compute node has at most one file or inline payload.", line.Location);
                return;
            }

            File = parsedFile;
            Code = parsedCode;
        }
    }
}
