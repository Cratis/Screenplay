// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings.for_StringsValue;

public class when_parsing_a_choice : Specification
{
    // The expected parts are written with '|' between parts and a plural number as <#>.
    [Theory]
    [InlineData("{count, plural, one {# invoice} other {invoices: #}}", "count", StringsChoiceKind.Plural, "one", "<#>| invoice", "invoices: |<#>")]
    [InlineData("{count, plural, =0 {# invoices} other {invoices: #}}", "count", StringsChoiceKind.Plural, "=0", "<#>| invoices", "invoices: |<#>")]
    [InlineData("{ 0 , selectordinal , two {#nd} other {position #}}", "0", StringsChoiceKind.SelectOrdinal, "two", "<#>|nd", "position |<#>")]
    [InlineData("{place, selectordinal, =2 {#nd} other {position #}}", "place", StringsChoiceKind.SelectOrdinal, "=2", "<#>|nd", "position |<#>")]
    [InlineData("{state, select, paid {# paid} other {unpaid}}", "state", StringsChoiceKind.Select, "paid", "# paid", "unpaid")]
    void should_return_the_choice_with_its_parsed_branches(string value, string name, StringsChoiceKind kind, string selector, string selected, string fallback)
    {
        var choice = (StringsChoice)StringsValue.Parse(value).Single();
        choice.Name.ShouldEqual(name);
        choice.Kind.ShouldEqual(kind);
        choice.Branches.Count.ShouldEqual(2);
        string.Join('|', choice.Branches[selector].Select(Describe)).ShouldEqual(selected);
        string.Join('|', choice.Branches["other"].Select(Describe)).ShouldEqual(fallback);
    }

    static string Describe(StringsPart part) => part switch
    {
        StringsText text => text.Text,
        StringsPluralNumber => "<#>",
        _ => part.ToString()
    };
}
