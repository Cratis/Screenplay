// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>Derives wrapper contracts from bound identities, never from attachment text or display-name joins.</summary>
internal static class SemanticTypedContextCatalog
{
    /// <summary>The <c>$context</c> member a command calendar may read (decision 0106, #1044): the one trusted time-zone member the host supplies.</summary>
    internal const string CalendarContextMember = "timeZone";

    internal static ImmutableArray<SemanticTypedContextDescriptor> Create(
        SemanticApplication application,
        ImmutableArray<SemanticImplementationRequirement> requirements,
        bool strict) => Build(application, requirements, strict);

    static SemanticContextType Runtime(string token) => new(SemanticContextTypeKinds.Runtime, null, null, token);
    static SemanticContextType Shape(SemanticId id) => new(SemanticContextTypeKinds.Shape, null, id, null);
    static SemanticContextType Model(SemanticTypeReference type)
    {
        if (type.Kind == SemanticTypeReferenceKind.Unknown ||
            (type.Kind == SemanticTypeReferenceKind.Primitive && type.Primitive == SemanticPrimitiveType.Unknown) ||
            (type.Kind is SemanticTypeReferenceKind.Concept or SemanticTypeReferenceKind.CompositeType && type.Target == default))
        {
            throw new InvalidSemanticContract("Typed context has an unresolved model type.");
        }

        return new(SemanticContextTypeKinds.Model, type, null, null);
    }

    static SemanticTypedContextMember Fixed(string name, string token) =>
        new(name, Runtime(token), false, false, new(SemanticContextSourceKinds.ContextContract, null, name));

    static SemanticTypedContextMember Derived(string name, string token, string from) =>
        new(name, Runtime(token), false, true, new(SemanticContextSourceKinds.Derived, null, from));

    static SemanticTypedContextMember Shaped(string name, SemanticId id, string kind, IEnumerable<SemanticProperty> properties, bool nullable = false) =>
        new(name, Shape(id) with { Properties = [.. properties.Select(value => new SemanticContextProperty(value.Name, value.Id, Model(value.Type).ModelType!))] }, nullable, false, new(kind, id, name));

    static SemanticTypedContextMember Typed(string name, SemanticTypeReference type, SemanticId id, string path) =>
        new(name, Model(type), type.IsOptional, false, new(SemanticContextSourceKinds.ModelProperty, id, path));

    static SemanticTypedContextDescriptor Descriptor(SemanticImplementationRequirement requirement, SemanticId? operation, params SemanticTypedContextMember[] members) =>
        new(requirement.RequirementId, requirement.Role, requirement.ContextVersion, operation, [.. members]);

