// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Parsing.for_QueryComputedFields;

public class when_reading_query_syntax_written_before_computed_fields : Specification
{
    const string PreviousJson = """{"kind":"QuerySyntax","authorize":null,"by":null,"description":null,"filters":[],"isObservable":false,"name":"List","returnType":{"kind":"TypeRefSyntax","isCollection":true,"isOptional":false,"name":"Row"},"scope":null}""";
    QuerySyntax _query;

    void Because() => _query = (QuerySyntax)SyntaxJson.Deserialize(JsonSerializer.Deserialize<JsonElement>(PreviousJson));

    [Fact] void should_read_the_query_without_computed_fields() => _query.ComputedFields.ShouldBeEmpty();

    [Fact] void should_not_write_an_empty_computed_fields_member() => SyntaxJson.Serialize(_query).TryGetProperty("computedFields", out _).ShouldBeFalse();
}
