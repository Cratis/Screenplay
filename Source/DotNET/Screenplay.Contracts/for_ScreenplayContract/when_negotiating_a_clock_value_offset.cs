// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Screenplay.Contracts.for_ScreenplayContract;

public class when_negotiating_a_clock_value_offset : Specification
{
    [Theory]
    [InlineData(68, false)]
    [InlineData(69, true)]
    public void should_admit_only_consumers_that_support_the_minimum_version(int version, bool expected)
    {
        const string source = """
            module Scheduling
              feature Notice
                slice StateChange Schedule
                  event Scheduled
                  command Schedule
                    id String identifier
                    startsAt DateTime
                    notice Int
                    validate
                      require startsAt >= now + notice minutes
                    produces Scheduled
                      for id
            """;
        var observation = ContractAdmission.Observe("command", source);
        var consumer = JsonNode.Parse($$"""{"supportedPairs":[{"languageVersion":"{{version}}.0","semanticVersion":"{{version}}.0"}]}""")!;

        ContractAdmission.Supports(observation, consumer).ShouldEqual(expected);
    }
}