    static ImmutableArray<SemanticTypedContextDescriptor> Build(
        SemanticApplication application,
        ImmutableArray<SemanticImplementationRequirement> requirements,
        bool strict)
    {
        if (strict)
        {
            SemanticGenerationLinkage.Validate(application, requirements);
            SemanticHandlerLinkage.Validate(application, requirements);
        }
        var slices = application.Modules.SelectMany(AllSlices).ToArray();
        var commands = slices.SelectMany(slice => slice.Commands).ToArray();
        var queries = slices.SelectMany(slice => slice.Queries).ToArray();
        var events = slices.SelectMany(slice => slice.Events).ToArray();
        var readModels = slices.SelectMany(slice => slice.ReadModels).ToArray();
        var result = ImmutableArray.CreateBuilder<SemanticTypedContextDescriptor>();

        // A failed bind never publishes bound-role descriptors, even if some declarations were resolved.
        if (!strict) requirements = [.. requirements.Where(value => value.Role == SemanticImplementationRole.CommandHandler)];
        foreach (var requirement in requirements)
        {
            var matches = new List<SemanticTypedContextDescriptor>();
            switch (requirement.Role)
            {
                case SemanticImplementationRole.CommandHandler:
                    foreach (var command in commands.Where(value => value.Id == requirement.Source.SemanticId))
                    {
                        matches.Add(HandlerDescriptor(application, requirement, command, events, readModels));
                    }
                    break;
                case SemanticImplementationRole.ValueGeneration:
                    if (requirement.ContextVersion != 1 || requirement.ResultVersion != 1 || requirement.RequiredCapability != "provider-defined")
                    {
                        throw new InvalidSemanticContract("ValueGeneration requires context/result version 1 and provider-defined capability.");
                    }
                    foreach (var concept in application.Concepts.Where(value => value.Id == requirement.Source.SemanticId && value.Primitive == SemanticPrimitiveType.Text))
                    {
                        if (string.IsNullOrEmpty(requirement.Member) || requirement.RequirementId != ImplementationRequirementIdentity.Create(concept.Id, requirement.Role, requirement.Member)) continue;
                        matches.Add(Descriptor(requirement, concept.Id, Fixed("Now", SemanticContextRuntimeTokens.DateTime), Fixed("Tenant", SemanticContextRuntimeTokens.TenantId)));
                    }
                    break;
                case SemanticImplementationRole.CommandValidation:
                case SemanticImplementationRole.ConceptValidation:
                case SemanticImplementationRole.RulePredicate:
                    foreach (var command in commands.Where(value => value.Id == requirement.Source.SemanticId))
                    {
                        var rules = command.Validations.Where(value => value.RequirementId == requirement.RequirementId).ToArray();
                        var whole = command.CodeValidations.Any(value => value.RequirementId == requirement.RequirementId);
                        if (whole)
                        {
                            matches.Add(Rule(requirement, Shaped("Artifact", command.Id, SemanticContextSourceKinds.Command, command.Properties.Where(property => !property.IsGenerated)), Shaped("Value", command.Id, SemanticContextSourceKinds.Command, command.Properties.Where(property => !property.IsGenerated)), null, string.Empty));
                        }
                        foreach (var rule in rules)
                        {
                            var property = command.Properties.SingleOrDefault(value => value.Id == rule.Property);
                            if (property is not null)
                            {
                                matches.Add(Rule(requirement, Shaped("Artifact", command.Id, SemanticContextSourceKinds.Command, command.Properties.Where(property => !property.IsGenerated)), Typed("Value", property.Type, property.Id, property.Name), property.Id, property.Name));
                            }
                        }
                    }
                    foreach (var concept in application.Concepts.Where(value => value.Id == requirement.Source.SemanticId))
                    {
                        if (concept.Validations.Any(value => value.RequirementId == requirement.RequirementId))
                        {
                            var type = Model(SemanticTypeReference.ForConcept(concept.Id));
                            matches.Add(Rule(
                                requirement,
                                new("Artifact", type, false, false, new(SemanticContextSourceKinds.ConceptValue, concept.Id, "value")),
                                new("Value", type, false, false, new(SemanticContextSourceKinds.ConceptValue, concept.Id, "value")),
                                null,
                                string.Empty));
                        }
                    }
                    break;
                case SemanticImplementationRole.ReducerTransition:
                    foreach (var reducer in slices.SelectMany(slice => slice.Reducers))
                    {
                        foreach (var transition in reducer.Transitions.Where(value => value.RequirementId == requirement.RequirementId))
                        {
                            // A reducer that targets an event folds into the public event's own shape: that event is its state.
                            var state = reducer.Target == SemanticProjectionTargetKind.Event
                                ? events.Where(value => value.Id == reducer.ReadModel).Select(value => (value.Id, value.Properties)).Cast<(SemanticId Id, ImmutableArray<SemanticProperty> Properties)?>().SingleOrDefault()
                                : readModels.Where(value => value.Id == reducer.ReadModel).Select(value => (value.Id, value.Properties)).Cast<(SemanticId Id, ImmutableArray<SemanticProperty> Properties)?>().SingleOrDefault();
                            var @event = events.SingleOrDefault(value => value.Id == transition.EventContract);
                            if (state is null || @event is null) continue;
                            matches.Add(Descriptor(
                                requirement,
                                reducer.ReadModel,
                                Shaped("State", state.Value.Id, SemanticContextSourceKinds.ReadModel, state.Value.Properties, true),
                                Shaped("Event", @event.Id, SemanticContextSourceKinds.CurrentEvent, @event.Properties) with { Source = new(SemanticContextSourceKinds.CurrentEvent, @event.Id, "Event") { EventRevision = @event.Revision } },
                                new("Key", Runtime(SemanticContextRuntimeTokens.Text), false, false, new(SemanticContextSourceKinds.EventSourceId, @event.Id, "eventSourceId")),
                                Fixed("Tenant", SemanticContextRuntimeTokens.TenantId),
                                Fixed("Occurred", SemanticContextRuntimeTokens.DateTime),
                                Fixed("SequenceNumber", SemanticContextRuntimeTokens.WholeNumber),
                                Derived("IsFirst", SemanticContextRuntimeTokens.Boolean, "State")));
                        }
                    }
                    break;
                case SemanticImplementationRole.StateEntryBody:
                    matches.AddRange(StateEntryDescriptors(application, requirement, events, readModels));
                    break;
                case SemanticImplementationRole.WorkflowCompute:
                    matches.AddRange(WorkflowComputeDescriptors(application, requirement, events, readModels));
                    break;
                case SemanticImplementationRole.PolicyPredicate:
                    // Policy references in the ESM are name-only; use-site joins necessarily use the declared name.
                    var policyNames = application.Policies.Where(value => value.Condition is SemanticOpaquePolicyCondition opaque && opaque.RequirementId == requirement.RequirementId)
                        .Select(value => value.Name).ToHashSet(StringComparer.Ordinal);
                    foreach (var command in commands.Where(value => References(value.Authorization, policyNames)))
                    {
                        var identifier = command.Properties.FirstOrDefault(value => value.IsIdentifier);
                        var subject = identifier?.IsGenerated != false
                            ? new SemanticContextSource(SemanticContextSourceKinds.Unavailable, null, string.Empty)
                            : new SemanticContextSource(SemanticContextSourceKinds.CommandIdentifier, identifier.Id, identifier.Name);
                        matches.Add(Policy(requirement, command.Id, command.Properties.Where(property => !property.IsGenerated), subject));
                    }
                    foreach (var query in queries.Where(value => References(value.Authorization, policyNames)))
                    {
                        matches.Add(Policy(
                            requirement,
                            query.Id,
                            SemanticQueryArguments.KeyProperties(query),
                            query.Argument is null
                                ? new SemanticContextSource(SemanticContextSourceKinds.Unavailable, null, string.Empty)
                                : new SemanticContextSource(SemanticContextSourceKinds.QueryKey, query.Argument.Id, query.Argument.Name)));
                    }
                    break;
            }

            if (strict && matches.Count == 0 && requirement.Role is SemanticImplementationRole.CommandHandler or SemanticImplementationRole.CommandValidation or
                SemanticImplementationRole.ConceptValidation or SemanticImplementationRole.RulePredicate or SemanticImplementationRole.ReducerTransition or SemanticImplementationRole.ValueGeneration)
            {
                throw new InvalidSemanticContract($"Typed context source for requirement '{requirement.RequirementId}' is unresolved.");
            }
            if (matches.GroupBy(value => value.OperationId).Any(group => group.Count() != 1))
            {
                throw new InvalidSemanticContract($"Typed context source for requirement '{requirement.RequirementId}' is ambiguous.");
            }
            foreach (var descriptor in matches)
            {
                try
                {
                    result.Add(descriptor with { Types = TypeClosure(application, descriptor), HasResolvedTypes = true });
                }
                catch (InvalidSemanticContract) when (!strict)
                {
                    // No ESM exists to resolve a missing definition; this descriptor is not renderable.
                    result.Add(descriptor);
                }
            }
        }
        return result.ToImmutable();
    }

