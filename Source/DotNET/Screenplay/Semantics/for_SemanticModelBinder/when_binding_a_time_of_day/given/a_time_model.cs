// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_a_time_of_day.given;

public class a_time_model : for_SemanticModelBinder.given.a_semantic_binder
{
    protected static string Model(string type, string declarations = "", string clause = "id not empty") => $$"""
        {{declarations}}
        module Booking
          feature Rooms
            slice StateChange Opening
              command Open
                id String identifier
                opensAt {{type}}
                validate
                  {{clause}}
                produces Opened
                  for id
                  opensAt = opensAt
              event Opened
                opensAt {{type}}
        """;

    protected static SemanticCommand CommandOf(ExecutableSemanticModel model) => model.Application.Modules.Single().Features.Single().Slices.Single().Commands.Single();

    protected static SemanticProperty OpensAt(ExecutableSemanticModel model) => CommandOf(model).Properties.Single(property => property.Name == "opensAt");
}
