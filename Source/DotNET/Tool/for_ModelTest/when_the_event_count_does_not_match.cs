// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool.for_ModelTest;

public class when_the_event_count_does_not_match : given.a_model
{
    const string Payload = "payload-not-needed-for-count";

    [Theory]
    [InlineData(1, 2, "Registered, Audited")]
    [InlineData(1, 0, "none")]
    [InlineData(0, 1, "Registered")]
    void should_report_actual_event_names_without_payloads(int expected, int actual, string actualNames)
    {
        var productions = actual switch
        {
            0 => string.Empty,
            1 => "\n        produces Registered\n          for entryId\n          note = note",
            _ => "\n        produces Registered\n          for entryId\n          note = note\n        produces Audited\n          for entryId\n          note = note"
        };
        var assertion = expected == 0 ? "then no events" : $"then Registered\n          note = \"{Payload}\"";
        File.WriteAllText(Path.Combine(Root, "application.play"), $$"""
            concept EntryId : Uuid
            module M
              feature F
                slice StateChange Registration
                  command Register
                    entryId EntryId identifier
                    note String{{productions}}
                  event Registered
                    note String
                  event Audited
                    note String
                  specification WrongCount
                    when Register
                      entryId = "00000000-0000-0000-0000-000000000101"
                      note = "{{Payload}}"
                    {{assertion}}
            """);

        Assert.True(ModelTest.Run([Root], Output, Error) == 1, $"{Output}{Error}");
        var text = Output.ToString();
        text.ShouldContain($"Expected {expected} fact(s), got {actual}.");
        text.ShouldContain($"Actual facts: {actualNames}.");
        text.ShouldNotContain(Payload);
    }
}