    static IEnumerable<SemanticTypedContextDescriptor> StateEntryDescriptors(
        SemanticApplication application,
        SemanticImplementationRequirement requirement,
        SemanticEventContract[] events,
        SemanticReadModel[] readModels)
    {
        if (requirement.ContextVersion != 1 || requirement.ResultVersion != 1 || requirement.RequiredCapability != "pure")
        {
            throw new InvalidSemanticContract("StateEntryBody requires context/result version 1 and pure capability.");
        }

        return StateEntryDescriptorsFor(application, requirement, events, readModels);
    }

    static IEnumerable<SemanticTypedContextDescriptor> StateEntryDescriptorsFor(
        SemanticApplication application,
        SemanticImplementationRequirement requirement,
        SemanticEventContract[] events,
        SemanticReadModel[] readModels)
    {
        var useSites = from machine in application.StateMachines
                       from state in machine.States
                       where state.Entering.Any(entry => entry.Kind == SemanticStateEntryKind.RunBody && entry.RequirementId == requirement.RequirementId)
                       select (Machine: machine, State: state);
        foreach (var (machine, state) in useSites)
        {
            var row = readModels.Single(value => value.Id == machine.ReadModel);
            foreach (var id in machine.Transitions.Where(transition => transition.To == state.Name).Select(transition => transition.Event).Distinct())
            {
                var fact = events.Single(value => value.Id == id);
                yield return Descriptor(
                    requirement,
                    fact.Id,
                    StateEntryName("Machine", SemanticContextSourceKinds.StateMachine, machine.Name),
                    StateEntryName("State", SemanticContextSourceKinds.MachineState, state.Name),
                    Shaped("Row", row.Id, SemanticContextSourceKinds.ReadModel, row.Properties, true),
                    Shaped("Fact", fact.Id, SemanticContextSourceKinds.EnteringFact, fact.Properties) with
                    {
                        Source = new(SemanticContextSourceKinds.EnteringFact, fact.Id, "Fact") { EventRevision = fact.Revision }
                    },
                    new("Key", Runtime(SemanticContextRuntimeTokens.Text), false, false, new(SemanticContextSourceKinds.EventSourceId, fact.Id, "eventSourceId")),
                    Fixed("Tenant", SemanticContextRuntimeTokens.TenantId),
                    Fixed("Occurred", SemanticContextRuntimeTokens.DateTime),
                    Fixed("SequenceNumber", SemanticContextRuntimeTokens.WholeNumber));
            }
        }
    }

