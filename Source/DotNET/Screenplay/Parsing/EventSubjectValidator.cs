// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static class EventSubjectValidator
{
    static readonly string[] _reservedSubjectNames = ["_subject", "__subject", "__subjects"];

    internal static void Validate(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context)
    {
        foreach (var type in application.Types ?? []) Refuse(type.Properties, "type");
        foreach (var (slice, _) in declarations.Slices)
        {
            foreach (var command in slice.Commands) Refuse(command.Properties, "command");
            foreach (var model in slice.ReadModels ?? [])
            {
                foreach (var property in model.Properties.Where(property => property.IsSubject))
                {
                    context.Error(DiagnosticCodes.ReadModelSubjectNotSupported, "Read model subject marks are not yet supported. Chronicle resolves read model subjects and reserves _subject, __subject and __subjects; Screenplay support is tracked in #559.", property.Location);
                }
                RefuseReservedReadModelSubjectNames(model, declarations, context);
            }
            foreach (var @event in EventDeclarations.In(slice))
            {
                var subjects = @event.Properties.Where(property => property.IsSubject).ToArray();
                foreach (var extra in subjects.Skip(1))
                {
                    context.Error(DiagnosticCodes.DuplicateEventSubject, $"Event '{@event.Name}' has one data subject (decision 0008); '{extra.Name}' is an extra mark after '{subjects[0].Name}'. Choose one subject; no automatic repair is safe.", extra.Location);
                }
                foreach (var property in subjects) ValidateTarget(property);
            }
        }

        void Refuse(IEnumerable<PropertySyntax> properties, string owner)
        {
            foreach (var property in properties.Where(property => property.IsSubject))
            {
                context.Error(DiagnosticCodes.InvalidSubjectOwner, $"The subject modifier is only valid on event properties, not {owner} properties (decision 0008: one data subject per event).", property.Location);
            }
        }

        void ValidateTarget(PropertySyntax property)
        {
            var type = property.Type;
            if (type.IsOptional)
            {
                context.Error(DiagnosticCodes.InvalidSubjectType, "A subject must be required: a null value silently falls back to the event source.", property.Location);
                return;
            }
            if (type.IsCollection || (application.Types ?? []).Any(composite => composite.Name == type.Name))
            {
                context.Error(DiagnosticCodes.InvalidSubjectType, "A subject must be a scalar identity, not a collection or composite type.", property.Location);
                return;
            }
            var concepts = application.Concepts.Where(concept => concept.Name == type.Name).ToArray();
            if (concepts.Any(concept => concept.AttributeNames.Contains(ConceptAttributeSyntax.Pii) || concept.AttributeNames.Contains(ConceptAttributeSyntax.Sensitive)))
            {
                context.Error(DiagnosticCodes.ProtectedSubjectType, $"Subject concept '{type.Name}' is pii or secret. EventContext.Subject is stored in plaintext; use a surrogate Uuid identity.", property.Location);
            }
            if (concepts.Any(concept => concept.IsEnum) || (EventSourceValidator.Primitive(type, application) is not null && !EventSourceValidator.SupportsStreamIdentity(type, application)))
            {
                context.Error(DiagnosticCodes.InvalidSubjectType, "Subjects support String, Uuid and their concepts, plus Int-backed concepts; bare Int, enums, Decimal, Bool, Date and DateTime are refused.", property.Location);
            }

            // Missing unimported shapes already receive the ordinary property unknown-type warning.
            if (concepts.Length == 0 && EventSourceValidator.Primitive(type, application) is null && application.Imports.Any(import => import.Name == type.Name || import.QualifiedName == type.Name))
            {
                context.Warning(DiagnosticCodes.UnknownType, $"Unknown type shape '{type.Name}' for subject property '{property.Name}'; imported subject identity rules cannot be verified.", property.Location);
            }
        }
    }

    static void RefuseReservedReadModelSubjectNames(ReadModelSyntax model, ConsistencyDeclarations declarations, ParserContext context)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Queue<IEnumerable<PropertySyntax>>();
        pending.Enqueue(model.Properties);
        while (pending.TryDequeue(out var properties))
        {
            foreach (var property in properties)
            {
                if (_reservedSubjectNames.Contains(property.Name))
                {
                    context.Error(DiagnosticCodes.ReservedReadModelSubjectProperty, $"Read model '{model.Name}' declares '{property.Name}', which Chronicle reserves for compliance-subject tracking (CHR0035); rename the property.", property.Location);
                }
                if (visited.Add(property.Type.Name) && declarations.TypeProperties(property.Type.Name) is { } nested)
                {
                    pending.Enqueue(nested);
                }
            }
        }
    }
}
