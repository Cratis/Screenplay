// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class OperationParser
{
    internal static OperationPhaseSyntax ParsePhase(ParserContext context, SourceLine header)
    {
        string? description = null;
        var source = new ImplementationSource(context);
        var invocations = new List<InvokesSyntax>();
        var locations = new Dictionary<string, SourceLocation>();
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            switch (LineText.FirstWord(line.Content))
            {
                case "invokes":
                    ReadPhaseInvocation(context, line, invocations);
                    break;
                case "description":
                    description = DescriptionParser.Parse(context, line, description, $"Operation phase '{header.Content}'", out _);
                    locations.TryAdd("description", line.Location);
                    break;
                case "implementation":
                    source.ReadWrapper(line, "A phase");
                    break;
                default:
                    ReadPhasePayload(context, line, source);
                    break;
            }
        }

        return new(description, source.File, source.Code, source.Wrapper, header.Location) { DirectiveLocations = locations, Invocations = invocations };
    }

    static void ReadPhaseInvocation(ParserContext context, SourceLine line, List<InvokesSyntax> invocations)
    {
        if (ReactionParser.ParseInvokes(context, line, allowBranches: false) is { } invoked) invocations.Add(invoked);
    }

    static void ReadPhasePayload(ParserContext context, SourceLine line, ImplementationSource source)
    {
        if (source.TryReadDirect(line, "A phase", FileReferenceParser.IsDirective(line))) return;
        context.Error(DiagnosticCodes.InvalidOperationDeclaration, "A phase accepts description, invokes, file, a tagged fence or implementation.", line.Location);
        context.SkipBlock(line.Indent);
    }
}
