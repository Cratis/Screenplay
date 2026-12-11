// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Screenplay.Contracts.for_ScreenplayContract;

public class when_negotiating_condition_arithmetic : Specification
{
    [Theory]
    [InlineData(69, false)]
    [InlineData(70, true)]
    public void should_admit_only_consumers_that_support_the_minimum_version(int version, bool expected)
    {
        const string source = """
            module Scheduling
              feature Notice
                slice StateChange Schedule
                  event Scheduled
                  command Schedule
                    id String identifier
                    startMinute Int
                    lengthMinutes Int
                    validate
                      require startMinute + lengthMinutes <= 1440
                    produces Scheduled
                      for id
            """;
        var observation = ContractAdmission.Observe("command", source);
        var consumer = JsonNode.Parse($$"""{"supportedPairs":[{"languageVersion":"{{version}}.0","semanticVersion":"{{version}}.0"}]}""")!;

        ContractAdmission.Supports(observation, consumer).ShouldEqual(expected);
    }
}
