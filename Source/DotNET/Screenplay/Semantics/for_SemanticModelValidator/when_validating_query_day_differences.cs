// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.for_SemanticModelValidator;

public class when_validating_query_day_differences : Specification
{
    ExecutableSemanticModel _model;
    SemanticApplication _application;

    void Establish()
    {
        _model = query_day_differences.Model();
        _application = _model.Application;
    }

    [Theory]
    [InlineData("Tasks", "dueOn", null)]
    [InlineData("Tasks", null, "closedOn")]
    [InlineData("JudgedTasks", "dueOn", "closedOn")]
    [InlineData("FindTask", "dueOn", null)]
    void should_accept_dates_and_today(string query, string? from, string? to) => Validate(With(query, Field("days", from, to))).ShouldBeNull();

    [Theory]
    [InlineData("")]
    [InlineData("Days")]
    [InlineData("days-late")]
    void should_refuse_a_malformed_name(string name) => Refusal(With("Tasks", Field(name, "dueOn", null))).ShouldEqual("A computed query field needs a valid field name.");

    [Theory]
    [InlineData("changedAt")]
    [InlineData("dueState")]
    [InlineData("dueStateTone")]
    void should_refuse_a_name_in_use(string name) =>
        Refusal(With("JudgedTasks", Field(name, "dueOn", null))).ShouldEqual($"Computed query field '{name}' conflicts with a read model field, tone or another computed field.");

    [Fact]
    void should_refuse_a_repeated_name() =>
        Refusal(With("Tasks", Field("days", "dueOn", null), Field("days", "closedOn", null))).ShouldEqual("Computed query field 'days' conflicts with a read model field, tone or another computed field.");

    [Theory]
    [InlineData("changedAt")]
    [InlineData("name")]
    void should_refuse_an_operand_that_is_not_a_date(string property) =>
        Refusal(With("Tasks", Field("days", null, property))).ShouldEqual($"Computed query field 'days' needs a scalar Date field or 'today', not '{property}'.");

    [Fact]
    void should_refuse_a_collection_of_dates()
    {
        var application = query_day_differences.WithSlices(With("Tasks", Field("days", "closedOn", null)), slice => slice with
        {
            ReadModels = [.. slice.ReadModels.Select(readModel => readModel with
            {
                Properties = [.. readModel.Properties.Select(property => property.Name == "closedOn"
                    ? property with { Type = property.Type with { IsCollection = true, IsOptional = false } }
                    : property)]
            })]
        });
        Refusal(application).ShouldEqual("Computed query field 'days' needs a scalar Date field or 'today', not 'closedOn'.");
    }

    [Fact]
    void should_refuse_a_date_of_another_read_model() =>
        Refusal(With("Tasks", Field("days", "reachedOn", null))).ShouldEqual($"Computed query field 'days' date operand '{query_day_differences.Property(_application, "reachedOn")}' is unresolved.");

    [Fact]
    void should_refuse_today_on_both_sides() =>
        Refusal(With("Tasks", Field("days", null, null))).ShouldEqual("Computed query field 'days' needs at least one Date field; both operands cannot be 'today'.");

    [Theory]
    [InlineData("FindTask", SemanticQueryCardinality.One)]
    [InlineData("Tasks", SemanticQueryCardinality.ZeroOrOne)]
    void should_refuse_other_query_kinds(string name, SemanticQueryCardinality cardinality)
    {
        var application = With(name, Field("days", "dueOn", null));
        var query = query_day_differences.Query(application, name) with { Cardinality = cardinality };
        Refusal(query_day_differences.WithQuery(application, query)).ShouldEqual("Computed query fields require a collection query or a keyed query with an optional result.");
    }

    [Theory]
    [InlineData("closedOn", false)]
    [InlineData(null, true)]
    void should_accept_a_calendar_only_when_a_field_reads_today(string? to, bool accepted)
    {
        var application = With("Tasks", Field("days", "dueOn", to));
        var query = query_day_differences.Query(application, "Tasks") with { Calendar = new("Europe/Oslo", null) };
        Validate(query_day_differences.WithQuery(application, query))?.Message.ShouldEqual("A query calendar requires clock-based tones, fixed row filters or computed fields.");
        (Validate(query_day_differences.WithQuery(application, query)) is null).ShouldEqual(accepted);
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    void should_accept_an_expected_result_only_for_a_declared_number(bool declared, bool text, bool accepted)
    {
        var milestones = query_day_differences.Query(_application, "Milestones");
        var expected = new SemanticPropertyValue(SemanticQueryComputedField.ResultFieldId(milestones.Id, "days"), text ? SemanticValue.Text("4") : SemanticValue.Number(4));
        var application = query_day_differences.WithSlices(
            declared ? With("Milestones", Field("days", "reachedOn", null)) : _application,
            slice => slice with
            {
                Specifications = [.. slice.Specifications.Select(specification => specification with
                {
                    ThenQueries = [.. specification.ThenQueries.Select(query => query with
                    {
                        Results = [.. query.Results.Select(row => row with { Values = row.Values.Add(expected) })]
                    })]
                })]
            });
        (Validate(application) is null).ShouldEqual(accepted);
    }

    SemanticQueryComputedField Field(string name, string? from, string? to) =>
        new(name, query_day_differences.Operand(_application, from), query_day_differences.Operand(_application, to));

    SemanticApplication With(string query, params SemanticQueryComputedField[] fields) =>
        query_day_differences.WithQuery(_application, query_day_differences.Query(_application, query) with { ComputedFields = [.. fields] });

    string Refusal(SemanticApplication application) => Assert.IsType<InvalidSemanticContract>(Validate(application)).Message;

    Exception? Validate(SemanticApplication application) => Catch.Exception(() => SemanticModelValidator.Validate(application, _model.SemanticVersion));
}
