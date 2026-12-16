// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Printing;

public partial class ScreenplayPrinter
{
    void WriteIdentity(ScreenplayWriter writer, IdentitySyntax identity)
    {
        using var anchor = writer.Anchor(identity);
        writer.Line("identity");
        using (writer.Indent())
        {
            WriteDescription(writer, identity.Description, identity);
            foreach (var detail in identity.Details)
            {
                using var detailAnchor = writer.Anchor(detail);
                var name = detail.Name == "description" ? "@description" : detail.Name;
                var type = ScreenplaySyntaxText.TypeRef(detail.Type);
                switch (detail.Source)
                {
                    case ClaimIdentitySourceSyntax claim:
                        using (writer.Anchor(claim))
                        {
                            writer.FieldLine(name, $"{type} from claim {StringLiteral.Quote(claim.Claim)}", detail);
                        }
                        break;
                    case QueryIdentitySourceSyntax query:
                        using (writer.Anchor(query))
                        {
                            writer.FieldLine(name, $"{type} from query {query.Query} by {writer.Expression(query.By)}", detail);
                        }
                        break;
                    case CodeIdentitySourceSyntax code:
                        writer.FieldLine(name, type, detail);
                        using (writer.Indent())
                        {
                            using var sourceAnchor = writer.Anchor(code);
                            WriteCodeBlock(writer, code.Code);
                        }
                        break;
                    case FileIdentitySourceSyntax file:
                        writer.FieldLine(name, type, detail);
                        using (writer.Indent())
                        {
                            using var sourceAnchor = writer.Anchor(file);
                            WriteFile(writer, file.File);
                        }
                        break;
                    default:
                        throw new UnsupportedSyntaxForPrinting("identity source", detail.Source.GetType().Name);
                }
            }
        }
    }
}
