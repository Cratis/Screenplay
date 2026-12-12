// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Tool.for_EnvironmentCommand;

public class when_listing_the_keys_of_a_rehearsal_as_json : given.a_model_with_a_rehearsal
{
    int _exitCode;
    JsonElement _apiKey;

    void Because()
    {
        _exitCode = ToolCommands.Run(["environment", Root, "--format", "json"], Output, Error);
        using var report = JsonDocument.Parse(Output.ToString());
        _apiKey = report.RootElement.GetProperty("keys").EnumerateArray().Single(key => key.GetProperty("key").GetString() == "rehearsals.Staging.systems.PartnerApi.apiKey").Clone();
    }

    [Fact] void should_succeed() => _exitCode.ShouldEqual(0);
    [Fact] void should_mark_the_key_optional() => _apiKey.GetProperty("optional").GetBoolean().ShouldBeTrue();
    [Fact] void should_name_the_fallback() => _apiKey.GetProperty("fallsBackTo").GetString().ShouldEqual("secrets.PartnerKey");
    [Fact] void should_name_the_rehearsal_as_the_owner() => _apiKey.GetProperty("owner").GetString().ShouldEqual("Staging");
}
