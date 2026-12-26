// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Semantics.Serialization;
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_query_day_differences : Specification
{
    ExecutableSemanticModel _model;
    SemanticSlice _slice;

    void Because()
    {
        _model = canonical_serialization_golden_vectors.CreateSemanticModelV91();
        _slice = _model.Application.Modules.Single().Features.Single().Slices.Single();
    }

    [Theory]
    [InlineData("ListTasks", "daysLate", "dueOn", null, false)]
    [InlineData("ListTasks", "plannedDays", "openedOn", "dueOn", false)]
    [InlineData("ListTasks", "elapsedDays", "openedOn", "closedOn", true)]
    [InlineData("GetTask", "daysUntilDue", null, "dueOn", false)]
    void should_bind_the_query_result_type_and_ordered_operands(string queryName, string name, string? from, string? to, bool optional)
    {
        var query = _slice.Queries.Single(query => query.Name == queryName);
        var readModel = _slice.ReadModels.Single(model => model.Id == query.ReadModel);
        SemanticId? Operand(string? property) => property is null ? null : readModel.Properties.Single(candidate => candidate.Name == property).Id;
        var field = query.ComputedFields.Single(field => field.Field == name);
        field.From.Property.ShouldEqual(Operand(from));
        field.To.Property.ShouldEqual(Operand(to));
        field.ResultProperty(query.Id, readModel).Type.ShouldEqual(SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.WholeNumber, isOptional: optional));
    }

    [Fact]
    void should_leave_the_queries_without_computed_fields_on_the_tone_contract()
    {
        var without = canonical_serialization_golden_vectors.CreateSemanticModelWithoutQueryComputedFields();
        without.SemanticVersion.ShouldEqual(SemanticVersion.V63);
        var bytes = SemanticModelSerializer.Serialize(without);
        Encoding.UTF8.GetString(bytes).ShouldNotContain("\"computedFields\"");
    }
}
