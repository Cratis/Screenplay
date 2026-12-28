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
        var sources = new DescriptorSources(application);
        var result = ImmutableArray.CreateBuilder<SemanticTypedContextDescriptor>();

        // A failed bind never publishes bound-role descriptors, even if some declarations were resolved.
        if (!strict) requirements = [.. requirements.Where(value => value.Role == SemanticImplementationRole.CommandHandler)];
        foreach (var requirement in requirements)
        {
            var matches = sources.Match(requirement).ToArray();
            RequireUnambiguousMatches(requirement, matches, strict);
            foreach (var descriptor in matches)
            {
                result.Add(ResolveTypes(application, descriptor, strict));
            }
        }

        return result.ToImmutable();
    }

    static void RequireUnambiguousMatches(SemanticImplementationRequirement requirement, SemanticTypedContextDescriptor[] matches, bool strict)
    {
        if (strict && matches.Length == 0 && RequiresSource(requirement.Role))
        {
            throw new InvalidSemanticContract($"Typed context source for requirement '{requirement.RequirementId}' is unresolved.");
        }
        if (matches.GroupBy(value => value.OperationId).Any(group => group.Count() != 1))
        {
            throw new InvalidSemanticContract($"Typed context source for requirement '{requirement.RequirementId}' is ambiguous.");
        }
    }

    static bool RequiresSource(SemanticImplementationRole role) => role is
        SemanticImplementationRole.CommandHandler or SemanticImplementationRole.CommandValidation or SemanticImplementationRole.ConceptValidation or
        SemanticImplementationRole.RulePredicate or SemanticImplementationRole.ReducerTransition or SemanticImplementationRole.ValueGeneration;

    static SemanticTypedContextDescriptor ResolveTypes(SemanticApplication application, SemanticTypedContextDescriptor descriptor, bool strict)
    {
        try
        {
            return descriptor with { Types = TypeClosure(application, descriptor), HasResolvedTypes = true };
        }
        catch (InvalidSemanticContract) when (!strict)
        {
            // No ESM exists to resolve a missing definition; this descriptor is not renderable.
            return descriptor;
        }
    }

    static bool SupportsVersionOne(SemanticImplementationRequirement requirement, string capability) =>
        requirement.ContextVersion == 1 && requirement.ResultVersion == 1 && string.Equals(requirement.RequiredCapability, capability, StringComparison.Ordinal);

    static IEnumerable<SemanticTypedContextDescriptor> CommandValidationDescriptors(SemanticImplementationRequirement requirement, SemanticCommand command)
    {
        var rules = command.Validations.Where(value => value.RequirementId == requirement.RequirementId).ToArray();
        if (command.CodeValidations.Any(value => value.RequirementId == requirement.RequirementId))
        {
            yield return Rule(
                requirement,
                Shaped("Artifact", command.Id, SemanticContextSourceKinds.Command, CommandInputs(command)),
                Shaped("Value", command.Id, SemanticContextSourceKinds.Command, CommandInputs(command)),
                null,
                string.Empty);
        }

        foreach (var rule in rules)
        {
            var property = command.Properties.SingleOrDefault(value => value.Id == rule.Property);
            if (property is null) continue;
            yield return Rule(
                requirement,
                Shaped("Artifact", command.Id, SemanticContextSourceKinds.Command, CommandInputs(command)),
                Typed("Value", property.Type, property.Id, property.Name),
                property.Id,
                property.Name);
        }
    }

    static IEnumerable<SemanticProperty> CommandInputs(SemanticCommand command) => command.Properties.Where(property => !property.IsGenerated);

    static SemanticTypedContextDescriptor ConceptValidationDescriptor(SemanticImplementationRequirement requirement, SemanticConcept concept)
    {
        var type = Model(SemanticTypeReference.ForConcept(concept.Id));
        return Rule(
            requirement,
            new("Artifact", type, false, false, new(SemanticContextSourceKinds.ConceptValue, concept.Id, "value")),
            new("Value", type, false, false, new(SemanticContextSourceKinds.ConceptValue, concept.Id, "value")),
            null,
            string.Empty);
    }

    static SemanticContextSource CommandSubject(SemanticCommand command)
    {
        var identifier = command.Properties.FirstOrDefault(value => value.IsIdentifier);
        return identifier?.IsGenerated != false
            ? new(SemanticContextSourceKinds.Unavailable, null, string.Empty)
            : new(SemanticContextSourceKinds.CommandIdentifier, identifier.Id, identifier.Name);
    }

    static SemanticContextSource QuerySubject(SemanticKeyedQuery query) => query.Argument is not { Source: null }
        ? new(SemanticContextSourceKinds.Unavailable, null, string.Empty)
        : new(SemanticContextSourceKinds.QueryKey, query.Argument.Id, query.Argument.Name);

    static IEnumerable<SemanticTypedContextDescriptor> StateEntryDescriptors(
        SemanticApplication application,
        SemanticImplementationRequirement requirement,
        SemanticEventContract[] events,
        SemanticReadModel[] readModels)
    {
        if (!SupportsVersionOne(requirement, "pure"))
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
        if (!SupportsVersionOne(requirement, "pure"))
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
                var triggers = workflow.Nodes.Where(value => value.Kind == SemanticWorkflowNodeKind.Trigger).ToArray();
                var triggerEvents = triggers.Where(value => value.TriggerKind == SemanticWorkflowTriggerKind.Event).Select(value => value.Event).Distinct().ToArray();

                // A run that no event started has no trigger payload, so it gets a context without one, also beside event triggers.
                var runsWithoutEvent = triggerEvents.Length == 0 || triggers.Any(value => value.TriggerKind != SemanticWorkflowTriggerKind.Event);
                foreach (var id in runsWithoutEvent ? [.. triggerEvents, default] : triggerEvents)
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

    sealed class DescriptorSources
    {
        readonly SemanticApplication _application;
        readonly SemanticSlice[] _slices;
        readonly SemanticCommand[] _commands;
        readonly SemanticKeyedQuery[] _queries;
        readonly SemanticEventContract[] _events;
        readonly SemanticReadModel[] _readModels;

        public DescriptorSources(SemanticApplication application)
        {
            _application = application;
            _slices = application.Modules.SelectMany(AllSlices).ToArray();
            _commands = _slices.SelectMany(slice => slice.Commands).ToArray();
            _queries = _slices.SelectMany(slice => slice.Queries).ToArray();
            _events = _slices.SelectMany(slice => slice.Events).ToArray();
            _readModels = _slices.SelectMany(slice => slice.ReadModels).ToArray();
        }

        public IEnumerable<SemanticTypedContextDescriptor> Match(SemanticImplementationRequirement requirement) => requirement.Role switch
        {
            SemanticImplementationRole.CommandHandler => CommandsFor(requirement).Select(command => HandlerDescriptor(_application, requirement, command, _events, _readModels)),
            SemanticImplementationRole.ValueGeneration => GenerationDescriptors(requirement),
            SemanticImplementationRole.CommandValidation or SemanticImplementationRole.ConceptValidation or SemanticImplementationRole.RulePredicate => ValidationDescriptors(requirement),
            SemanticImplementationRole.ReducerTransition => ReducerDescriptors(requirement),
            SemanticImplementationRole.StateEntryBody => StateEntryDescriptors(_application, requirement, _events, _readModels),
            SemanticImplementationRole.WorkflowCompute => WorkflowComputeDescriptors(_application, requirement, _events, _readModels),
            SemanticImplementationRole.PolicyPredicate => PolicyDescriptors(requirement),
            _ => []
        };

        static bool MatchesGenerationRequirement(SemanticConcept concept, SemanticImplementationRequirement requirement) =>
            concept.Primitive == SemanticPrimitiveType.Text && !string.IsNullOrEmpty(requirement.Member) &&
            requirement.RequirementId == ImplementationRequirementIdentity.Create(concept.Id, requirement.Role, requirement.Member);

        IEnumerable<SemanticCommand> CommandsFor(SemanticImplementationRequirement requirement) => _commands.Where(value => value.Id == requirement.Source.SemanticId);

        IEnumerable<SemanticConcept> ConceptsFor(SemanticImplementationRequirement requirement) => _application.Concepts.Where(value => value.Id == requirement.Source.SemanticId);

        IEnumerable<SemanticTypedContextDescriptor> GenerationDescriptors(SemanticImplementationRequirement requirement)
        {
            if (!SupportsVersionOne(requirement, "provider-defined"))
            {
                throw new InvalidSemanticContract("ValueGeneration requires context/result version 1 and provider-defined capability.");
            }

            return ConceptsFor(requirement)
                .Where(concept => MatchesGenerationRequirement(concept, requirement))
                .Select(concept => Descriptor(requirement, concept.Id, Fixed("Now", SemanticContextRuntimeTokens.DateTime), Fixed("Tenant", SemanticContextRuntimeTokens.TenantId)));
        }

        IEnumerable<SemanticTypedContextDescriptor> ValidationDescriptors(SemanticImplementationRequirement requirement)
        {
            foreach (var descriptor in CommandsFor(requirement).SelectMany(command => CommandValidationDescriptors(requirement, command)))
            {
                yield return descriptor;
            }
            foreach (var concept in ConceptsFor(requirement).Where(concept => concept.Validations.Any(value => value.RequirementId == requirement.RequirementId)))
            {
                yield return ConceptValidationDescriptor(requirement, concept);
            }
        }

        IEnumerable<SemanticTypedContextDescriptor> ReducerDescriptors(SemanticImplementationRequirement requirement)
        {
            var transitions = from slice in _slices
                              from reducer in slice.Reducers
                              from transition in reducer.Transitions
                              where transition.RequirementId == requirement.RequirementId
                              select (Reducer: reducer, Transition: transition);
            foreach (var (reducer, transition) in transitions)
            {
                var state = ReducerState(reducer);
                var @event = _events.SingleOrDefault(value => value.Id == transition.EventContract);
                if (state is null || @event is null) continue;
                yield return Descriptor(
                    requirement,
                    reducer.ReadModel,
                    Shaped("State", state.Value.Id, SemanticContextSourceKinds.ReadModel, state.Value.Properties, true),
                    Shaped("Event", @event.Id, SemanticContextSourceKinds.CurrentEvent, @event.Properties) with { Source = new(SemanticContextSourceKinds.CurrentEvent, @event.Id, "Event") { EventRevision = @event.Revision } },
                    new("Key", Runtime(SemanticContextRuntimeTokens.Text), false, false, new(SemanticContextSourceKinds.EventSourceId, @event.Id, "eventSourceId")),
                    Fixed("Tenant", SemanticContextRuntimeTokens.TenantId),
                    Fixed("Occurred", SemanticContextRuntimeTokens.DateTime),
                    Fixed("SequenceNumber", SemanticContextRuntimeTokens.WholeNumber),
                    Derived("IsFirst", SemanticContextRuntimeTokens.Boolean, "State"));
            }
        }

        // A reducer that targets an event folds into the public event's own shape: that event is its state.
        (SemanticId Id, ImmutableArray<SemanticProperty> Properties)? ReducerState(SemanticReducer reducer) => reducer.Target == SemanticProjectionTargetKind.Event
            ? _events.Where(value => value.Id == reducer.ReadModel).Select(value => (value.Id, value.Properties)).Cast<(SemanticId Id, ImmutableArray<SemanticProperty> Properties)?>().SingleOrDefault()
            : _readModels.Where(value => value.Id == reducer.ReadModel).Select(value => (value.Id, value.Properties)).Cast<(SemanticId Id, ImmutableArray<SemanticProperty> Properties)?>().SingleOrDefault();

        IEnumerable<SemanticTypedContextDescriptor> PolicyDescriptors(SemanticImplementationRequirement requirement)
        {
            // Policy references in the ESM are name-only; use-site joins necessarily use the declared name.
            var policyNames = _application.Policies.Where(value => value.Condition is SemanticOpaquePolicyCondition opaque && opaque.RequirementId == requirement.RequirementId)
                .Select(value => value.Name).ToHashSet(StringComparer.Ordinal);
            foreach (var command in _commands.Where(value => References(value.Authorization, policyNames)))
            {
                var subject = CommandSubject(command);
                yield return Policy(requirement, command.Id, CommandInputs(command), subject);
            }
            foreach (var query in _queries.Where(value => References(value.Authorization, policyNames)))
            {
                yield return Policy(requirement, query.Id, SemanticQueryArguments.RequestKeyProperties(query), QuerySubject(query));
            }
        }
    }
}
