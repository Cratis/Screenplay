// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Api;
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticQueryRun;

public class when_filtering_by_child_collection_membership : Specification
{
    internal const string Source = """
        concept LabelTitle : String
        type TaskLabel
          label LabelTitle
        module Tasks
          feature Browsing
            slice StateView Browse
              readmodel TaskRow
                id String key
                labels TaskLabel[]
                tags LabelTitle[]
              query ListTasks => TaskRow[]
                filter label LabelTitle optional FILTER
        """;

    [Theory]
    [InlineData("labels.label", "urgent", 1)]
    [InlineData("tags", "urgent", 1)]
    [InlineData("labels.label", "missing", 0)]
    [InlineData("labels.label", "URGENT", 0)]
    [InlineData("labels.label", "", 2)]
    [InlineData("labels.label", null, 2)]
    void should_return_only_matching_tasks(string path, string? value, int count)
    {
        var model = query_filter_source.Compile(Source.Replace("FILTER", $"matching {path} contains label", StringComparison.Ordinal)).Model;
        model.SemanticVersion.Major.ShouldEqual(67u);
        var plan = SemanticExecutionPlan.Compile(model).Plan!;
        var query = plan.Queries.Values.Single();
        var readModel = model.Application.Modules.Single().Features.Single().Slices.Single().ReadModels.Single();
        var labelMember = model.Application.Types.Single().Properties.Single().Id;
        SemanticId Property(string name) => readModel.Properties.Single(property => property.Name == name).Id;
        SemanticReadModelInstance Row(string id, string label)
        {
            var key = SemanticValue.Text(id);
            var display = SemanticValue.Text(label);
            return new(readModel.Id, key,
            [
                new(Property("id"), key),
                new(Property("labels"), new SemanticArrayValue([new SemanticCompositeValue([new(labelMember, display)])])),
                new(Property("tags"), new SemanticArrayValue([display]))
            ]);
        }

        var request = new SemanticQueryRequest(query.Id, SemanticValue.Null)
        {
            Filters = value is null ? [] : [new(query.Filters.Single().Id, SemanticValue.Text(value))]
        };
        var world = SemanticWorld.Create([], [Row("one", "urgent"), Row("two", "low")]);
        var accepted = Assert.IsType<SemanticAccepted>(new SemanticEvaluator().Execute(plan, world, new(default, [], [request], []) { IsReadOnly = true }));

        var rows = accepted.Queries.Single().Results;
        rows.Length.ShouldEqual(count);
        if (count == 1) rows.Single().Key.ShouldEqual(SemanticValue.Text("one"));
    }

    [Fact]
    void should_advertise_the_membership_argument()
    {
        var model = query_filter_source.Compile(Source.Replace("FILTER", "matching labels.label contains label", StringComparison.Ordinal)).Model;

        var parameter = ApiDescription.For(model).Operations.Single().Parameters.Single(parameter => parameter.Name == "label");
        parameter.Location.ShouldEqual(ApiParameterLocation.Query);
        parameter.Required.ShouldBeFalse();
    }

    [Fact]
    void should_refuse_the_bare_filter_and_suggest_the_member_form()
    {
        var source = Source.Replace(" FILTER", string.Empty, StringComparison.Ordinal);
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Tasks"));
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument("application"), "application", "tasks.play", source);
        var compilation = new SemanticModelCompiler().Compile("Tasks", SemanticDocumentSet.Create([document], catalog));

        compilation.Value.ShouldBeNull();
        var diagnostic = Assert.Single(compilation.Diagnostics);
        diagnostic.Code.ShouldEqual("PLAY1199");
        diagnostic.Message.ShouldContain("matching labels.label contains label");
    }
}