    static IEnumerable<SemanticTypedContextDescriptor> WorkflowComputeDescriptors(
        SemanticApplication application,
        SemanticImplementationRequirement requirement,
        SemanticEventContract[] events,
        SemanticReadModel[] readModels)
    {
        if (requirement.ContextVersion != 1 || requirement.ResultVersion != 1 || requirement.RequiredCapability != "pure")
        {
            throw new InvalidSemanticContract("WorkflowCompute requires context/result version 1 and pure capability.");
        }

        return WorkflowComputeDescriptorsFor(application, requirement, events, readModels);
    }

    static IEnumerable<SemanticTypedContextDescriptor> WorkflowComputeDescriptorsFor(
        SemanticApplication application,
        SemanticImplementationRequirement requirement,
        SemanticEventContract[] events,
        SemanticReadModel[] readModels)
    {
        foreach (var workflow in application.Workflows)
        {
            foreach (var node in workflow.Nodes.Where(value => value.Kind == SemanticWorkflowNodeKind.Compute && value.RequirementId == requirement.RequirementId))
            {
                var row = readModels.Single(value => value.Id == workflow.Subject);
                var outlets = workflow.Edges.Where(edge => edge.From == node.Name).Select(edge => edge.Outlet).Distinct(StringComparer.Ordinal).ToImmutableArray();
                var result = new SemanticComputeResultDescriptor(1, outlets, [.. node.Returns.Select(field => new SemanticComputeReturn(field.Name, Model(field.Type)))]);
                var earlier = workflow.Nodes.Where(value => value.Name != node.Name).SelectMany(value => value.Returns.Select(field =>
                    new SemanticTypedContextMember(Pascal(value.Name) + Pascal(field.Name), Model(field.Type), true, false, new(SemanticContextSourceKinds.NodeResult, null, $"{value.Name}/{field.Name}")))).ToArray();
                var triggers = workflow.Nodes.Where(value => value.Kind == SemanticWorkflowNodeKind.Trigger && value.TriggerKind == SemanticWorkflowTriggerKind.Event)
                    .Select(value => value.Event).Distinct().ToArray();
                foreach (var id in triggers.Length == 0 ? [default] : triggers)
                {
                    var fact = id == default ? null : events.Single(value => value.Id == id);
                    var members = new List<SemanticTypedContextMember>
                    {
                        StateEntryName("Workflow", SemanticContextSourceKinds.Workflow, workflow.Name),
                        StateEntryName("Node", SemanticContextSourceKinds.WorkflowNode, node.Name),
                        Shaped("Subject", row.Id, SemanticContextSourceKinds.ReadModel, row.Properties, true),
                        new("Key", Runtime(SemanticContextRuntimeTokens.Text), true, false, new(SemanticContextSourceKinds.ContextContract, null, "Key"))
                    };
                    if (fact is not null)
                    {
                        members.Add(Shaped("Trigger", fact.Id, SemanticContextSourceKinds.TriggerFact, fact.Properties) with
                        {
                            Source = new(SemanticContextSourceKinds.TriggerFact, fact.Id, "Trigger") { EventRevision = fact.Revision }
                        });
                    }

                    members.AddRange(earlier);
                    members.Add(Fixed("Tenant", SemanticContextRuntimeTokens.TenantId));
                    members.Add(Fixed("Occurred", SemanticContextRuntimeTokens.DateTime));
                    yield return Descriptor(requirement, fact?.Id, [.. members]) with { Compute = result };
                }
            }
        }
    }

