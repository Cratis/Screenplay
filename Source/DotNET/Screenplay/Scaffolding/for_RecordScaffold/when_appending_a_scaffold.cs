// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Scaffolding.for_RecordScaffold;

public class when_appending_a_scaffold
{
    [Theory]
    [InlineData("concept SiteId : Uuid")]
    [InlineData("concept SiteId : Uuid\n")]
    void should_separate_the_existing_text_and_scaffold_with_a_blank_line(string existing) =>
        RecordScaffold.Append(existing, "concept RoomId : Uuid\n").ShouldEqual("concept SiteId : Uuid\n\nconcept RoomId : Uuid\n");
}
