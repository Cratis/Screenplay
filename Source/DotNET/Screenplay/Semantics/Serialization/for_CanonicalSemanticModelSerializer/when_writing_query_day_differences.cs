// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_writing_query_day_differences : Specification
{
    Exception? _validation;
    Exception? _writing;

    void Because()
    {
        var model = query_filter_source.Compile("""
            module Work
              feature Tasks
                slice StateView Browse
                  readmodel Task
                    name String key
                    dueOn Date
                  query Tasks => Task[]
            """).Model;
        var module = model.Application.Modules.Single();
        var feature = module.Features.Single();
        var slice = feature.Slices.Single();
        var dueOn = slice.ReadModels.Single().Properties.Single(property => property.Name == "dueOn").Id;
        var query = slice.Queries.Single() with { ComputedFields = [new("daysLate", new(dueOn), new(null))] };
        var application = model.Application with
        {
            Modules = [module with { Features = [feature with { Slices = [slice with { Queries = [query] }] }] }]
        };
        _validation = Catch.Exception(() => SemanticModelValidator.Validate(application, model.SemanticVersion));
        _writing = Catch.Exception(() => ExecutableSemanticModel.Create(model.LanguageVersion, model.SemanticVersion, application));
    }

    [Fact] void should_accept_the_graph() => _validation.ShouldBeNull();
    [Fact] void should_refuse_to_drop_the_field() => _writing!.Message.ShouldEqual("Query 'Tasks' has computed fields, which no supported executable model (ESM) version can carry yet (#1600).");
}
