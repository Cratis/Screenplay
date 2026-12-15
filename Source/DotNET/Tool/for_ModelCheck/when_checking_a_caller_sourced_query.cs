// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool.for_ModelCheck;

public class when_checking_a_caller_sourced_query : given.a_model
{
    [Fact]
    void should_accept_a_query_supplied_by_the_specification_caller()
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
                    when query MyProfile
                    then result
                      reader = "alice"
            """;
        var file = Path.Combine(Root, "profile.play");
        File.WriteAllText(file, source);

        ModelCheck.Run([file, "--warnaserror"], Output, Error).ShouldEqual(0);
    }
}
