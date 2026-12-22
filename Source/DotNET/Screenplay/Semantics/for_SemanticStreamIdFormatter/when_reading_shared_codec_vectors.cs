// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.for_SemanticStreamIdFormatter;

public class when_reading_shared_codec_vectors : Specification
{
    [Fact]
    void should_hold_the_portable_codec_to_shared_vectors_under_noninvariant_culture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nb-NO");
            var vectors = Vectors();
            foreach (var vector in vectors.GetProperty("scalars").EnumerateArray())
            {
                var input = Input(vector);
                var kind = Kind(vector.GetProperty("kind").GetString()!);
                var expected = vector.TryGetProperty("canonical", out var canonical) ? canonical.GetString() : null;
                var expectedFailure = vector.TryGetProperty("failure", out var refused) ? Enum.Parse<StreamIdFormatFailure>(refused.GetString()!) : StreamIdFormatFailure.None;
                string? formatted;
                StreamIdFormatFailure failure;
                var valid = kind switch
                {
                    StreamIdScalarKind.Text => SemanticStreamIdFormatter.TryFormatText(input, out formatted, out failure),
                    StreamIdScalarKind.Uuid => SemanticStreamIdFormatter.TryFormatUuidText(input, out formatted, out failure),
                    _ => input.Contains('.') ? SemanticStreamIdFormatter.TryFormatInteger(double.Parse(input, CultureInfo.InvariantCulture), out formatted, out failure)
                        : SemanticStreamIdFormatter.TryFormatInteger(BigInteger.Parse(input, CultureInfo.InvariantCulture), vector.GetProperty("doubleBound").GetBoolean(), out formatted, out failure)
                };
                valid.ShouldEqual(expected is not null);
                formatted.ShouldEqual(expected);
                failure.ShouldEqual(expectedFailure);
                if (kind == StreamIdScalarKind.WholeNumber && vector.GetProperty("doubleBound").GetBoolean())
                {
                    SemanticStreamIdFormatter.TryFormatInteger(double.Parse(input, CultureInfo.InvariantCulture), out formatted, out failure).ShouldEqual(valid);
                    formatted.ShouldEqual(expected);
                    failure.ShouldEqual(expectedFailure);
                }
            }
            foreach (var vector in vectors.GetProperty("composites").EnumerateArray())
            {
                var parts = vector.GetProperty("parts").EnumerateArray().Select(value => value.GetString()!).ToArray();
                var encoded = vector.GetProperty("encoded").GetString()!;
                SemanticStreamIdFormatter.EncodeComposite(parts).ShouldEqual(encoded);
                SemanticStreamIdFormatter.TryDecodeComposite(encoded, Kinds(vector), out var decoded, out var failure).ShouldBeTrue();
                decoded!.ToArray().ShouldEqual(parts);
                failure.ShouldEqual(StreamIdFormatFailure.None);
                SemanticStreamIdFormatter.EncodeComposite(decoded!).ShouldEqual(encoded);
            }
            foreach (var vector in vectors.GetProperty("decode").EnumerateArray())
            {
                SemanticStreamIdFormatter.TryDecodeComposite(Input(vector), Kinds(vector), out var parts, out var failure).ShouldBeFalse();
                parts.ShouldBeNull();
                failure.ShouldEqual(Enum.Parse<StreamIdFormatFailure>(vector.GetProperty("failure").GetString()!));
            }
            foreach (var message in vectors.GetProperty("messages").EnumerateObject()) SemanticStreamIdFormatter.FailureMessage(Enum.Parse<StreamIdFormatFailure>(message.Name)).ShouldEqual(message.Value.GetString());
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    void should_allow_exact_mode_decoding_and_refuse_nonfinite_integers()
    {
        SemanticStreamIdFormatter.TryDecodeComposite("9007199254740993|b", [StreamIdScalarKind.WholeNumber, StreamIdScalarKind.Text], out var parts, out _, false).ShouldBeTrue();
        parts![0].ShouldEqual("9007199254740993");
        foreach (var value in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            SemanticStreamIdFormatter.TryFormatInteger(value, out _, out var failure).ShouldBeFalse();
            failure.ShouldEqual(StreamIdFormatFailure.NotIntegral);
        }
    }

