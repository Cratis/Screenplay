// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Mcp.for_McpAuthoringReadiness;

public class when_reading_declared_identity_details : Specification
{
    const string Metadata = "identity\n  department String from claim \"department\"\n";
    const string Command = "module M\n  feature F\n    slice StateChange S\n      command Record\n        produces Recorded\n          value = $identity.department\n      event Recorded\n        value String";
    ApplicationSyntax _application;
    McpAuthoringReadiness _readiness;

    void Because()
    {
        _application = new ScreenplayCompiler().Compile(Metadata + Command).Value!;
        _readiness = new(_application);
    }

    [Fact] void should_admit_the_model_with_a_scalar_event_mapping() => _readiness.ModelSyntaxOnly.ShouldBeFalse();
    [Fact] void should_admit_the_command() => _readiness.SyntaxOnly(_application.Modules.Single().Features.Single().Slices.Single().Commands.Single()).ShouldBeFalse();
    [Fact] void should_not_confuse_the_block_with_an_executable_read() => _readiness.SyntaxOnly(_application.Identity!).ShouldBeFalse();

    [Theory]
    [InlineData("office.name", false)]
    [InlineData("office.floor", true)]
    void should_follow_the_query_of_the_detail_when_read_models_share_a_name(string path, bool syntaxOnly)
    {
        var application = new ScreenplayCompiler().Parse($$"""
            identity
              office Office optional from query MyOffice by $identity.id

            module M
              feature F
                slice StateChange S
                  command Record
                    produces Recorded
                      value = $identity.{{path}}
                  event Recorded
                    value String
                slice StateView V
                  readmodel Office
                    person String
                    name String
                  query MyOffice => Office optional
                    by person String
              feature G
                slice StateView W
                  readmodel Office
                    person String
                    floor String
                  query OtherOffice => Office optional
                    by person String
            """).Value!;
        var command = application.Modules.Single().Features.SelectMany(feature => feature.Slices).SelectMany(slice => slice.Commands).Single();

        new McpAuthoringReadiness(application).SyntaxOnly(command).ShouldEqual(syntaxOnly);
    }

    [Theory]
    [InlineData("office.name", false)]
    [InlineData("office", true)]
    [InlineData("office.tags", true)]
    [InlineData("office.address", true)]
    [InlineData("office.address.city", true)]
    [InlineData("office.unknown", true)]
    void should_admit_only_a_scalar_member_of_a_query_sourced_detail(string path, bool syntaxOnly)
    {
        var application = new ScreenplayCompiler().Parse($$"""
            type Address
              city String

            identity
              office Office optional from query MyOffice by $identity.id

            module M
              feature F
                slice StateChange S
                  command Record
                    produces Recorded
                      value = $identity.{{path}}
                  event Recorded
                    value String
                slice StateView V
                  readmodel Office
                    person String
                    name String
                    tags String[]
                    address Address
                  query MyOffice => Office optional
                    by person String
            """).Value!;
        var readiness = new McpAuthoringReadiness(application);
        var command = application.Modules.Single().Features.Single().Slices.SelectMany(slice => slice.Commands).Single();

        readiness.SyntaxOnly(command).ShouldEqual(syntaxOnly);
        readiness.ModelSyntaxOnly.ShouldEqual(syntaxOnly);
    }

    [Theory]
    [InlineData("module M\n  feature F\n    slice StateView S\n      readmodel View\n      query Q => View\n        by id String from $identity.department")]
    [InlineData("policy P\n  require claim \"department\" matches $identity.department")]
    void should_report_query_and_policy_reads_as_not_ready(string source)
    {
        var application = new ScreenplayCompiler().Compile(Metadata + source).Value!;
        var readiness = new McpAuthoringReadiness(application);
        readiness.ModelSyntaxOnly.ShouldBeTrue();
        readiness.ModelExecutionReadiness.ShouldNotBeNull();
        var member = application.Policies.Cast<SyntaxNode>().Concat(application.Modules.SelectMany(module => module.Features).SelectMany(feature => feature.Slices).SelectMany(slice => slice.Queries)).Single();
        readiness.SyntaxOnly(member).ShouldBeTrue();
    }
}
