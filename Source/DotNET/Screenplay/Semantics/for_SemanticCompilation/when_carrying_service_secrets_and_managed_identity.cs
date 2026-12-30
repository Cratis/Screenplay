// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Parsing.for_ServiceParser.given;

namespace Cratis.Screenplay.Semantics.for_SemanticCompilation;

public class when_carrying_service_secrets_and_managed_identity : for_SemanticModelBinder.given.a_semantic_binder
{
    CompilationResult<SemanticCompilation> _secret = null!;
    CompilationResult<SemanticCompilation> _plain = null!;

    void Because()
    {
        _secret = Bind(external_service_documents.Http()
            .Replace("  allow writes\n", "  allow writes\n  managed identity scope \"api://x/.default\" client \"abc\"\n", StringComparison.Ordinal)
            .Replace("    header X-Tenant \"acme\"\n", "    header X-Tenant \"acme\"\n    header X-Api-Key secret \"customers-api-key\"\n    body token secret \"customer-{key}-token\"\n", StringComparison.Ordinal));
        _plain = Bind(external_service_documents.Http());
    }

    SemanticServiceOperation Put => _secret.Value!.ExternalServices.Single().Operations[0];

    [Fact] void should_bind() => _secret.Success.ShouldBeTrue();

    [Fact] void should_carry_the_secret_name_of_a_header() => Put.SecretHeaders["X-Api-Key"].ShouldEqual("customers-api-key");

    [Fact] void should_keep_a_secret_header_out_of_the_literal_headers() => Put.Headers.Keys.ShouldContainOnly("X-Tenant");

    [Fact] void should_carry_the_secret_name_of_a_body_value() => Put.BodySecrets["token"].ShouldEqual("customer-{key}-token");

    [Fact] void should_carry_the_managed_identity_without_a_secret()
    {
        var identity = _secret.Value!.ExternalServices.Single().ManagedIdentity!;
        identity.Scope.ShouldEqual("api://x/.default");
        identity.ClientId.ShouldEqual("abc");
    }

    [Fact] void should_carry_nothing_for_a_service_without_them()
    {
        _plain.Value!.ExternalServices.Single().ManagedIdentity.ShouldBeNull();
        _plain.Value!.ExternalServices.Single().Operations[0].SecretHeaders.ShouldBeEmpty();
        _plain.Value!.ExternalServices.Single().Operations[0].BodySecrets.ShouldBeEmpty();
    }

    [Fact] void should_list_the_stored_secret_names_in_the_environment() =>
        _secret.Value!.Environment.Keys.Where(key => key.Source == Environments.EnvironmentKeySource.StoredSecret).Select(key => key.Key).ShouldContainOnly("storedSecrets.customers-api-key", "storedSecrets.customer-{key}-token");
}
