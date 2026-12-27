// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Comparison;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_lifecycles.given;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_ExecutableSemanticModelScope;

// A v73 model carries workflows without the identities v76 adds, so the excerpt can go below v73 as well.
public class when_selecting_a_module_of_an_earlier_model_with_a_workflow : Specification
{
    const string IntervalConstraint = """
        module Work
          feature Reservations
            slice StateChange MakeBooking
              command MakeBooking
                bookingId Uuid identifier
                startsAt DateTime
                lengthMinutes Int
                resourceId String
                produces BookingMade
                  for bookingId
                  startsAt = startsAt
                  lengthMinutes = lengthMinutes
                  resourceId = resourceId
              event BookingMade
                startsAt DateTime
                lengthMinutes Int
                resourceId String
              constraint MakeBookingAvailability
                no overlap startsAt for lengthMinutes minutes on BookingMade per resourceId
        """;

    ExecutableSemanticModel _model;
    ExecutableSemanticModel _scoped;

    void Establish()
    {
        var current = ComparedModel.FromSources("Scopes", new Dictionary<string, string> { ["application.play"] = $"{a_lifecycle_source.Source}\n{IntervalConstraint}\n" }).Workspace.Compilation.Value!.Model!;
        _model = SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(ExecutableSemanticModel.Create(new LanguageVersion(73, 0), SemanticVersion.V73, current.Application)));
    }

    void Because() => _scoped = SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(ExecutableSemanticModelScope.Select(_model, "Billing")));

    [Fact] void should_leave_the_version_that_requires_an_interval_constraint() => _scoped.SemanticVersion.IsAtLeast(SemanticVersion.V73).ShouldBeFalse();
    [Fact] void should_keep_the_workflows() => _scoped.Application.Workflows.Select(workflow => workflow.Name).ShouldContainOnly(_model.Application.Workflows.Select(workflow => workflow.Name));
    [Fact] void should_keep_only_the_selected_module() => _scoped.Application.Modules.Single().Name.ShouldEqual("Billing");
}
