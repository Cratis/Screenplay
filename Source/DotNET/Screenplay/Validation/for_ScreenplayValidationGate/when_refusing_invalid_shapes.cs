// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Validation.for_ScreenplayValidationGate;

public class when_refusing_invalid_shapes : given.a_gate_file
{
    ValidationGateReadResult[] _results;

    void Because()
    {
        string[] shapes =
        [
            "{", "[]", "null", /*lang=json,strict*/ "{\"validation\":null}", /*lang=json,strict*/ "{\"validation\":[]}",
            /*lang=json,strict*/
                                 "{\"unknown\":true}", /*lang=json,strict*/ "{\"$schema\":2}", /*lang=json,strict*/ "{\"validation\":{\"unknown\":true}}",
            /*lang=json,strict*/
                                 "{\"validation\":{},\"validation\":{}}", /*lang=json,strict*/ "{\"$schema\":\"a\",\"$schema\":\"b\"}",
            /*lang=json,strict*/
                                 "{\"validation\":{\"scope\":\"M\",\"scope\":\"F\"}}", /*lang=json,strict*/ "{\"validation\":{\"scope\":\"M\",\"sc\\u006fpe\":\"F\"}}",
            /*lang=json,strict*/
                                 "{\"validation\":{\"checks\":\"all\"}}", /*lang=json,strict*/ "{\"validation\":{\"checks\":[1]}}",
            /*lang=json,strict*/
                                 "{\"validation\":{\"checks\":[\"navigation,query-keys\"]}}", /*lang=json,strict*/ "{\"validation\":{\"checks\":[\"PLAY9999\"]}}",
            /*lang=json,strict*/
                                 "{\"validation\":{\"checks\":[\"typo\"]}}", /*lang=json,strict*/ "{\"validation\":{\"checks\":[null]}}",
            /*lang=json,strict*/
                                 "{\"validation\":{\"warningsAsErrors\":\"true\"}}", /*lang=json,strict*/ "{\"validation\":{\"warningsAsErrors\":null}}",
            /*lang=json,strict*/
                                 "{\"validation\":{\"scope\":false}}", /*lang=json,strict*/ "{\"validation\":{\"scope\":\" \"}}", /*lang=json,strict*/ "{\"validation\":{\"scope\":\"-bad\"}}",
            /*lang=json,strict*/
                                 "{\"validation\":{\"openQuestions\":\"ignore\"}}", /*lang=json,strict*/ "{\"validation\":{\"openQuestions\":true}}",
            /*lang=json*/
                          "{\"validation\":{\"checks\":[]},}", "{/* comment */}", "{} {}"
        ];
        _results = [.. shapes.Select(shape =>
        {
            File.WriteAllText(GatePath, shape);
            return ScreenplayValidationGate.Read(Root);
        })];
    }

    [Fact] void should_refuse_all_invalid_shapes() => _results.All(result => result.Failure.Kind == ValidationGateFailureKind.Invalid).ShouldBeTrue();
    [Fact] void should_never_return_a_partial_declaration() => _results.All(result => result.Declaration is null).ShouldBeTrue();
    [Fact] void should_locate_every_refusal() => _results.All(result => result.Failure.Path == GatePath && result.Failure.Line > 0 && result.Failure.Column > 0).ShouldBeTrue();
    [Fact] void should_name_every_reason() => _results.All(result => !string.IsNullOrWhiteSpace(result.Failure.Reason)).ShouldBeTrue();
}
