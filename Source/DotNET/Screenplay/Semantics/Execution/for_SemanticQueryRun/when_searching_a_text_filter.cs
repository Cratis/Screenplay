// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Semantics.given;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticQueryRun;

public class when_searching_a_text_filter : Specification
{
    const string Source = """
        module Catalog
          feature Browsing
            slice StateView Browse
              readmodel Book
                id String key
                title String optional
                author String
                subtitle String
              query SearchBooks => Book[]
                filter search String optional matching title starts with search or author contains search and subtitle contains search
        """;

    [Theory]
    [InlineData("Ærø", "Other", "Other", true)]
    [InlineData("On Ærø", "Other", "Other", false)]
    [InlineData(null, "Other", "Other", false)]
    [InlineData(null, "On Ærø", "Other", false)]
    [InlineData(null, "On Ærø", "Visit Ærø", true)]
    void should_apply_prefix_and_grouped_text_matches(string? title, string author, string subtitle, bool matches)
    {
        var model = query_filter_source.Compile(Source).Model;
        var plan = SemanticExecutionPlan.Compile(model).Plan!;
        var query = plan.Queries.Values.Single();
        var readModel = model.Application.Modules.Single().Features.Single().Slices.Single().ReadModels.Single();
        var key = SemanticValue.Text("book-1");
        SemanticId Property(string name) => readModel.Properties.Single(property => property.Name == name).Id;
        var row = new SemanticReadModelInstance(readModel.Id, key,
        [
            new(Property("id"), key),
            new(Property("title"), title is null ? SemanticValue.Null : SemanticValue.Text(title)),
            new(Property("author"), SemanticValue.Text(author)),
            new(Property("subtitle"), SemanticValue.Text(subtitle))
        ]);
        var world = SemanticWorld.Create([], [row]);
        var request = new SemanticQueryRequest(query.Id, SemanticValue.Null) { Filters = [new(query.Filters.Single().Id, SemanticValue.Text("ærØ"))] };
        var accepted = Assert.IsType<SemanticAccepted>(new SemanticEvaluator().Execute(plan, world, new(default, [], [request], []) { IsReadOnly = true }));

        accepted.Queries.Single().Results.Length.ShouldEqual(matches ? 1 : 0);
    }

    [Fact]
    void should_refuse_the_match_member_in_a_v60_document()
    {
        var model = query_filter_source.Compile(Source).Model;
        var document = Encoding.UTF8.GetString(SemanticModelSerializer.Serialize(model))
            .Replace("\"schemaVersion\":61", "\"schemaVersion\":60", StringComparison.Ordinal)
            .Replace("\"61.0\"", "\"60.0\"", StringComparison.Ordinal);

        Assert.Throws<InvalidSemanticContract>(() => SemanticModelSerializer.Deserialize(Encoding.UTF8.GetBytes(document)))
            .Message.ShouldContain("'match'");
    }
}
