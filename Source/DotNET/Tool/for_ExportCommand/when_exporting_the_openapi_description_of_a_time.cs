// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool.for_ExportCommand;

public class when_exporting_the_openapi_description_of_a_time : given.a_renderable_model
{
    int _exitCode;

    void Because()
    {
        Write(Root, Source.Replace("name ProjectName\n        produces", "name ProjectName\n        remindAt Time\n        produces", StringComparison.Ordinal));
        _exitCode = ToolCommands.Run(["export", Root, "--format", "openapi"], Output, Error);
    }

    [Fact] void should_succeed() => _exitCode.ShouldEqual(0);
    [Fact] void should_constrain_the_time_to_its_canonical_spelling() => Output.ToString().ShouldContain("\"pattern\": \"^([01][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9][.][0-9]{7}$\"");
}
