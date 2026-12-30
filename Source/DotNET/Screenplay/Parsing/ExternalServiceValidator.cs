// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Holds the external services of an application, and the sinks that store read models in them, to the rules of an
/// external store: unique names, operations of the right role, write permission, a read operation, no compliance-bearing
/// read models and no removals the sink cannot send.
/// </summary>
/// <remarks>
/// The external service is the storage. Nothing is materialized in Chronicle, so a stateful read model or reducer reads
/// its previous state back through the <c>read</c> operation, and a sink that names none is refused.
/// </remarks>
internal static class ExternalServiceValidator
{
    internal static void Validate(ApplicationSyntax application, IEnumerable<SliceSyntax> slices, ParserContext context)
    {
        var services = new Dictionary<string, ServiceSyntax>(StringComparer.OrdinalIgnoreCase);
        foreach (var service in application.Services)
        {
            if (!services.TryAdd(service.Name, service))
            {
                context.Error(DiagnosticCodes.DuplicateExternalService, $"External service '{service.Name}' is declared more than once", service.Location);
                continue;
            }

            ValidateManagedIdentity(service, context);
            ValidateOperations(service, context);
        }

        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sinks = new Dictionary<string, SinkSyntax>(StringComparer.Ordinal);
        foreach (var sink in application.Sinks)
        {
            sinks.TryAdd(sink.Name, sink);
            if (sink.External is { } external) ValidateSink(sink, external, services, used, context);
        }

        var personal = PersonalTypes(application);
        var polled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var slice in slices)
        {
            foreach (var readModel in slice.ReadModels ?? [])
            {
                if (readModel.Sink is not { } name || !sinks.TryGetValue(name, out var sink) || sink.External is not { } external) continue;
                if (Carries(readModel.Properties, personal, application))
                {
                    context.Error(DiagnosticCodes.ExternalSinkComplianceReadModel, $"Read model '{readModel.Name}' holds personal or secret data and cannot be stored in external service '{external.Service}' through sink '{sink.Name}'", readModel.Location);
                }

                if (external.Remove is null) ReportRemovals(slice, readModel, sink, external, context);
            }

            foreach (var capture in slice.Captures)
            {
                CaptureApiSettingsValidator.Validate(capture, services, context);
                var api = capture.Source?.Settings.FirstOrDefault(setting => setting.Name == "api");
                if (api is not null && services.TryGetValue(api.Value, out var captured)) polled.Add(captured.Name);
                if (api is not null && services.TryGetValue(api.Value, out var service) && service.AllowsWrites && used.Contains(service.Name))
                {
                    context.Add(new(DiagnosticSeverity.Information, DiagnosticCodes.ServiceCapturedAndWritten, $"Capture '{capture.Name}' polls external service '{service.Name}', which a sink also writes; a change can return as an event", api.Location));
                }
            }
        }

