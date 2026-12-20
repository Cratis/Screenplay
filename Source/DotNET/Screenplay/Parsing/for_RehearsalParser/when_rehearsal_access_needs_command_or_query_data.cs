// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Parsing.for_RehearsalParser;

public class when_rehearsal_access_needs_command_or_query_data
{
    [Theory]
    [InlineData("claim \"owner\" matches subject")]
    [InlineData("not claim \"owner\" matches subject")]
    [InlineData("authenticated and (claim \"owner\" matches subject or role \"Tester\")")]
    [InlineData("claim \"owner\" matches asset.owner")]
    [InlineData("asset.owner == $caller.id")]
    void should_refuse_both_clauses_that_name_the_policy(string condition)
    {
        var result = new ScreenplayCompiler().Compile($"""
            audience Testers

            policy OwnsAsset
              require {condition}

            rehearsal Staging
              authorize OwnsAsset
              overrides narrow for Testers
                authorize OwnsAsset
            """);

        Assert.Equal([7, 9], result.Diagnostics.Where(_ => _.Code == "PLAY1259" && _.Severity == DiagnosticSeverity.Error).Select(_ => _.Location.Line));
    }
}
