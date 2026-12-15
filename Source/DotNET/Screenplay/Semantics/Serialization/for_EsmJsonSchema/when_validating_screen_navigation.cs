// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using System.Text.Json;
using Cratis.Screenplay.Semantics.Serialization.for_EsmJsonSchema.given;
using Xunit;

namespace Cratis.Screenplay.Semantics.Serialization.for_EsmJsonSchema;

public class when_validating_screen_navigation : Specification
{
    [Theory]
    [InlineData("{\"by\":\"invoiceId\"}", true)]
    [InlineData("{\"opens\":\"drawer\",\"by\":\"invoiceId\"}", true)]
    [InlineData("{\"opens\":\"screen-dialog\"}", true)]
    [InlineData("{\"opens\":\"screen-dialog\",\"parameters\":[]}", true)]
    [InlineData("{\"opens\":\"screen-dialog\",\"by\":\"invoiceId\"}", false)]
    [InlineData("{\"parameters\":[]}", false)]
    [InlineData("{\"opens\":\"drawer\",\"parameters\":[]}", false)]
    void should_admit_only_the_fields_of_each_navigation_form(string document, bool valid)
    {
        var schema = JsonElement.Parse(EsmJsonSchema.For(SemanticVersion.V84));
        var navigation = JsonElement.Parse($$"""{"$ref":"#/$defs/ScreenNavigation","$defs":{{schema.GetProperty("$defs").GetRawText()}}}""");
        new json_schema_validator(navigation).Validate(JsonElement.Parse(document)).Count.ShouldEqual(valid ? 0 : 1);
    }
}
#endif
