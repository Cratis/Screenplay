// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing.for_ServiceParser.given;

namespace Cratis.Screenplay.Parsing.for_ExternalServiceValidator;

public class when_validating_service_secrets_and_managed_identity : Specification
{
    readonly ScreenplayCompiler _compiler = new();

    [Fact] void should_accept_a_header_and_a_body_value_from_stored_secrets() =>
        Codes(WithOperationLines("    header X-Api-Key secret \"customers-api-key\"\n    body token secret \"customer-{key}-token\"\n")).ShouldBeEmpty();

    [Fact] void should_accept_a_managed_identity() => Codes(Replace("  allow writes\n", "  allow writes\n  managed identity scope \"api://x/.default\" client \"abc\"\n")).ShouldBeEmpty();

    [Fact] void should_refuse_an_empty_stored_secret_name() =>
        Codes(WithOperationLines("    header X-Api-Key secret \"\"\n")).ShouldContainOnly(DiagnosticCodes.InvalidStoredSecretName);

    [Fact] void should_refuse_a_stored_secret_name_with_characters_it_cannot_hold() =>
        Codes(WithOperationLines("    header X-Api-Key secret \"my secret!\"\n")).ShouldContainOnly(DiagnosticCodes.InvalidStoredSecretName);

    [Fact] void should_refuse_a_body_secret_with_an_empty_name() =>
        Codes(WithOperationLines("    body token secret \" \"\n")).ShouldContainOnly(DiagnosticCodes.InvalidStoredSecretName);

    [Theory]
    [InlineData("customer-{id}-token")]
    [InlineData("customer-{key-token")]
    [InlineData("customer-}-token")]
    [InlineData("{key}-{key}")]
    void should_refuse_a_misused_placeholder(string name) =>
        Codes(WithOperationLines($"    body token secret \"{name}\"\n")).ShouldContainOnly(DiagnosticCodes.InvalidStoredSecretKeyPlaceholder);

    [Fact] void should_accept_the_key_placeholder_anywhere_in_the_name() =>
        Codes(WithOperationLines("    header X-Api-Key secret \"{key}/token\"\n")).ShouldBeEmpty();

    [Fact] void should_retire_an_environment_value_in_a_header() =>
        Codes(WithOperationLines("    header X-Api-Key \"{env:CUSTOMERS_KEY}\"\n")).ShouldContainOnly(DiagnosticCodes.RetiredExternalServiceEnvironmentValue);

    [Fact] void should_retire_an_environment_value_in_a_route() =>
        Codes(Replace("PUT /customers/{key}", "PUT /customers/{key}/{env:TENANT}")).ShouldContainOnly(DiagnosticCodes.RetiredExternalServiceEnvironmentValue);

    [Fact] void should_retire_an_environment_value_where_a_secret_name_is_expected() =>
        Codes(WithOperationLines("    header X-Api-Key secret \"{env:CUSTOMERS_KEY}\"\n")).ShouldContainOnly(DiagnosticCodes.RetiredExternalServiceEnvironmentValue);

    [Fact] void should_point_an_environment_value_to_its_replacements()
    {
        var diagnostic = _compiler.Compile(WithOperationLines("    header X-Api-Key \"{env:CUSTOMERS_KEY}\"\n")).Diagnostics.Single(candidate => candidate.Code == DiagnosticCodes.RetiredExternalServiceEnvironmentValue);
        diagnostic.Severity.ShouldEqual(DiagnosticSeverity.Error);
        diagnostic.Message.ShouldContain("fixed value or a stored secret");
        diagnostic.Message.ShouldContain("X-Api-Key");
    }

    [Fact] void should_not_fail_to_parse_a_retired_environment_value() =>
        _compiler.Parse(WithOperationLines("    header X-Api-Key \"{env:CUSTOMERS_KEY}\"\n")).Diagnostics.ShouldBeEmpty();

    [Fact] void should_refuse_an_empty_managed_identity_scope() =>
        Codes(Replace("  allow writes\n", "  allow writes\n  managed identity scope \"\"\n")).ShouldContainOnly(DiagnosticCodes.InvalidExternalService);

    [Fact] void should_refuse_an_empty_managed_identity_client() =>
        Codes(Replace("  allow writes\n", "  allow writes\n  managed identity scope \"s\" client \"\"\n")).ShouldContainOnly(DiagnosticCodes.InvalidExternalService);

    [Fact] void should_refuse_a_body_secret_on_an_operation_without_a_body() =>
        Codes(external_service_documents.Http().Replace("    body none\n", "    body none\n    body token secret \"t\"\n", StringComparison.Ordinal)).ShouldContainOnly(DiagnosticCodes.InvalidExternalService);

    [Fact] void should_refuse_the_same_body_property_twice() =>
        Codes(WithOperationLines("    body token secret \"a\"\n    body token secret \"b\"\n")).ShouldContainOnly(DiagnosticCodes.InvalidExternalService);

    string WithOperationLines(string lines) => Replace("    header X-Tenant \"acme\"\n", "    header X-Tenant \"acme\"\n" + lines);

    string Replace(string find, string with) => external_service_documents.Http().Replace(find, with, StringComparison.Ordinal);

    string[] Codes(string source) => [.. _compiler.Compile(source).Diagnostics.Where(diagnostic => diagnostic.Severity != DiagnosticSeverity.Information).Select(diagnostic => diagnostic.Code)];
}