    static SemanticTypedContextMember StateEntryName(string name, string source, string value) =>
        new(name, Runtime(SemanticContextRuntimeTokens.Text), false, false, new(source, null, string.Empty) { ConstantValue = value });

    static ImmutableArray<SemanticContextTypeDefinition> TypeClosure(SemanticApplication application, SemanticTypedContextDescriptor descriptor)
    {
        var definitions = ImmutableArray.CreateBuilder<SemanticContextTypeDefinition>();
        var visited = new HashSet<SemanticId>();
        void Visit(SemanticTypeReference type)
        {
            if (type.Kind == SemanticTypeReferenceKind.Primitive) return;
            if (type.Kind is not (SemanticTypeReferenceKind.Concept or SemanticTypeReferenceKind.CompositeType) || type.Target == default)
                throw new InvalidSemanticContract("Typed context has an unresolved model type.");
            if (!visited.Add(type.Target)) return;
            if (type.Kind == SemanticTypeReferenceKind.Concept)
            {
                var concept = application.Concepts.SingleOrDefault(value => value.Id == type.Target)
                    ?? throw new InvalidSemanticContract($"Typed context concept '{type.Target}' is unresolved.");
                definitions.Add(new(concept.Id, concept.Name, type.Kind, concept.Primitive, []));
            }
            else
            {
                var composite = application.Types.SingleOrDefault(value => value.Id == type.Target)
                    ?? throw new InvalidSemanticContract($"Typed context composite type '{type.Target}' is unresolved.");
                var properties = composite.Properties.Select(value => new SemanticContextProperty(value.Name, value.Id, Model(value.Type).ModelType!)).ToImmutableArray();
                definitions.Add(new(composite.Id, composite.Name, type.Kind, SemanticPrimitiveType.Unknown, properties));
                foreach (var property in properties) Visit(property.Type);
            }
        }
        void VisitType(SemanticContextType? contextType)
        {
            if (contextType?.ModelType is { } type) Visit(type);
            foreach (var property in contextType?.Properties ?? []) Visit(property.Type);
        }
        foreach (var member in descriptor.Members) VisitType(member.Type);
        foreach (var returned in descriptor.Compute?.Returns ?? []) VisitType(returned.Type);
        foreach (var entry in descriptor.Result?.Entries ?? [])
        {
            VisitType(entry.Payload);
            VisitType(entry.DestinationType);
        }
        return definitions.ToImmutable();
    }

