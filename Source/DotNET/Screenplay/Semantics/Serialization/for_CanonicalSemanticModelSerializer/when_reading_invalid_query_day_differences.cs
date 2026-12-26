// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_reading_invalid_query_day_differences : Specification
{
    const string Collision = "conflicts with a read model field, tone or another computed field";
    const string QueryKind = "require a collection query or a keyed query with an optional result";

    [Theory]
    [InlineData("empty name", "needs a valid field name")]
    [InlineData("malformed name", "needs a valid field name")]
    [InlineData("stored name", Collision)]
    [InlineData("tone name", Collision)]
    [InlineData("tone companion", Collision)]
    [InlineData("duplicate name", Collision)]
    [InlineData("unknown operand", "is unresolved")]
    [InlineData("foreign operand", "is unresolved")]
    [InlineData("DateTime operand", "needs a scalar Date field or 'today'")]
    [InlineData("Time operand", "needs a scalar Date field or 'today'")]
    [InlineData("text operand", "needs a scalar Date field or 'today'")]
    [InlineData("collection operand", "needs a scalar Date field or 'today'")]
    [InlineData("two clocks", "both operands cannot be 'today'")]
    [InlineData("required result", QueryKind)]
    [InlineData("unkeyed optional", QueryKind)]
    [InlineData("unused calendar", "A query calendar requires clock-based tones, fixed row filters or computed fields")]
    void should_refuse_the_invalid_contract(string mutation, string reason)
    {
        var model = canonical_serialization_golden_vectors.CreateSemanticModelV91();
        var root = JsonNode.Parse(SemanticModelSerializer.Serialize(model))!;
        var slice = root["application"]!["modules"]![0]!["features"]![0]!["slices"]![0]!;
        var queries = slice["queries"]!.AsArray();
        var list = queries.Single(query => (string?)query!["name"] == "ListTasks")!;
        var keyed = queries.Single(query => (string?)query!["name"] == "GetTask")!;
        var fields = list["computedFields"]!.AsArray();
        var first = fields[0]!;
        var readModels = slice["readModels"]!.AsArray();
        JsonNode Property(string modelName, string propertyName) => readModels
            .Single(readModel => (string?)readModel!["name"] == modelName)!["properties"]!.AsArray()
            .Single(property => (string?)property!["name"] == propertyName)!;
        JsonObject Operand(string property) => new() { ["property"] = Property("TaskView", property)["id"]!.DeepClone() };

        switch (mutation)
        {
            case "empty name": first["field"] = string.Empty; break;
            case "malformed name": first["field"] = "days late"; break;
            case "stored name": first["field"] = "dueOn"; break;
            case "tone name": first["field"] = "dueState"; break;
            case "tone companion": first["field"] = "dueStateTone"; break;
            case "duplicate name": fields[1]!["field"] = first["field"]!.DeepClone(); break;
            case "unknown operand": first["from"]!["property"] = SemanticId.Create(SemanticKind.Property, "unknown-date").ToString(); break;
            case "foreign operand": first["from"] = new JsonObject { ["property"] = Property("OtherTask", "dueOn")["id"]!.DeepClone() }; break;
            case "DateTime operand": first["from"] = Operand("updatedAt"); break;
            case "Time operand": first["from"] = Operand("opensAt"); break;
            case "text operand": first["from"] = Operand("name"); break;
            case "collection operand": first["from"] = Operand("holidays"); break;
            case "two clocks": first["from"] = first["to"]!.DeepClone(); break;
            case "required result": keyed["cardinality"] = "one"; break;
            case "unkeyed optional":
                keyed.AsObject().Remove("argument");
                keyed.AsObject().Remove("keyProperty");
                break;
            case "unused calendar":
                keyed["calendar"] = new JsonObject { ["timeZone"] = "Europe/Oslo" };
                keyed["computedFields"]![0]!["from"] = Operand("openedOn");
                break;
        }

        var error = Assert.Throws<InvalidSemanticContract>(() => SemanticModelSerializer.Deserialize(Encoding.UTF8.GetBytes(root.ToJsonString())));
        error.Message.ShouldContain(reason);
    }
}
