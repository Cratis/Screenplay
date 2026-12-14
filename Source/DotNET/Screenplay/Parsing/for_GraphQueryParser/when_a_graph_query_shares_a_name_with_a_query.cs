// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.given;

namespace Cratis.Screenplay.Parsing.for_GraphQueryParser;

public class when_a_graph_query_shares_a_name_with_a_query : Specification
{
    const string Declarations =
        "readmodel Membership\n  personId PersonId key\n  person PersonName\n  group GroupId\n  since DateTime optional\n";

    const string Graph =
        "query NAME => Membership[] graph Organization\n" +
        "  match person:Person -link:MEMBER_OF-> group:Group\n" +
        "  return\n" +
        "    personId = person.personId\n" +
        "    person = person.name\n" +
        "    group = group.groupId\n";

    static CompilationResult<Syntax.ApplicationSyntax> Compile(string queries) =>
        new ScreenplayCompiler().Compile(GraphDocuments.Document(GraphDocuments.Graph.Replace("    since DateTime\n", "    since DateTime optional\n") + Declarations + queries));

    static Diagnostic[] Clashes(string queries) =>
        [.. Compile(queries).Diagnostics.Where(diagnostic => diagnostic.Code == DiagnosticCodes.GraphQueryNameClash)];

    [Fact]
    void should_refuse_a_graph_query_named_like_an_ordinary_query_of_the_slice()
    {
        var clashes = Clashes("query Find => Membership[]\n" + Graph.Replace("NAME", "Find", StringComparison.Ordinal));
        clashes.Single().Severity.ShouldEqual(DiagnosticSeverity.Error);
        clashes.Single().Message.ShouldEqual("Graph query 'Find' has the same name as query 'Find' in slice 'S'. Rename one; queries in a slice share one name space.");
    }

    [Fact] void should_admit_distinct_names() => Clashes("query Find => Membership[]\n" + Graph.Replace("NAME", "FindByGraph", StringComparison.Ordinal)).ShouldBeEmpty();
}