    static SemanticTypedContextMember[] CalendarMembers(SemanticCommand command) => command.Calendar?.ContextMember switch
    {
        null => [],
        CalendarContextMember => [Fixed("TimeZone", SemanticContextRuntimeTokens.TimeZone)],
        var declared => [new(Pascal(declared), Runtime(SemanticContextRuntimeTokens.TimeZone), false, false, new(SemanticContextSourceKinds.ApplicationContext, null, declared))]
    };

    static string Pascal(string name) => string.Concat(char.ToUpperInvariant(name[0]).ToString(), name[1..]);

    static SemanticTypedContextDescriptor HandlerDescriptor(SemanticApplication application, SemanticImplementationRequirement requirement, SemanticCommand command, IEnumerable<SemanticEventContract> events, IEnumerable<SemanticReadModel> readModels) => Descriptor(
        requirement,
        command.Id,
        [
            Shaped("Command", command.Id, SemanticContextSourceKinds.Command, command.Properties),
            Fixed("Tenant", SemanticContextRuntimeTokens.TenantId),
            Fixed("Identity", SemanticContextRuntimeTokens.Identity),
            Fixed("CausedBy", SemanticContextRuntimeTokens.CausedBy),
            Fixed("Causation", SemanticContextRuntimeTokens.Causation),
            Fixed("Occurred", SemanticContextRuntimeTokens.DateTime),
            .. CalendarMembers(command),
            .. ProvidedMembers(application, command, readModels)
        ]) with
    {
        Result = HandlerResult(command, events)
    };

    // A provided value is read as context.<name>; the nearest declaration above the command wins, and every one is nullable
    // because a value that cannot be resolved for a request is absent, never a default.
    static IEnumerable<SemanticTypedContextMember> ProvidedMembers(SemanticApplication application, SemanticCommand command, IEnumerable<SemanticReadModel> readModels)
    {
        var effective = new Dictionary<string, SemanticProvidedValue>(StringComparer.Ordinal);
        foreach (var provided in application.Provides) effective[provided.Name] = provided;
        foreach (var module in application.Modules)
        {
            if (!Contains(module.Features, command.Id)) continue;
            foreach (var provided in module.Provides) effective[provided.Name] = provided;
            Walk(module.Features, command.Id, effective);
        }

        foreach (var provided in effective.Values.OrderBy(value => value.Name, StringComparer.Ordinal))
        {
            if (provided.ReadModel is { } readModelId)
            {
                var readModel = readModels.SingleOrDefault(value => value.Id == readModelId)
                    ?? throw new InvalidSemanticContract($"Provided value '{provided.Name}' names an unresolved read model.");
                yield return Shaped(provided.Name, readModelId, SemanticContextSourceKinds.Provided, readModel.Properties, nullable: true) with { Source = new(SemanticContextSourceKinds.Provided, null, provided.Name) };
            }
            else
            {
                yield return new(provided.Name, Model(provided.Type!), true, false, new(SemanticContextSourceKinds.Provided, null, provided.Name));
            }
        }
    }

    static bool Contains(ImmutableArray<SemanticFeature> features, SemanticId command) =>
        features.Any(feature => feature.Slices.Any(slice => slice.Commands.Any(value => value.Id == command)) || Contains(feature.Features, command));

    static void Walk(ImmutableArray<SemanticFeature> features, SemanticId command, Dictionary<string, SemanticProvidedValue> effective)
    {
        foreach (var feature in features)
        {
            if (!feature.Slices.Any(slice => slice.Commands.Any(value => value.Id == command)) && !Contains(feature.Features, command)) continue;
            foreach (var provided in feature.Provides) effective[provided.Name] = provided;
            foreach (var slice in feature.Slices.Where(slice => slice.Commands.Any(value => value.Id == command)))
            {
                foreach (var provided in slice.Provides) effective[provided.Name] = provided;
            }

            Walk(feature.Features, command, effective);
        }
    }

