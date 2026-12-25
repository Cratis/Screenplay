// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Api.for_OpenApiDocument;

public class when_describing_query_day_differences : Specification
{
    JsonNode _members;

    void Because()
    {
        var model = query_day_differences.Model();
        var application = model.Application;
        var dueOn = query_day_differences.Operand(application, "dueOn");
        var query = query_day_differences.Query(application, "JudgedTasks") with
        {
            ComputedFields =
            [
                new("daysLate", dueOn, query_day_differences.Today),
                new("daysOpen", dueOn, query_day_differences.Operand(application, "closedOn"))
            ]
        };
        var readModel = application.Modules.Single().Features.Single().Slices.SelectMany(slice => slice.ReadModels).Single(candidate => candidate.Id == query.ReadModel);
        var operation = ApiOperationFactory.Query(application, ApiConventions.Cratis, ["Work", "Tasks", "Browse"], "Work.Tasks.Browse", query, readModel);
        var document = JsonNode.Parse(OpenApiDocument.Write(ApiDescription.For(model) with { Operations = [operation] }))!;
        _members = document["paths"]!["/api/work/tasks/browse/judged-tasks"]!["get"]!["responses"]!["200"]!["content"]!["application/json"]!["schema"]!["allOf"]![1]!["properties"]!["data"]!["items"]!["allOf"]![1]!["properties"]!;
    }

    [Fact] void should_describe_a_whole_number() => _members["daysLate"]!["type"]!.GetValue<string>().ShouldEqual("integer");
    [Fact] void should_allow_null_when_a_date_is_optional() => Types("daysOpen").ShouldContainOnly(["integer", "null"]);
    [Fact] void should_keep_the_tone_as_text() => Types("dueState").ShouldContainOnly(["string", "null"]);

    IEnumerable<string> Types(string field) => _members[field]!["type"]!.AsArray().Select(type => type!.GetValue<string>());
}
