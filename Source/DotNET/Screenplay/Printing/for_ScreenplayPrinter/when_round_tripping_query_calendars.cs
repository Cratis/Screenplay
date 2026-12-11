// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_query_calendars
{
    [Theory]
    [InlineData("calendar \"Europe/Oslo\"", "Europe/Oslo", null)]
    [InlineData("calendar from $context.readerZone", null, "readerZone")]
    void should_preserve_the_selected_calendar_through_transport_and_printing(string declaration, string? zone, string? member)
    {
        var source = $$"""
            context
              readerZone time zone
            module Billing
              feature Invoices
                slice StateView Invoices
                  readmodel Invoice
                    dueDate Date
                  query List => Invoice[]
                    filter dueDate < today
                    {{declaration}}
            """;
        var compiler = new ScreenplayCompiler();
        var transported = (ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(compiler.Parse(source).Value!));

        var result = compiler.Compile(new ScreenplayPrinter().Print(transported));

        Assert.True(result.Success);
        var calendar = result.Value!.Modules.Single().Features.Single().Slices.Single().Queries.Single().Calendar;
        Assert.NotNull(calendar);
        Assert.Equal(zone, calendar.Id);
        Assert.Equal(member, calendar.ContextMember);
    }
}
