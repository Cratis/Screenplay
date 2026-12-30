// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses the application-level <c>service &lt;Name&gt; http|grpc</c> declaration with its <c>allow writes</c> line and
/// <c>operation</c> lines, and the <c>external &lt;Service&gt;</c> block of a sink.
/// </summary>
internal static partial class ServiceParser
{
    /// <summary>
    /// The keyword a service declaration starts with.
    /// </summary>
    internal const string Keyword = "service";

    /// <summary>
    /// The HTTP verbs an operation may use.
    /// </summary>
    internal static readonly string[] HttpMethods = ["GET", "POST", "PUT", "PATCH", "DELETE"];

    /// <summary>
    /// Parses a service declaration.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="header">The consumed <see cref="SourceLine"/> holding the header.</param>
    /// <returns>The parsed <see cref="ServiceSyntax"/>, or <c>null</c> when the header is malformed.</returns>
    internal static ServiceSyntax? ParseService(ParserContext context, SourceLine header)
    {
        var match = ServiceHeaderRegex().Match(header.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidExternalService, $"Invalid service declaration '{header.Content}' - expected 'service <Name> http|grpc'", header.Location);
            context.SkipBlock(header.Indent);
            return null;
        }

        var name = match.Groups[1].Value;
        var protocol = match.Groups[2].Value == "grpc" ? ServiceProtocol.Grpc : ServiceProtocol.Http;
        var allowsWrites = false;
        var operations = new List<ServiceOperationSyntax>();
        ServiceManagedIdentitySyntax? managedIdentity = null;
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            switch (LineText.FirstWord(line.Content))
            {
                case "managed":
                    var identity = ManagedIdentityRegex().Match(line.Content);
                    if (!identity.Success) context.Error(DiagnosticCodes.InvalidExternalService, $"Invalid line '{line.Content}' in service '{name}' - expected 'managed identity scope \"<scope>\" [client \"<id>\"]'", line.Location);
                    else if (managedIdentity is not null) context.Error(DiagnosticCodes.InvalidExternalService, $"Service '{name}' declares 'managed identity' more than once", line.Location);
                    else managedIdentity = new(StringLiteral.Unescape(identity.Groups[1].Value), identity.Groups[2].Success ? StringLiteral.Unescape(identity.Groups[2].Value) : null, line.Location);

                    context.SkipBlock(line.Indent);
                    break;
                case "allow":
                    if (line.Content == "allow writes")
                    {
                        if (allowsWrites) context.Warning(DiagnosticCodes.InvalidExternalService, $"Service '{name}' repeats 'allow writes'; keep one line.", line.Location);
                        allowsWrites = true;
                    }
                    else
                    {
                        context.Error(DiagnosticCodes.InvalidExternalService, $"Invalid line '{line.Content}' in service '{name}' - expected 'allow writes'", line.Location);
                    }

                    context.SkipBlock(line.Indent);
                    break;
                case "operation":
                    if (ParseOperation(context, line, name, protocol) is { } operation) operations.Add(operation);
                    break;
                default:
                    context.Error(DiagnosticCodes.InvalidExternalService, $"Unexpected '{line.Content}' in service '{name}' - expected 'allow writes', 'managed identity' or 'operation'", line.Location);
                    context.SkipBlock(line.Indent);
                    break;
            }
        }

        return new(name, protocol, allowsWrites, operations, header.Location) { ManagedIdentity = managedIdentity };
    }

    /// <summary>
    /// Parses the <c>external &lt;Service&gt;</c> block of a sink, when the sink has one.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="sink">The consumed <see cref="SourceLine"/> holding the sink declaration.</param>
    /// <returns>The parsed <see cref="ExternalSinkSyntax"/>, or <c>null</c> when the sink has no block.</returns>
    internal static ExternalSinkSyntax? ParseExternal(ParserContext context, SourceLine sink)
    {
        ExternalSinkSyntax? external = null;
        while (context.TryPeekChild(sink.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            var match = ExternalRegex().Match(line.Content);
            if (!match.Success && LineText.FirstWord(line.Content) == "external")
            {
                context.Error(DiagnosticCodes.InvalidExternalSink, $"Invalid line '{line.Content}' - expected 'external <Service>'", line.Location);
                context.SkipBlock(line.Indent);
                continue;
            }

            if (!match.Success)
            {
                context.Error(DiagnosticCodes.InvalidSinkDeclaration, $"Unexpected '{line.Content}' under a sink - expected 'external <Service>'", line.Location);
                context.SkipBlock(line.Indent);
                continue;
            }

            if (external is not null)
            {
                context.Error(DiagnosticCodes.InvalidSinkDeclaration, "A sink names one external service", line.Location);
                context.SkipBlock(line.Indent);
                continue;
            }

            external = ParseExternalBlock(context, line, match.Groups[1].Value);
        }

        return external;
    }

    static ExternalSinkSyntax ParseExternalBlock(ParserContext context, SourceLine header, string service)
    {
        string? upsert = null;
        string? remove = null;
        string? read = null;
        SinkReplay? replay = null;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            context.SkipBlock(line.Indent);
            var keyword = LineText.FirstWord(line.Content);
            if (keyword == "upsert" || keyword == "remove" || keyword == "read")
            {
                var match = OperationReferenceRegex().Match(line.Content);
                if (!match.Success)
                {
                    context.Error(DiagnosticCodes.InvalidExternalSink, $"Invalid line '{line.Content}' - expected '{keyword} <Operation>'", line.Location);
                    continue;
                }

                if (!seen.Add(keyword))
                {
                    context.Error(DiagnosticCodes.InvalidExternalSink, $"External service '{service}' names '{keyword}' more than once", line.Location);
                    continue;
                }

                var operation = match.Groups[2].Value;
                if (keyword == "upsert") upsert = operation;
                else if (keyword == "remove") remove = operation;
                else read = operation;
            }
            else if (keyword == "replay")
            {
                var match = ReplayRegex().Match(line.Content);
                if (!match.Success)
                {
                    context.Error(DiagnosticCodes.InvalidExternalSink, $"Invalid line '{line.Content}' - expected 'replay allowed' or 'replay none'", line.Location);
                }
                else if (!seen.Add(keyword))
                {
                    context.Error(DiagnosticCodes.InvalidExternalSink, $"External service '{service}' names 'replay' more than once", line.Location);
                }
                else
                {
                    replay = match.Groups[1].Value == "none" ? SinkReplay.None : SinkReplay.Allowed;
                }
            }
            else
            {
                context.Error(DiagnosticCodes.InvalidExternalSink, $"Unexpected '{line.Content}' under 'external {service}' - expected upsert, remove, read or replay", line.Location);
            }
        }

        return new(service, upsert, remove, read, replay, header.Location);
    }

    static ServiceOperationSyntax? ParseOperation(ParserContext context, SourceLine line, string service, ServiceProtocol protocol)
    {
        var match = OperationRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidExternalService, $"Invalid operation '{line.Content}' - expected 'operation <Name> upsert|remove|read <target>'", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        var role = match.Groups[2].Value switch
        {
            "remove" => ServiceOperationRole.Remove,
            "read" => ServiceOperationRole.Read,
            _ => ServiceOperationRole.Upsert
        };
        var target = match.Groups[3].Value.Trim();
        var name = match.Groups[1].Value;
        string method;
        string? route = null;
        if (protocol == ServiceProtocol.Http)
        {
            var http = HttpTargetRegex().Match(target);
            if (!http.Success)
            {
                context.Error(DiagnosticCodes.InvalidExternalService, $"Invalid HTTP target '{target}' in operation '{name}' of service '{service}' - expected '<GET|POST|PUT|PATCH|DELETE> /route/{{key}}'", line.Location);
                context.SkipBlock(line.Indent);
                return null;
            }

            method = http.Groups[1].Value;
            route = http.Groups[2].Value;
        }
        else
        {
            if (!GrpcTargetRegex().IsMatch(target))
            {
                context.Error(DiagnosticCodes.InvalidExternalService, $"Invalid gRPC target '{target}' in operation '{name}' of service '{service}' - expected 'package.Service/Method'", line.Location);
                context.SkipBlock(line.Indent);
                return null;
            }

            method = target;
        }

        var headers = new List<ServiceHeaderSyntax>();
        var bodySecrets = new List<ServiceBodySecretSyntax>();
        var sendsBody = true;
        string? keyField = null;
        string? bodyField = null;
        var idempotency = ServiceOperationIdempotency.Unspecified;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            context.SkipBlock(child.Indent);
            var keyword = LineText.FirstWord(child.Content);
            switch (keyword)
            {
                case "header" when protocol == ServiceProtocol.Http:
                    var header = HeaderRegex().Match(child.Content);
                    var secretHeader = SecretHeaderRegex().Match(child.Content);
                    if (header.Success) headers.Add(new(header.Groups[1].Value, StringLiteral.Unescape(header.Groups[2].Value), child.Location));
                    else if (secretHeader.Success) headers.Add(new(secretHeader.Groups[1].Value, string.Empty, child.Location) { Secret = StringLiteral.Unescape(secretHeader.Groups[2].Value) });
                    else context.Error(DiagnosticCodes.InvalidExternalService, $"Invalid header '{child.Content}' - expected 'header <Name> \"<value>\"' or 'header <Name> secret \"<name>\"'", child.Location);
                    break;
                case "body" when protocol == ServiceProtocol.Http:
                    var bodySecret = BodySecretRegex().Match(child.Content);
                    if (bodySecret.Success) bodySecrets.Add(new(bodySecret.Groups[1].Value, StringLiteral.Unescape(bodySecret.Groups[2].Value), child.Location));
                    else if (child.Content == "body none" && seen.Add(keyword)) sendsBody = false;
                    else context.Error(DiagnosticCodes.InvalidExternalService, $"Invalid line '{child.Content}' - an HTTP operation sends the read model unless it says 'body none'; 'body <property> secret \"<name>\"' adds a property from a stored secret", child.Location);
                    break;
                case "key" when protocol == ServiceProtocol.Grpc:
                case "body" when protocol == ServiceProtocol.Grpc:
                    var field = FieldRegex().Match(child.Content);
                    if (!field.Success || !seen.Add(keyword)) context.Error(DiagnosticCodes.InvalidExternalService, $"Invalid line '{child.Content}' - expected one '{keyword} <field>'", child.Location);
                    else if (keyword == "key") keyField = field.Groups[2].Value;
                    else bodyField = field.Groups[2].Value;
                    break;
                case "idempotent" when child.Content == "idempotent":
                case "not" when child.Content == "not idempotent":
                    if (role == ServiceOperationRole.Read) context.Error(DiagnosticCodes.InvalidExternalService, $"Read operation '{name}' of service '{service}' says '{child.Content}'; only an upsert or remove operation does, a read is inherently safe", child.Location);
                    else if (!seen.Add("idempotent")) context.Error(DiagnosticCodes.InvalidExternalService, $"Operation '{name}' of service '{service}' says its idempotency more than once", child.Location);
                    else idempotency = keyword == "not" ? ServiceOperationIdempotency.NotIdempotent : ServiceOperationIdempotency.Idempotent;
                    break;
                default:
                    context.Error(DiagnosticCodes.InvalidExternalService, $"Unexpected '{child.Content}' in operation '{name}' of {(protocol == ServiceProtocol.Http ? "an HTTP" : "a gRPC")} service", child.Location);
                    break;
            }
        }

        return new(name, role, method, route, line.Location) { Headers = headers, SendsBody = sendsBody, KeyField = keyField, BodyField = bodyField, Idempotency = idempotency, BodySecrets = bodySecrets };
    }

    [GeneratedRegex(@"^service\s+([A-Za-z_]\w*)\s+(http|grpc)$", RegexOptions.NonBacktracking)]
    private static partial Regex ServiceHeaderRegex();

    [GeneratedRegex(@"^operation\s+([A-Za-z_]\w*)\s+(upsert|remove|read)\s+(\S.*)$", RegexOptions.NonBacktracking)]
    private static partial Regex OperationRegex();

    [GeneratedRegex(@"^(GET|POST|PUT|PATCH|DELETE)\s+(/\S*)$", RegexOptions.NonBacktracking)]
    private static partial Regex HttpTargetRegex();

    [GeneratedRegex(@"^[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*/[A-Za-z_]\w*$", RegexOptions.NonBacktracking)]
    private static partial Regex GrpcTargetRegex();

    [GeneratedRegex(@"^header\s+([A-Za-z][\w-]*)\s+""(" + StringLiteral.BodyPattern + @")""$", RegexOptions.NonBacktracking)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"^header\s+([A-Za-z][\w-]*)\s+secret\s+""(" + StringLiteral.BodyPattern + @")""$", RegexOptions.NonBacktracking)]
    private static partial Regex SecretHeaderRegex();

    [GeneratedRegex(@"^body\s+([A-Za-z_]\w*)\s+secret\s+""(" + StringLiteral.BodyPattern + @")""$", RegexOptions.NonBacktracking)]
    private static partial Regex BodySecretRegex();

    [GeneratedRegex(@"^managed\s+identity\s+scope\s+""(" + StringLiteral.BodyPattern + @")""(?:\s+client\s+""(" + StringLiteral.BodyPattern + @")"")?$", RegexOptions.NonBacktracking)]
    private static partial Regex ManagedIdentityRegex();

    [GeneratedRegex(@"^(key|body)\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex FieldRegex();

    [GeneratedRegex(@"^external\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex ExternalRegex();

    [GeneratedRegex(@"^(upsert|remove|read)\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex OperationReferenceRegex();

    [GeneratedRegex(@"^replay\s+(allowed|none)$", RegexOptions.NonBacktracking)]
    private static partial Regex ReplayRegex();
}
