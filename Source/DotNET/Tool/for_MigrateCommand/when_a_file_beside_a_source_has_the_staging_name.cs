// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool.for_MigrateCommand;

public class when_a_file_beside_a_source_has_the_staging_name : given.a_screenplay_5_model
{
    string _neighbour;
    int _exitCode;

    void Establish()
    {
        _neighbour = Document + ".migrating";
        File.WriteAllText(_neighbour, "an author's own file");
    }

    void Because() => _exitCode = ToolCommands.Run(["migrate", Root, "--from", "5"], Output, Error);

    [Fact] void should_migrate() => _exitCode.ShouldEqual(0);
    [Fact] void should_leave_the_neighbour_as_it_was() => File.ReadAllText(_neighbour).ShouldEqual("an author's own file");
    [Fact] void should_leave_no_temporary_file() => Directory.GetFiles(Root, ".*.tmp").ShouldBeEmpty();
}
