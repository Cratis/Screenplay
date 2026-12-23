// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Execution;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_a_time_of_day;

public class in_graph_handler_keys : for_SemanticModelBinder.given.a_semantic_binder
{
    const string Source = """
        command reads protected
        module Booking
          feature Rooms
            slice StateView Overview
              event Opened
                name String
              graph Rooms
                node Room
                  opensAt Time key
                  name String optional
                edge FOLLOWS source Room target Room identified by slot
                  slot Time
              projection BuildRooms => graph Rooms
                node Room
                  from Opened key "{0}"
                    name = name
                edge FOLLOWS
                  from Opened source "{0}" target "{0}" identified by "{0}"
                    slot = "{0}"
              specification Opening
                when append Opened
                  for "6fa459ea-ee8a-4ca4-894e-db77e160355e"
                  name = "Morning"
                then graph Rooms
                  has node Room "08:30"
                    name = "Morning"
                  has edge FOLLOWS from "08:30" to "08:30" identified by "08:30"
        """;

    static string With(string literal) => Source.Replace("{0}", literal, StringComparison.Ordinal);

    [Fact]
    void should_match_the_short_spelling_across_handlers_and_specifications()
    {
        var model = Bind(With("08:30")).Value!.Model;

        SemanticGraphRunner.RunAll(model).Single().Failures.ShouldBeEmpty();
    }

    [Fact]
    void should_refuse_a_key_that_is_not_a_time_of_day() => Bind(With("24:00")).Success.ShouldBeFalse();
}
