// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Parsing.for_ExternalServiceValidator;

public class when_validating_capture_api_settings : Specification
{
    readonly ScreenplayCompiler _compiler = new();

    [Fact] void should_accept_a_response_path_with_url_paging_and_a_page_limit() =>
        Codes(Capture("response data.items", "paging url paging.next", "pages 20")).ShouldBeEmpty();

    [Fact] void should_accept_token_paging_with_its_parameter() => Codes(Capture("paging token meta.cursor as after")).ShouldBeEmpty();

    [Fact] void should_accept_link_paging() => Codes(Capture("paging link", "pages 3")).ShouldBeEmpty();

    [Fact] void should_accept_a_response_path_alone() => Codes(Capture("response items")).ShouldBeEmpty();

    [Fact] void should_keep_a_capture_without_the_new_settings_valid() => Codes(Capture()).ShouldBeEmpty();

    [Fact] void should_refuse_a_token_without_the_parameter_it_is_sent_as()
    {
        var diagnostic = _compiler.Compile(Capture("paging token meta.cursor")).Diagnostics.Single(candidate => candidate.Code == DiagnosticCodes.InvalidCapturePaging);
        diagnostic.Message.ShouldContain("as <parameter>");
    }

    [Theory]
    [InlineData("paging")]
    [InlineData("paging next")]
    [InlineData("paging url")]
    [InlineData("paging link extra")]
    [InlineData("paging token a.b as")]
    [InlineData("paging url a b")]
    [InlineData("paging url $.a")]
    void should_refuse_malformed_paging(string setting) => Codes(Capture(setting)).ShouldContainOnly(DiagnosticCodes.InvalidCapturePaging);

    [Theory]
    [InlineData("pages 0")]
    [InlineData("pages -1")]
    [InlineData("pages many")]
    [InlineData("pages 2.5")]
    [InlineData("pages 99999999999")]
    [InlineData("pages")]
    void should_refuse_pages_that_is_not_a_positive_whole_number(string setting) => Codes(Capture("paging link", setting)).ShouldContainOnly(DiagnosticCodes.InvalidCapturePages);

    [Theory]
    [InlineData("response")]
    [InlineData("response $.data")]
    [InlineData("response data..items")]
    [InlineData("response data.items extra")]
    void should_refuse_a_response_that_is_not_a_dotted_path(string setting) => Codes(Capture(setting)).ShouldContainOnly(DiagnosticCodes.InvalidCaptureApiResponse);

    [Fact] void should_refuse_a_repeated_response() => Codes(Capture("response a", "response b")).ShouldContainOnly(DiagnosticCodes.InvalidCaptureApiResponse);

    [Fact] void should_refuse_repeated_paging() => Codes(Capture("paging link", "paging link")).ShouldContainOnly(DiagnosticCodes.InvalidCapturePaging);

    [Fact] void should_refuse_a_repeated_page_limit() => Codes(Capture("paging link", "pages 1", "pages 2")).ShouldContainOnly(DiagnosticCodes.InvalidCapturePages);

    [Fact] void should_warn_about_a_page_limit_without_paging()
    {
        var diagnostic = _compiler.Compile(Capture("pages 5")).Diagnostics.Single(candidate => candidate.Code == DiagnosticCodes.CapturePagesWithoutPaging);
        diagnostic.Severity.ShouldEqual(DiagnosticSeverity.Warning);
    }

    [Fact] void should_refuse_the_settings_over_a_grpc_service() =>
        Codes(Capture("response items", "paging link").Replace("service CustomersApi http", "service CustomersApi grpc", StringComparison.Ordinal)).ShouldContain(DiagnosticCodes.CaptureApiSettingNotForSource);

    [Fact] void should_refuse_the_settings_on_a_source_that_is_not_an_api() =>
        Codes(Capture("response items").Replace("source api", "source webhook", StringComparison.Ordinal)).ShouldContain(DiagnosticCodes.CaptureApiSettingNotForSource);

    static string Capture(params string[] settings) => """
        service CustomersApi http

        module Sync
          feature Import
            slice Translate PullCustomers
              capture PullCustomers
                source api
                  api CustomersApi
                  route /customers
                  poll 5m

        """ + string.Concat(settings.Select(setting => $"          {setting}\n")) + """
                key id
                map
                  name = name
                append CustomerSynced
                  when name
                    name = $.name
              event CustomerSynced
                name String

        """;

    string[] Codes(string source) => [.. _compiler.Compile(source).Diagnostics.Where(diagnostic => diagnostic.Severity != DiagnosticSeverity.Information && diagnostic.Code != DiagnosticCodes.UnusedExternalService).Select(diagnostic => diagnostic.Code)];
}