    static SemanticHandlerResultDescriptor? HandlerResult(SemanticCommand command, IEnumerable<SemanticEventContract> events) => command.Handler?.ResultVersion == 2 ? new(
        2,
        [.. command.Handler.PossibleEvents.Select(entry => HandlerResultEntry(
            command,
            entry,
            events.SingleOrDefault(value => value.Id == entry.EventContract)
                ?? throw new InvalidSemanticContract($"Handler result event '{entry.EventContract}' is unresolved.")))]) : null;

    static SemanticHandlerResultEntry HandlerResultEntry(SemanticCommand command, SemanticProducedEvent entry, SemanticEventContract contract)
    {
        var propertyId = entry.Destination switch
        {
            SemanticResolvedExpression scalar => (SemanticId?)scalar.Target,
            SemanticOneOfExpression oneOf => oneOf.CollectionProperty,
            _ => null
        };
        var property = command.Properties.SingleOrDefault(value => value.Id == propertyId);
        return new(
            contract.Id,
            contract.Name,
            contract.Revision.Value,
            Shaped("Payload", contract.Id, SemanticContextSourceKinds.CurrentEvent, contract.Properties).Type,
            ResultDestinationKind(entry.Destination))
        {
            DestinationProperty = property?.Name,
            DestinationType = ResultDestinationType(property, entry.Destination)
        };
    }

    static string ResultDestinationKind(SemanticExpression? destination) => destination switch
    {
        SemanticOneOfExpression => SemanticHandlerResultDestinationKinds.OneOf,
        SemanticResolvedExpression => SemanticHandlerResultDestinationKinds.Scalar,
        _ => SemanticHandlerResultDestinationKinds.Default
    };

    static SemanticContextType? ResultDestinationType(SemanticProperty? property, SemanticExpression? destination) => property is null
        ? null
        : Model(destination is SemanticOneOfExpression ? property.Type with { IsCollection = false } : property.Type);

    static IEnumerable<SemanticSlice> AllSlices(SemanticModule module) => module.Features.SelectMany(AllSlices);
    static IEnumerable<SemanticSlice> AllSlices(SemanticFeature feature) => feature.Slices.Concat(feature.Features.SelectMany(AllSlices));

    static bool References(SemanticAuthorization? authorization, HashSet<string> names) => authorization switch
    {
        SemanticPolicyReference reference => names.Contains(reference.Name),
        SemanticLogicalAuthorization logical => References(logical.Left, names) || References(logical.Right, names),
        _ => false
    };

    static SemanticTypedContextDescriptor Policy(SemanticImplementationRequirement requirement, SemanticId operation, IEnumerable<SemanticProperty> properties, SemanticContextSource subject) =>
        Descriptor(
            requirement,
            operation,
            Shaped("Artifact", operation, SemanticContextSourceKinds.AuthorizedOperation, properties),
            new("Subject", Runtime(SemanticContextRuntimeTokens.Text), false, false, subject),
            Fixed("Identity", SemanticContextRuntimeTokens.Identity),
            Fixed("Tenant", SemanticContextRuntimeTokens.TenantId),
            Fixed("Occurred", SemanticContextRuntimeTokens.DateTime));

    static SemanticTypedContextDescriptor Rule(SemanticImplementationRequirement requirement, SemanticTypedContextMember artifact, SemanticTypedContextMember value, SemanticId? propertyId, string path) =>
        Descriptor(
            requirement,
            requirement.Source.SemanticId,
            artifact,
            value,
            new("Property", Runtime(SemanticContextRuntimeTokens.Text), false, false, new(propertyId is null ? SemanticContextSourceKinds.ValidatedArtifact : SemanticContextSourceKinds.ValidatedProperty, propertyId ?? requirement.Source.SemanticId, string.Empty) { ConstantValue = path }),
            Fixed("Tenant", SemanticContextRuntimeTokens.TenantId),
            Fixed("CausedBy", SemanticContextRuntimeTokens.CausedBy),
            Fixed("Occurred", SemanticContextRuntimeTokens.DateTime),
            Derived("IsWholeArtifact", SemanticContextRuntimeTokens.Boolean, "Property"));
}
