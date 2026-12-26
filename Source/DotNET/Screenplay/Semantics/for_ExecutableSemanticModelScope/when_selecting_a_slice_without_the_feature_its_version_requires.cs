// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Comparison;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_ExecutableSemanticModelScope;

public class when_selecting_a_slice_without_the_feature_its_version_requires : Specification
{
    ExecutableSemanticModel _model;

    void Because() => _model = ComparedModel.FromSources("Scopes", new Dictionary<string, string>
    {
        ["application.play"] = """
            module Work
              feature Tasks
                slice StateView Late
                  readmodel LateTask
                    name String key
                    dueOn Date
                  query LateTasks => LateTask[]
                    calendar "Europe/Oslo"
                    compute daysLate = days from dueOn to today
                slice StateView Opening
                  readmodel OpeningHour
                    name String key
                    opensAt Time
                  query OpeningHours => OpeningHour[]
                slice StateView Names
                  readmodel TaskName
                    name String key
                  query TaskNames => TaskName[]
            """
    }).Workspace.Compilation.Value!.Model!;

    [Fact] void should_start_from_the_version_that_carries_computed_fields() => _model.SemanticVersion.ShouldEqual(SemanticVersion.V91);

    [Theory]
    [InlineData("Late", 91u)]
    [InlineData("Opening", 86u)]
    void should_keep_the_version_the_slice_still_needs(string slice, uint major) =>
        Reload(slice).SemanticVersion.ShouldEqual(new SemanticVersion(major, 0));

    [Fact] void should_leave_later_feature_versions_when_the_slice_uses_none() => Reload("Names").SemanticVersion.IsAtLeast(SemanticVersion.V71).ShouldBeFalse();

    ExecutableSemanticModel Reload(string slice) =>
        SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(ExecutableSemanticModelScope.Select(_model, $"Work.Tasks.{slice}")));
}
