// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class OperationParser
{
    sealed class ImplementationSource(ParserContext context)
    {
        bool _sourceSelected;

        public FileReferenceSyntax? File { get; private set; }

        public CodeBlockSyntax? Code { get; private set; }

        public ImplementationSyntax? Wrapper { get; private set; }

        public void ReadWrapper(SourceLine line, string owner)
        {
            if (_sourceSelected) context.Error(DiagnosticCodes.ConflictingImplementationSources, $"{owner} cannot mix wrapped and direct sources or repeat its wrapper.", line.Location);
            var source = ImplementationParser.ParseWrapper(context, line);
            Select(source.File, source.Code, source.Implementation);
        }

        public bool TryReadDirect(SourceLine line, string owner, bool isFileDirective)
        {
            if (!isFileDirective && !line.Content.StartsWith("```", StringComparison.Ordinal)) return false;
            if (_sourceSelected) context.Error(DiagnosticCodes.ConflictingImplementationSources, $"{owner} has at most one file or inline payload.", line.Location);
            var file = isFileDirective ? FileReferenceParser.Parse(context, line) : null;
            var code = file is null ? CodeBlockParser.Parse(context, line) : null;
            Select(file, code, null);
            if (file is not null) RejectChildren(context, line, DiagnosticCodes.InvalidImplementationBlock, "A file directive cannot have children.");
            return true;
        }

        // Consume repeat sources for recovery, but only retain the first declaration, even if it was invalid.
        void Select(FileReferenceSyntax? file, CodeBlockSyntax? code, ImplementationSyntax? wrapper)
        {
            if (_sourceSelected) return;
            File = file;
            Code = code;
            Wrapper = wrapper;
            _sourceSelected = true;
        }
    }
}
