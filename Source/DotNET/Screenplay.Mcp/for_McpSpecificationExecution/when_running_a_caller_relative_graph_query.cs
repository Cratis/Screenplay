// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Mcp.for_McpSpecificationExecution;

public class when_running_a_caller_relative_graph_query : for_McpConnection.given.a_connection
{
    const string Feed = """
        concept Username : String
        concept Slug : String
        concept Title : String

        policy IsTheReader
          require claim "userName" matches reader

        module Blog
          feature Feed
            slice StateView FollowedFeed
              graph Social
                node User
                  userName Username key
                node Article
                  slug Slug key
                  title Title
                edge FOLLOWS source User target User
                edge WROTE source User target Article

              readmodel FeedItem
                slug Slug key
                title Title
                author Username

              query MyFeed => FeedItem[] graph Social
                by reader Username
                authorize IsTheReader
                match reader:User -FOLLOWS-> author:User -WROTE-> article:Article
                where reader.userName = $reader
                return
                  slug = article.slug
                  title = article.title
                  author = author.userName
        """;

    const string Populated = """
                  has node User "bob"
                  has node Article "intro"
                    title = "Intro"
                  has edge FOLLOWS from "alice" to "bob"
                  has edge WROTE from "bob" to "intro"
        """;

    const string Row = """
                  result
                    slug = "intro"
                    title = "Intro"
                    author = "bob"
        """;

    [Theory]
    [InlineData("alice", true, false, true)]
    [InlineData("mallory", true, false, false)]
    [InlineData("mallory", true, true, true)]
    [InlineData("mallory", false, true, true)]
    [InlineData("alice", false, true, false)]
    void should_compare_authorization_before_query_rows(string caller, bool hasArticle, bool expectsDenial, bool passes)
    {
        var given = $"""

              specification ReadingAFeed
                given caller
                  authenticated
                  claim "userName" = "{caller}"
                given graph Social
                  has node User "alice"
        """;
        const string query = """
                then query MyFeed
                  arguments
                    reader = "alice"
        """;
        var graph = hasArticle ? $"\n{Populated}" : string.Empty;
        var expected = expectsDenial ? "        then denied" : Row;
        File.WriteAllText(Path.Combine(RootPath, "application.play"), $"{Feed}\n{given}{graph}\n{query}\n{expected}\n");
        Initialize();

        var result = Call("run-specifications", new { }).GetProperty("result").GetProperty("structuredContent");

        result.GetProperty("executed").GetInt32().ShouldEqual(1);
        result.GetProperty("passed").GetInt32().ShouldEqual(passes ? 1 : 0);
    }

    [Fact]
    void should_assert_denial_when_running_the_exported_executable_model()
    {
        const string scenario = """

                  specification ReadingAsAnotherUser
                    given caller
                      authenticated
                      claim "userName" = "bob"
                    given graph Social
                      has node User "alice"
                    then query MyFeed
                      arguments
                        reader = "alice"
                    then denied
            """;
        File.WriteAllText(Path.Combine(RootPath, "application.play"), Feed + scenario);
        Initialize();
        var opened = Call("open-workspace", new { applicationName = "Blog" }).GetProperty("result").GetProperty("structuredContent");
        var exported = Call("read-workspace", new { view = "executable-model", expectedRevision = opened.GetProperty("revision").GetString() });
        var page = exported.GetProperty("result").GetProperty("structuredContent").GetProperty("page");
        var model = SemanticModelSerializer.Deserialize(page.GetProperty("bytesBase64").GetBytesFromBase64());

        SemanticGraphRunner.RunAll(model).Single().Passed.ShouldBeTrue();
    }
}
