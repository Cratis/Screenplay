// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Scaffolding.for_RecordScaffold;

public class when_the_model_conflicts_with_the_request
{
    [Theory]
    [InlineData("concept RoomId : Uuid", "name:String", null)]
    [InlineData("concept OtherId : Uuid", "name:String", "Missing")]
    [InlineData("concept OtherId : Uuid", "name:Unknown", null)]
    [InlineData("concept RoomName : String\n  validate\n    length == 10", "name:RoomName", null)]
    void should_refuse_to_generate_against_incompatible_declarations(string source, string property, string? reference)
    {
        var document = WorkspaceDocument.Create("application", PortablePlayPath.Parse("application.play"), Encoding.UTF8.GetBytes(source));
        RecordScaffoldRequest.TryCreate("Room", [property], reference is null ? [] : [reference], [], [], null, null, null, out var request, out _).ShouldBeTrue();
        RecordScaffold.Check(request, RecordScaffoldFacts.Read([document])).Count.ShouldEqual(1);
    }
}