    [Fact]
    void should_format_and_decode_prefixed_stream_ids_from_shared_vectors()
    {
        var id = SemanticId.Create(SemanticAddress.ForConcept(ApplicationIdentity.Create("Codec"), "Key"));
        var concepts = ImmutableArray.Create(new SemanticConcept(id, "Key", SemanticPrimitiveType.WholeNumber, [], []));
        var source = new SemanticEventSource(default, "Source", "source", []);
        foreach (var vector in Vectors().GetProperty("prefixed").EnumerateArray())
        {
            var kinds = Kinds(vector);
            var names = Enumerable.Range(0, kinds.Length).Select(index => $"part{index}").ToArray();
            var stream = new SemanticEventStream(default, "Stream", "stream")
            {
                StreamIdType = kinds.Length == 1 ? Type(kinds[0], id) : null,
                StreamIdParts = kinds.Length == 1 ? [] : [.. kinds.Select((kind, index) => new SemanticStreamIdPart(names[index], Type(kind, id)))],
                StreamIdPrefix = vector.GetProperty("prefix").GetString()
            };
            var stored = vector.GetProperty("stored").GetString()!;
            if (vector.TryGetProperty("keys", out var keys))
            {
                var values = keys.EnumerateArray().Select((key, index) => kinds[index] == StreamIdScalarKind.WholeNumber
                    ? SemanticValue.Number(decimal.Parse(key.GetString()!, CultureInfo.InvariantCulture))
                    : SemanticValue.Text(key.GetString()!)).ToArray();
                ImmutableArray<SemanticFixtureRoutePart> parts = kinds.Length == 1 ? []
                    : [.. values.Select((value, index) => new SemanticFixtureRoutePart(names[index], value))];
                var expected = Failure(vector, "formatFailure");
                SemanticEventRouting.TryFormat(source, stream, kinds.Length == 1 ? values[0] : null, parts, concepts, out var route, out var failure)
                    .ShouldEqual(expected == StreamIdFormatFailure.None);
                (route?.StreamId).ShouldEqual(expected == StreamIdFormatFailure.None ? stored : null);
                failure.ShouldEqual(expected);
            }
            var expectedDecode = Failure(vector, "decodeFailure");
            SemanticEventRouting.TryDecode(stream, stored, concepts, out var decoded, out var decodeFailure).ShouldEqual(expectedDecode == StreamIdFormatFailure.None);
            decodeFailure.ShouldEqual(expectedDecode);
            if (expectedDecode == StreamIdFormatFailure.None)
                decoded!.ToArray().ShouldEqual(vector.GetProperty("decoded").EnumerateArray().Select(value => value.GetString()!).ToArray());
            else
                decoded.ShouldBeNull();
        }
    }

    static SemanticTypeReference Type(StreamIdScalarKind kind, SemanticId integer) => kind switch
    {
        StreamIdScalarKind.Uuid => SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Uuid),
        StreamIdScalarKind.WholeNumber => SemanticTypeReference.ForConcept(integer),
        _ => SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Text)
    };

    static StreamIdFormatFailure Failure(JsonElement vector, string member) => vector.TryGetProperty(member, out var failure)
        ? Enum.Parse<StreamIdFormatFailure>(failure.GetString()!) : StreamIdFormatFailure.None;

    static string Input(JsonElement vector) => vector.TryGetProperty("input", out var value) ? value.GetString()!
        : new string([.. vector.GetProperty("utf16").EnumerateArray().Select(unit => (char)int.Parse(unit.GetString()!, NumberStyles.HexNumber, CultureInfo.InvariantCulture))]);
    static StreamIdScalarKind Kind(string kind) => kind switch { "String" => StreamIdScalarKind.Text, "Uuid" => StreamIdScalarKind.Uuid, _ => StreamIdScalarKind.WholeNumber };
    static StreamIdScalarKind[] Kinds(JsonElement vector) => [.. vector.GetProperty("kinds").EnumerateArray().Select(value => Kind(value.GetString()!))];

    static JsonElement Vectors([CallerFilePath] string path = "")
    {
        var root = Directory.GetParent(path);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "AGENTS.md"))) root = root.Parent;
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(root!.FullName, "Source", "Screenplay", "Compiler", "Conformance", "stream-id-codec.json")));

        return document.RootElement.Clone();
    }
}
