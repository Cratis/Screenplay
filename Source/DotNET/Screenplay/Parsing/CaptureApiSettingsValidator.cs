// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Validates the <c>response</c>, <c>paging</c> and <c>pages</c> settings of a <c>source api</c> capture: where the list
/// is in each response, how to reach the next page, and how many pages a poll follows at most.
/// </summary>
internal static partial class CaptureApiSettingsValidator
{
    const string ResponseSetting = "response";
    const string PagingSetting = "paging";
    const string PagesSetting = "pages";
    static readonly string[] _settings = [ResponseSetting, PagingSetting, PagesSetting];

    internal static void Validate(CaptureSyntax capture, IReadOnlyDictionary<string, ServiceSyntax> services, ParserContext context)
    {
        if (capture.Source is not { } source) return;
        var settings = source.Settings.Where(setting => _settings.Contains(setting.Name, StringComparer.Ordinal)).ToList();
        if (settings.Count == 0) return;

        if (source.Kind != "api")
        {
            foreach (var setting in settings)
            {
                context.Error(DiagnosticCodes.CaptureApiSettingNotForSource, $"'{setting.Name}' belongs to 'source api', but capture '{capture.Name}' reads from 'source {source.Kind}'", setting.Location);
            }

            return;
        }

        var api = source.Settings.FirstOrDefault(setting => setting.Name == "api");
        if (api is not null && services.TryGetValue(api.Value, out var service) && service.Protocol == ServiceProtocol.Grpc)
        {
            foreach (var setting in settings)
            {
                context.Error(DiagnosticCodes.CaptureApiSettingNotForSource, $"'{setting.Name}' applies to HTTP services, but capture '{capture.Name}' reads gRPC service '{service.Name}', whose method returns its messages as they are", setting.Location);
            }

            return;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var setting in settings)
        {
            var repeated = !seen.Add(setting.Name);
            switch (setting.Name)
            {
                case ResponseSetting:
                    if (repeated) context.Error(DiagnosticCodes.InvalidCaptureApiResponse, $"Capture '{capture.Name}' states 'response' more than once", setting.Location);
                    else if (!PathRegex().IsMatch(setting.Value)) context.Error(DiagnosticCodes.InvalidCaptureApiResponse, $"Invalid 'response {setting.Value}' - expected a dot-separated path such as 'response data.items'", setting.Location);
                    break;
                case PagingSetting:
                    if (repeated) context.Error(DiagnosticCodes.InvalidCapturePaging, $"Capture '{capture.Name}' states 'paging' more than once", setting.Location);
                    else ValidatePaging(setting, context);
                    break;
                default:
                    if (repeated) context.Error(DiagnosticCodes.InvalidCapturePages, $"Capture '{capture.Name}' states 'pages' more than once", setting.Location);
                    else if (!int.TryParse(setting.Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var pages) || pages < 1) context.Error(DiagnosticCodes.InvalidCapturePages, $"Invalid 'pages {setting.Value}' - expected a whole number of one or more", setting.Location);
                    break;
            }
        }

        if (seen.Contains(PagesSetting) && !seen.Contains(PagingSetting))
        {
            context.Warning(DiagnosticCodes.CapturePagesWithoutPaging, $"Capture '{capture.Name}' limits 'pages' but states no 'paging', so there is no next page to limit", settings.First(setting => setting.Name == PagesSetting).Location);
        }
    }

    static void ValidatePaging(CaptureSourceSettingSyntax setting, ParserContext context)
    {
        if (setting.Value == "link") return;
        switch (setting.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            case ["url", var path] when PathRegex().IsMatch(path):
                return;
            case ["token", var path, "as", var parameter] when PathRegex().IsMatch(path) && ParameterRegex().IsMatch(parameter):
                return;
            case ["token", var path] when PathRegex().IsMatch(path):
                context.Error(DiagnosticCodes.InvalidCapturePaging, $"'paging token {path}' needs the query parameter the token is sent as - write 'paging token {path} as <parameter>'", setting.Location);
                return;
            default:
                context.Error(DiagnosticCodes.InvalidCapturePaging, $"Invalid 'paging {setting.Value}' - expected 'paging url <path>', 'paging token <path> as <parameter>' or 'paging link'", setting.Location);
                return;
        }
    }

    [GeneratedRegex(@"^[A-Za-z_][\w-]*(?:\.[\w-]+)*$", RegexOptions.NonBacktracking)]
    private static partial Regex PathRegex();

    [GeneratedRegex(@"^[A-Za-z_][\w.-]*$", RegexOptions.NonBacktracking)]
    private static partial Regex ParameterRegex();
}
