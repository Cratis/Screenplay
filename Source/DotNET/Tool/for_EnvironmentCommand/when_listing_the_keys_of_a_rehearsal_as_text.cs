// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool.for_EnvironmentCommand;

public class when_listing_the_keys_of_a_rehearsal_as_text : given.a_model_with_a_rehearsal
{
    int _exitCode;

    void Because() => _exitCode = ToolCommands.Run(["environment", Root], Output, Error);

    string[] Lines => Output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    [Fact] void should_succeed() => _exitCode.ShouldEqual(0);
    [Fact] void should_list_the_rehearsal_key_as_optional_with_its_fallback() => Lines.ShouldContain("rehearsals.Staging.systems.PartnerApi.apiKey  (secret, optional, falls back to secrets.PartnerKey)");
    [Fact] void should_not_list_a_setting_the_model_gives_a_value_in_the_rehearsal() => Lines.Any(line => line.StartsWith("rehearsals.Staging.systems.PartnerApi.baseUrl", StringComparison.Ordinal)).ShouldBeFalse();
}
