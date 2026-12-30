// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Environments.for_EnvironmentRequirements;

public class when_a_model_uses_stored_secrets : Specification
{
    const string Source =
        """
        service CustomersApi http
          allow writes
          operation PutCustomer upsert PUT /customers/{key}
            header X-Api-Key secret "customers-api-key"
            body token secret "customer-{key}-token"
          operation PostAudit upsert POST /audit/{key}
            header X-Api-Key secret "customers-api-key"
          operation GetCustomer read GET /customers/{key}
            header X-Tenant "acme"

        service Unused http
          managed identity scope "api://x/.default"
        """;

    EnvironmentRequirements _requirements;

    void Because() => _requirements = EnvironmentRequirements.For(new ScreenplayCompiler().Parse(Source).Value!);

    EnvironmentKey[] StoredSecrets() => [.. _requirements.Keys.Where(key => key.Source == EnvironmentKeySource.StoredSecret)];

    [Fact] void should_list_each_stored_secret_name_once() => StoredSecrets().Select(key => key.Key).ShouldContainOnly("storedSecrets.customers-api-key", "storedSecrets.customer-{key}-token");

    [Fact] void should_mark_every_stored_secret_as_a_secret() => StoredSecrets().All(key => key.IsSecret).ShouldBeTrue();

    [Fact] void should_make_every_stored_secret_required() => StoredSecrets().Any(key => key.IsOptional).ShouldBeFalse();

    [Fact] void should_own_the_key_by_the_service() => StoredSecrets().Select(key => key.Owner).Distinct().ShouldContainOnly("CustomersApi");

    [Fact] void should_say_a_per_instance_secret_is_needed_per_instance() => StoredSecrets().Single(key => key.Key.Contains("{key}", StringComparison.Ordinal)).Description.ShouldContain("per instance");

    [Fact] void should_list_stored_secrets_among_the_secrets() => _requirements.Secrets.Count().ShouldEqual(2);

    [Fact] void should_need_nothing_for_a_literal_header_or_a_managed_identity() => _requirements.Keys.Length.ShouldEqual(2);
}
