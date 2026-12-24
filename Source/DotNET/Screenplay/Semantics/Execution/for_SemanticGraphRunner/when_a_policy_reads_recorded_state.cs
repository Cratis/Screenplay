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
        var specification = $"""

              specification ReadingRelatedArticles
                given caller
                  authenticated
                  id "{caller}"{(published ? Published : string.Empty)}
                given graph Topics
                  has node Article "intro"
                then query RelatedArticles
                  arguments
                    slug = "intro"
        {(expectsDenial ? "        then denied" : Row)}
        """;

        Run(specification).Passed.ShouldEqual(passes);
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

    SemanticGraphSpecificationResult Run(string specification)
    {
        var bound = Bind(Model + specification);
        bound.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        return SemanticGraphRunner.RunAll(SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(bound.Value!.Model))).Single();
    }
}
