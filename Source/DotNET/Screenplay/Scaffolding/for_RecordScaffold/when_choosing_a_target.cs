// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Scaffolding.for_RecordScaffold;

public class when_choosing_a_target
{
    [Theory]
    [InlineData("../escape.play")]
    [InlineData("./Room.play")]
    [InlineData("models//Room.play")]
    [InlineData("/Room.play")]
    [InlineData("Room.txt")]
    void should_refuse_a_non_relative_or_non_play_target(string into) =>
        RecordScaffold.TargetPath(into, "Rooms", false, out _, out _).ShouldBeFalse();

    [Theory]
    [InlineData(false, "application.play")]
    [InlineData(true, "Rooms.play")]
    void should_default_the_target_for_the_existing_model(bool hasModel, string expected)
    {
        RecordScaffold.TargetPath(null, "Rooms", hasModel, out var path, out _).ShouldBeTrue();
        path.ShouldEqual(expected);
    }
}
