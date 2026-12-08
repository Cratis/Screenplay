// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_query_tones
{
    [Fact]
    void should_preserve_the_case_order_words_and_fallback()
    {
        const string source = """
            module Billing
              feature Invoices
                slice StateView Invoices
                  readmodel Invoice
                    dueDate Date
                  query List => Invoice[]
                    tone dueState
                      danger "$strings.overdue" when dueDate < today
                      warning "Due today" when dueDate < today + 1 days
                      otherwise success "Not due"
            """;
        var compiler = new ScreenplayCompiler();
        var roundTripped = (ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(compiler.Parse(source).Value!));
        var result = compiler.Compile(new ScreenplayPrinter().Print(roundTripped));
        Assert.True(result.Success);
        var tone = result.Value!.Modules.Single().Features.Single().Slices.Single().Queries.Single().Tones.Single();
        Assert.Equal(new[] { "$strings.overdue", "Due today" }, tone.Cases.Select(@case => @case.Label));
        Assert.Equal("Not due", tone.Otherwise!.Label);
    }
}
