// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Parsing.for_QueryComputedFields;

public class when_using_an_invalid_day_difference : Specification
{
    const string Row = """
        module Billing
          feature Invoices
            slice StateView InvoiceViews
              readmodel InvoiceSummary
                number String key
                due Date
                dates Date[]
                issuedAt DateTime
        """;

    [Theory]
    [InlineData("compute daysLate = due to today")]
    [InlineData("compute daysLate = days from due to today + 1 days")]
    [InlineData("compute daysLate = days from today to today")]
    [InlineData("compute daysLate = days from missing to today")]
    [InlineData("compute daysLate = days from number to today")]
    [InlineData("compute daysLate = days from dates to today")]
    [InlineData("compute daysLate = days from issuedAt to today")]
    [InlineData("compute number = days from due to today")]
    [InlineData("compute daysLate = days from due to today\n        compute daysLate = days from due to today")]
    [InlineData("compute daysLate = days from due to today\n        compute window = days from daysLate to due")]
    [InlineData("compute daysLate = days from due to today\n        filter daysLate > 7")]
    [InlineData("compute daysLate = days from due to today\n        tone dueState\n          danger \"Late\" when daysLate > 0")]
    [InlineData("compute dueStateTone = days from due to today\n        tone dueState\n          danger \"Late\" when due < today")]
    void should_refuse_the_day_difference(string body) =>
        Diagnostics("InvoiceSummary[]", body).ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidQueryComputedField);

    [Theory]
    [InlineData("InvoiceSummary", "by number String")]
    [InlineData("InvoiceSummary[]", "performer\n          file performer.cs")]
    [InlineData("InvoiceSummary[] graph InvoiceGraph", "match i:Invoice\n        return\n          number = i.number")]
    void should_refuse_computation_for_the_query_shape(string result, string clause) =>
        Diagnostics(result, clause + "\n        compute daysLate = days from due to today")
            .ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidQueryComputedField);

    static IEnumerable<Diagnostic> Diagnostics(string result, string body) =>
        new ScreenplayCompiler().Compile($"{Row}\n      query Invoices => {result}\n        {body}").Diagnostics;
}