        foreach (var service in services.Values.Where(service => !used.Contains(service.Name) && !polled.Contains(service.Name)))
        {
            context.Warning(DiagnosticCodes.UnusedExternalService, $"External service '{service.Name}' is not used", service.Location);
        }
    }

    static void ValidateManagedIdentity(ServiceSyntax service, ParserContext context)
    {
        if (service.ManagedIdentity is not { } identity) return;
        if (string.IsNullOrWhiteSpace(identity.Scope))
        {
            context.Error(DiagnosticCodes.InvalidExternalService, $"Service '{service.Name}' declares 'managed identity' with an empty scope; name the scope a token is requested for", identity.Location);
        }

        if (identity.ClientId is not null && string.IsNullOrWhiteSpace(identity.ClientId))
        {
            context.Error(DiagnosticCodes.InvalidExternalService, $"Service '{service.Name}' declares 'managed identity' with an empty client id; leave 'client' out for the system-assigned identity", identity.Location);
        }
    }

    static void ValidateSecrets(ServiceSyntax service, ServiceOperationSyntax operation, ParserContext context)
    {
        foreach (var header in operation.Headers)
        {
            if (header.Secret is not null) CheckSecretName(header.Secret, $"header '{header.Name}'", operation, service, header.Location, context);
            else if (StoredSecretNames.HasEnvironmentValue(header.Value)) RetiredEnvironmentValue($"header '{header.Name}'", operation, service, header.Location, context);
        }

        if (operation.Route is not null && StoredSecretNames.HasEnvironmentValue(operation.Route)) RetiredEnvironmentValue("route", operation, service, operation.Location, context);
        var properties = new HashSet<string>(StringComparer.Ordinal);
        foreach (var bodySecret in operation.BodySecrets)
        {
            CheckSecretName(bodySecret.Secret, $"body property '{bodySecret.Property}'", operation, service, bodySecret.Location, context);
            if (!properties.Add(bodySecret.Property)) context.Error(DiagnosticCodes.InvalidExternalService, $"Operation '{operation.Name}' of service '{service.Name}' adds body property '{bodySecret.Property}' more than once", bodySecret.Location);
        }

        if (operation.BodySecrets.Any() && !operation.SendsBody)
        {
            context.Error(DiagnosticCodes.InvalidExternalService, $"Operation '{operation.Name}' of service '{service.Name}' says 'body none' and also adds a body property from a secret; an operation without a body cannot carry one", operation.BodySecrets.First().Location);
        }
    }

    static void RetiredEnvironmentValue(string where, ServiceOperationSyntax operation, ServiceSyntax service, SourceLocation location, ParserContext context) =>
        context.Error(DiagnosticCodes.RetiredExternalServiceEnvironmentValue, $"The {where} of operation '{operation.Name}' of service '{service.Name}' reads the server environment with '{{env:NAME}}', which is retired; use a fixed value or a stored secret ('header <Name> secret \"<name>\"')", location);

    static void CheckSecretName(string name, string where, ServiceOperationSyntax operation, ServiceSyntax service, SourceLocation location, ParserContext context)
    {
        switch (StoredSecretNames.Check(name))
        {
            case StoredSecretNames.Problem.Empty:
                context.Error(DiagnosticCodes.InvalidStoredSecretName, $"The {where} of operation '{operation.Name}' of service '{service.Name}' names an empty stored secret", location);
                break;
            case StoredSecretNames.Problem.InvalidCharacters:
                context.Error(DiagnosticCodes.InvalidStoredSecretName, $"Stored secret name '{name}' of the {where} of operation '{operation.Name}' of service '{service.Name}' may hold only letters, digits and '.', '_', '-' or '/'", location);
                break;
            case StoredSecretNames.Problem.RetiredEnvironmentValue:
                RetiredEnvironmentValue(where, operation, service, location, context);
                break;
            case StoredSecretNames.Problem.Placeholder:
                context.Error(DiagnosticCodes.InvalidStoredSecretKeyPlaceholder, $"Stored secret name '{name}' of the {where} of operation '{operation.Name}' of service '{service.Name}' misuses a placeholder; '{{key}}' is the only one and may appear once", location);
                break;
        }
    }

    static void ValidateOperations(ServiceSyntax service, ParserContext context)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var operation in service.Operations)
        {
            if (!names.Add(operation.Name))
            {
                context.Error(DiagnosticCodes.DuplicateExternalService, $"Service '{service.Name}' declares operation '{operation.Name}' more than once", operation.Location);
            }

            ValidateSecrets(service, operation, context);
            if (service.Protocol == ServiceProtocol.Http)
            {
                if (operation.Route?.Contains("{key}", StringComparison.Ordinal) == false)
                {
                    context.Error(DiagnosticCodes.InvalidExternalService, $"Operation '{operation.Name}' of service '{service.Name}' needs a '{{key}}' placeholder in its route '{operation.Route}'", operation.Location);
                }

                if (operation.Role == ServiceOperationRole.Read && operation.Method != "GET")
                {
                    context.Error(DiagnosticCodes.InvalidExternalService, $"Read operation '{operation.Name}' of service '{service.Name}' must use GET", operation.Location);
                }

                if (operation.Role == ServiceOperationRole.Remove && operation.Method is not ("DELETE" or "POST"))
                {
                    context.Error(DiagnosticCodes.InvalidExternalService, $"Remove operation '{operation.Name}' of service '{service.Name}' must use DELETE or POST", operation.Location);
                }

                if (operation.Role == ServiceOperationRole.Upsert && (operation.Method == "GET" || operation.Method == "DELETE"))
                {
                    context.Error(DiagnosticCodes.InvalidExternalService, $"Upsert operation '{operation.Name}' of service '{service.Name}' must use PUT, POST or PATCH", operation.Location);
                }
            }
            else
            {
                if (operation.KeyField is null)
                {
                    context.Error(DiagnosticCodes.InvalidExternalService, $"{operation.Role} operation '{operation.Name}' of gRPC service '{service.Name}' must name its request field with 'key <field>'", operation.Location);
                }

                if (operation.Role != ServiceOperationRole.Read && operation.Idempotency == ServiceOperationIdempotency.Unspecified)
                {
                    context.Error(DiagnosticCodes.GrpcWriteOperationNeedsIdempotency, $"{operation.Role} operation '{operation.Name}' of gRPC service '{service.Name}' must say 'idempotent' or 'not idempotent'; gRPC has no verb to derive it from", operation.Location);
                }
            }
        }
    }

    static void ValidateSink(SinkSyntax sink, ExternalSinkSyntax external, Dictionary<string, ServiceSyntax> services, HashSet<string> used, ParserContext context)
    {
        if (sink.Stores == SinkKind.Graphs)
        {
            context.Error(DiagnosticCodes.ExternalSinkNotForReadModels, $"Sink '{sink.Name}' is declared 'for graphs'; only read models can be stored in an external service", external.Location);
            return;
        }

        if (external.Upsert is null) context.Error(DiagnosticCodes.InvalidExternalSink, $"Sink '{sink.Name}' names no 'upsert' operation", external.Location);
        if (external.Read is null) context.Error(DiagnosticCodes.InvalidExternalSink, $"Sink '{sink.Name}' names no 'read' operation; the external service is the storage, so previous state is read back from it", external.Location);

        if (!services.TryGetValue(external.Service, out var service))
        {
            context.Error(DiagnosticCodes.UnknownExternalService, $"Sink '{sink.Name}' names unknown external service '{external.Service}' - declare it with 'service {external.Service} http|grpc'", external.Location);
            return;
        }

        used.Add(service.Name);
        if (!service.AllowsWrites)
        {
            context.Error(DiagnosticCodes.ExternalServiceWritesNotAllowed, $"Sink '{sink.Name}' writes to external service '{service.Name}', which does not say 'allow writes'", external.Location);
        }

        Check(external.Upsert, ServiceOperationRole.Upsert, sink, service, context, external);
        Check(external.Remove, ServiceOperationRole.Remove, sink, service, context, external);
        Check(external.Read, ServiceOperationRole.Read, sink, service, context, external);
        CheckReplay(sink, external, service, context);
    }

    static void CheckReplay(SinkSyntax sink, ExternalSinkSyntax external, ServiceSyntax service, ParserContext context)
    {
        var fixedBy = ServiceOperationIdempotencies.WritesOf(service, external).Where(operation => !ServiceOperationIdempotencies.IsIdempotent(service.Protocol, operation)).ToList();
        if (fixedBy.Count == 0) return;
        var names = string.Join(", ", fixedBy.Select(operation => $"'{operation.Name}'"));
        if (external.Replay == SinkReplay.Allowed)
        {
            context.Error(DiagnosticCodes.SinkReplayOverNonIdempotentWrite, $"Sink '{sink.Name}' says 'replay allowed', but write operation {names} of service '{service.Name}' is not idempotent; mark it 'idempotent' if the service honors the idempotency key, or say 'replay none'", external.Location);
        }
        else if (external.Replay is null)
        {
            context.Add(new(DiagnosticSeverity.Information, DiagnosticCodes.NonIdempotentWriteReplayUnstated, $"Sink '{sink.Name}' states no replay and write operation {names} of service '{service.Name}' is not idempotent, so its observer is not replayable", external.Location));
        }
    }

    static void Check(string? name, ServiceOperationRole role, SinkSyntax sink, ServiceSyntax service, ParserContext context, ExternalSinkSyntax external)
    {
        if (name is null) return;
        var operation = service.Operations.FirstOrDefault(candidate => string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
        if (operation is null)
        {
            context.Error(DiagnosticCodes.UnknownServiceOperation, $"Sink '{sink.Name}' names operation '{name}', which service '{service.Name}' does not declare", external.Location);
        }
        else if (operation.Role != role)
        {
            context.Error(DiagnosticCodes.ServiceOperationRoleMismatch, $"Sink '{sink.Name}' uses operation '{name}' as '{role.ToString().ToLowerInvariant()}', but it is declared '{operation.Role.ToString().ToLowerInvariant()}'", external.Location);
        }
    }

    static void ReportRemovals(SliceSyntax slice, ReadModelSyntax readModel, SinkSyntax sink, ExternalSinkSyntax external, ParserContext context)
    {
        foreach (var projection in slice.Projections.Where(projection => projection.ReadModel == readModel.Name))
        {
            foreach (var block in projection.Blocks.Where(block => block is RemoveWithSyntax or RemoveViaJoinSyntax))
            {
                context.Error(DiagnosticCodes.ExternalSinkRemovalRefused, $"Projection '{projection.Name}' removes '{readModel.Name}' instances, but sink '{sink.Name}' names no 'remove' operation on external service '{external.Service}'", block.Location);
            }
        }
    }

    static HashSet<string> PersonalTypes(ApplicationSyntax application) =>
        application.Concepts
            .Where(concept => concept.Attributes.Any(attribute => attribute.Name == ConceptAttributeSyntax.Pii || attribute.Name == ConceptAttributeSyntax.Sensitive))
            .Select(concept => concept.Name)
            .ToHashSet(StringComparer.Ordinal);

    static bool Carries(IEnumerable<PropertySyntax> properties, HashSet<string> personal, ApplicationSyntax application, HashSet<string>? visited = null)
    {
        visited ??= new(StringComparer.Ordinal);
        foreach (var property in properties)
        {
            var name = property.Type.Name;
            if (personal.Contains(name)) return true;
            var type = (application.Types ?? []).FirstOrDefault(candidate => candidate.Name == name);
            if (type is not null && visited.Add(name) && Carries(type.Properties, personal, application, visited)) return true;
        }

        return false;
    }
}
