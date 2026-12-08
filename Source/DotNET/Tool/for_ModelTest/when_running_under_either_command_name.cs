// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool.for_ModelTest;

public class when_running_under_either_command_name : given.a_model
{
    int _specsExit;
    int _testExit;
    string _specsReport = string.Empty;
    string _testReport = string.Empty;

    void Because()
    {
        using var specsOutput = new StringWriter();
        using var testOutput = new StringWriter();
        _specsExit = ToolCommands.Run(["specs", Root, "--format", "json"], specsOutput, Error);
        _testExit = ToolCommands.Run(["test", Root, "--format", "json"], testOutput, Error);
        _specsReport = specsOutput.ToString();
        _testReport = testOutput.ToString();
    }

    [Fact] void should_run_the_specifications_under_the_documented_name() => _specsExit.ShouldEqual(1);
    [Fact] void should_keep_the_previous_name_working_with_the_same_exit_code() => _testExit.ShouldEqual(_specsExit);
    [Fact] void should_report_the_same_result_under_both_names() => _testReport.ShouldEqual(_specsReport);
}
