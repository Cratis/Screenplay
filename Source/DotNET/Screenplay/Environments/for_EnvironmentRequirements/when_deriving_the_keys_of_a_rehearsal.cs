// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Environments.for_EnvironmentRequirements;

public class when_deriving_the_keys_of_a_rehearsal : Specification
{
    const string Source =
        """
        rehearsal Staging
          description "Against partners' test systems"

        secret PartnerKey
        secret PartnerSandboxKey

        system PartnerApi
          extension "partner"
          setting baseUrl = "https://api.partner.com"
          setting baseUrl in Staging = "https://sandbox.partner.com"
          setting apiKey from secret PartnerKey
          setting apiKey in Staging from secret PartnerSandboxKey
        """;

    EnvironmentRequirements _requirements;

    void Because() => _requirements = EnvironmentRequirements.For(
        new ScreenplayCompiler().Compile(Source).Value!,
        [new ExtensionConfigurationContract("partner", [new("baseUrl", false), new("apiKey", true), new("region", false)])]);

    EnvironmentKey[] RehearsalKeys => [.. _requirements.Keys.Where(_ => _.Source == EnvironmentKeySource.RehearsalSetting)];

    [Fact] void should_list_only_the_settings_the_rehearsal_does_not_give_a_value() => RehearsalKeys.Select(_ => _.Key).ShouldContainOnly("rehearsals.Staging.systems.PartnerApi.region");
    [Fact] void should_make_the_rehearsal_key_optional() => RehearsalKeys.Single().IsOptional.ShouldBeTrue();
    [Fact] void should_fall_back_to_the_production_key() => RehearsalKeys.Single().FallsBackTo.ShouldEqual("systems.PartnerApi.region");
    [Fact] void should_still_need_the_production_key() => _requirements.Keys.Select(_ => _.Key).ShouldContain("systems.PartnerApi.region");
    [Fact] void should_keep_production_keys_required() => _requirements.Keys.Where(_ => _.Source != EnvironmentKeySource.RehearsalSetting).All(_ => !_.IsOptional).ShouldBeTrue();
}
