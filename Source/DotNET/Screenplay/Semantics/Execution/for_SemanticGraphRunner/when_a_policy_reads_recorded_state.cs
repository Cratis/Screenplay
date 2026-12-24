// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticGraphRunner;

public class when_a_policy_reads_recorded_state : for_SemanticModelBinder.given.a_semantic_binder
{
    internal const string Model = """
        policy OwnsTheArticle
          reads ArticleSummary as article by slug
          require article.author == $identity.id

        module Blog
          feature Articles
            slice StateView Related
              event ArticlePublished
                slug String
                author String
              readmodel ArticleSummary
                slug String key
                author String
              projection Summary => ArticleSummary
                from ArticlePublished key slug
                  author = author
              graph Topics
                node Article
                  slug String key
              readmodel RelatedRow
                slug String key
              query RelatedArticles => RelatedRow[] graph Topics
                by slug String
                authorize OwnsTheArticle
                match article:Article
                where article.slug = $slug
                return
                  slug = article.slug
        """;

    const string Published = """

                given ArticlePublished
                  slug = "intro"
                  author = "alice"
        """;

    const string Row = """
                  result
                    slug = "intro"
        """;

    [Theory]
    [InlineData("alice", true, false, true)]
    [InlineData("alice", true, true, false)]
    [InlineData("bob", true, true, true)]
    [InlineData("bob", true, false, false)]
    [InlineData("alice", false, true, true)]
    [InlineData("alice", false, false, false)]
    void should_decide_from_the_state_the_given_events_build(string caller, bool published, bool expectsDenial, bool passes)
    {
        Run(Reading(caller, published ? Published : string.Empty, expectsDenial)).Passed.ShouldEqual(passes);
    }

    [Fact]
    void should_refuse_a_given_read_model_state()
    {
        var bound = Bind(Model + """

              specification ReadingRelatedArticles
                given readmodel ArticleSummary
                  slug = "intro"
                  author = "alice"
                given graph Topics
                  has node Article "intro"
                then graph Topics
                  has node Article "intro"
        """);

        bound.Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Message.ShouldContain("Give the events that build it instead.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_not_evaluate_state_that_an_unavailable_reducer_builds(bool expectsDenial)
    {
        var model = Model.Replace(
            "projection Summary => ArticleSummary\n        from ArticlePublished key slug\n          author = author",
            "reducer Summary => ArticleSummary\n        on ArticlePublished\n          file Reducers/Published.cs",
            StringComparison.Ordinal);
        model.ShouldNotEqual(Model);

        Run(Reading("alice", Published, expectsDenial), model).Failures.Single().ShouldContain("authorization was not evaluated. Policy 'OwnsTheArticle' reads recorded state. Reducer 'Summary'");
    }

    [Theory]
    [InlineData("alice", true)]
    [InlineData("bob", false)]
    void should_use_the_declared_type_of_an_event_source_no_command_produces(string caller, bool passes)
    {
        const string id = "6fa459ea-ee8a-4ca4-894e-db77e160355e";
        var model = Model
            .Replace("slug String key", "slug Uuid key", StringComparison.Ordinal)
            .Replace("by slug String", "by slug Uuid", StringComparison.Ordinal)
            .Replace("event ArticlePublished\n        slug String\n", "event ArticlePublished\n", StringComparison.Ordinal)
            .Replace("from ArticlePublished key slug", "from ArticlePublished key $eventSourceId", StringComparison.Ordinal);
        var published = Published.Replace("slug = \"intro\"", $"for \"{id}\"", StringComparison.Ordinal);

        Run(Reading(caller, published, false).Replace("\"intro\"", $"\"{id}\"", StringComparison.Ordinal), model).Passed.ShouldEqual(passes);
    }

    SemanticGraphSpecificationResult Run(string specification, string model = Model)
    {
        var bound = Bind(model + specification);
        bound.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        return SemanticGraphRunner.RunAll(SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(bound.Value!.Model))).Single();
    }

    static string Reading(string caller, string given, bool expectsDenial) => $"""

              specification ReadingRelatedArticles
                given caller
                  authenticated
                  id "{caller}"{given}
                given graph Topics
                  has node Article "intro"
                then query RelatedArticles
                  arguments
                    slug = "intro"
        {(expectsDenial ? "        then denied" : Row)}
        """;
}
