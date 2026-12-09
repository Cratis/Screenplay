// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticEvaluator;

public class when_replaying_null_projection_template_values : Specification
{
    [Fact]
    void should_render_null_as_empty_text()
    {
        var model = query_filter_source.Compile(
            """
            module Contacts
              feature Registration
                slice StateChange Register
                  event Registered
                    firstName String
                    lastName String optional
                slice StateView Browse
                  readmodel Contact
                    id String key
                    label String
                  projection Contacts => Contact
                    from Registered
                      label = `${firstName} ${lastName}`
            """).Model;
        var plan = SemanticExecutionPlan.Compile(model).Plan!;
        var registered = plan.Events.Values.Single();
        var values = new Dictionary<string, SemanticValue>(StringComparer.Ordinal)
        {
            ["firstName"] = SemanticValue.Text("Grace"),
            ["lastName"] = SemanticValue.Null
        };
        var source = SemanticValue.Text("contact");
        var fact = new SemanticFact(registered.Id, source, [.. registered.Properties.Select(property => new SemanticPropertyValue(property.Id, values[property.Name]))])
        {
            Context = new(new(SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Text), source))
        };

        var result = new SemanticEvaluator().EstablishWorld(plan, [fact]);

        result.ShouldBeOfExactType<SemanticAccepted>();
        result.World.ReadModels.Single().Values.ShouldContain(value => value.Value == SemanticValue.Text("Grace "));
    }
}
