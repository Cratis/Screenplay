// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Languages;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Files;

public static partial class AttachmentFiles
{
    internal static ImmutableArray<FileReferenceSyntax> References(ImmutableArray<SemanticSourceDocument> documents, IScreenplayLanguageRegistry languages)
    {
        // Each document that is a whole document on its own contributes its references, as always.
        var references = new ImplementationReferences();
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var document in documents)
        {
            texts[document.DisplayPath] = document.Text;
            var parsed = new ScreenplayCompiler(languages).Parse(document.Text, document.DisplayPath);
            if (parsed.Value is not null) references.VisitApplication(parsed.Value);
        }

        // A document an import places in a module or feature is not a whole document on its own, so the
        // set is also assembled the way a folder is: imports resolved, placed files parsed where they belong.
        var (_, assembled) = PlayApplicationAssembly.Compile(new ScreenplayCompiler(languages), texts.Keys, new InMemoryPlayDocumentSource(texts));
        if (assembled.Value is not null)
        {
            var placed = new ImplementationReferences();
            placed.VisitApplication(assembled.Value);
            var known = references.Files.Select(Identify).ToHashSet(StringComparer.Ordinal);
            references.Files.AddRange(placed.Files.Where(file => !known.Contains(Identify(file))));
        }

        return [.. references.Files];
    }

    static string Identify(FileReferenceSyntax file) => $"{file.Location.Path}({file.Location.Line},{file.Location.Column}):{file.Path}";

    sealed class ImplementationReferences : ScreenplaySyntaxWalker
    {
        internal List<FileReferenceSyntax> Files { get; } = [];

        public override void VisitNode(SyntaxNode node)
        {
            var file = ImplementationFile(node);
            if (file is not null)
            {
                Files.Add(file);
            }

            switch (node)
            {
                case OnboardingLegalTermsSyntax terms:
                    Files.AddRange(terms.Documents);
                    break;
                case OnboardingEmailSyntax { File: { } email }:
                    Files.Add(email);
                    break;
            }
        }

        static FileReferenceSyntax? ImplementationFile(SyntaxNode node) => node switch
        {
            HandlerSyntax value => value.File,
            GenerationSyntax value => value.File,
            PerformerSyntax value => value.File,
            ReducerRuleSyntax value => value.File,
            ReactionTriggerSyntax value => value.File,
            _ => ValidationFile(node)
        };

        static FileReferenceSyntax? ValidationFile(SyntaxNode node) => node switch
        {
            ValidationRuleSyntax value => value.File,
            FileConstraintSyntax value => value.File,
            PolicySyntax value => value.File,
            FileValidateSyntax value => value.File,
            FileProvideSourceSyntax value => value.File,
            FileIdentitySourceSyntax value => value.File,
            _ => null
        };
    }
}
