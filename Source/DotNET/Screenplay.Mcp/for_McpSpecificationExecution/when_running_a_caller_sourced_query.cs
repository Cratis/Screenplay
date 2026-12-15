// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpSpecificationExecution;

public class when_running_a_caller_sourced_query : for_McpConnection.given.a_connection
{
    [Fact]
    void should_run_the_query_without_taking_the_readers_name_as_an_argument()
    {
        const string source = """
            module Directory
              feature People
                slice StateView Profiles
                  readmodel Profile
                    reader String key
                  query MyProfile => Profile optional
                    by reader String from $identity.userName
                  specification OwnProfile
                    given caller
                      authenticated
                      userName "alice"
                    given readmodel Profile
                      reader = "alice"
                    given readmodel Profile
                      reader = "bob"
                    when query MyProfile
                    then result
                      reader = "alice"
            """;
        File.WriteAllText(Path.Combine(RootPath, "application.play"), source);
        Initialize();

        var result = Call("run-specifications", new { }).GetProperty("result").GetProperty("structuredContent");

        result.GetProperty("passed").GetInt32().ShouldEqual(1);
    }
}
