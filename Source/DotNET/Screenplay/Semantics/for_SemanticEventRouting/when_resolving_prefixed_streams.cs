// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticEventRouting;

public class when_resolving_prefixed_streams : Specification
{
    static readonly SemanticEventStream Stream = new(default, "Stream", "first")
    {
        StreamIdType = SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Text),
        StreamIdPrefix = "p:"
    };
    static readonly SemanticEventSource Source = new(default, "Source", "source", [Stream]);

    [Fact]
    void should_keep_equal_stored_ids_on_distinct_streams_separate()
    {
        SemanticEventRouting.TryFormat(Source, Stream, SemanticValue.Text("key"), [], [], out var first, out _).ShouldBeTrue();
        SemanticEventRouting.TryFormat(Source, Stream with { StreamKind = "second" }, SemanticValue.Text("key"), [], [], out var second, out _).ShouldBeTrue();
        first.ShouldEqual(new SemanticEventRoute("source", "first", "p:key"));
        second.ShouldEqual(new SemanticEventRoute("source", "second", "p:key"));
    }

    [Fact]
    void should_never_format_or_decode_a_prefix_for_an_unkeyed_stream()
    {
        var unkeyed = Stream with { StreamIdType = null };
        SemanticEventRouting.TryFormat(Source, unkeyed, null, [], [], out var route, out var formatFailure).ShouldBeFalse();
        route.ShouldBeNull();
        formatFailure.ShouldEqual(StreamIdFormatFailure.Arity);
        SemanticEventRouting.TryDecode(unkeyed, "p:", [], out var parts, out var decodeFailure).ShouldBeFalse();
        parts.ShouldBeNull();
        decodeFailure.ShouldEqual(StreamIdFormatFailure.Arity);
    }
}
