// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Indexing;

sealed class AuthoringReadiness(ApplicationSyntax application)
{
    readonly AuthoringProductionResolver _productions = new(application);
    readonly EffectiveSpecificationApplication _effective = SpecificationExamples.Expand(application);
    readonly Dictionary<SyntaxNode, SliceSyntax> _owners = Owners(application);
    readonly Dictionary<SyntaxNode, bool> _operations = new(ReferenceEqualityComparer.Instance);
    readonly HashSet<string> _identityDetails = (application.Identity?.Details ?? []).Select(detail => detail.Name).ToHashSet(StringComparer.Ordinal);
    readonly HashSet<string> _mappableIdentityPaths = MappableIdentityPaths(application).ToHashSet(StringComparer.Ordinal);
    readonly Dictionary<SyntaxNode, bool> _identityReads = new(ReferenceEqualityComparer.Instance);
    readonly ImmutableArray<Diagnostic> _complianceRefusals = SemanticModelBinder.ComplianceAdmissionDiagnostics(application);
    readonly Dictionary<SyntaxNode, bool> _complianceReadiness = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<SliceSyntax, string[]> _scopes = Scopes(application);
    readonly ILookup<string, (CommandSyntax Command, string[] Scope)> _commands = Scopes(application)
        .SelectMany(entry => entry.Key.Commands.Select(command => (Command: command, Scope: entry.Value))).ToLookup(entry => entry.Command.Name, StringComparer.Ordinal);
    readonly ILookup<string, ImportSyntax> _imports = application.Imports.ToLookup(import => import.Name, StringComparer.Ordinal);

    // Member readiness describes its own constructs and referenced command actions, not unrelated
    // application declarations. Model readiness separately includes every physical declaration.
    internal bool ModelSyntaxOnly => SyntaxOnly(application);

    internal string? ModelExecutionReadiness => ExecutionReadiness(application);

    internal bool SyntaxOnly(SyntaxNode node) => UnadmittedFeatures(node).Length > 0;

    internal string? ExecutionReadiness(SyntaxNode node, string? suffix = "use Authoring validation.")
    {
        var features = UnadmittedFeatures(node);
        if (features.Length == 0) return null;
        var awaitingAdmission = features.Where(feature => feature != "command handlers (PLAY0800)").ToArray();
        var reasons = new List<string>();
        if (awaitingAdmission.Length > 0) reasons.Add($"Not admitted by any supported executable model (ESM) version yet (PLAY0268): {string.Join(", ", awaitingAdmission)}");
        if (features.Contains("command handlers (PLAY0800)")) reasons.Add("command handlers require a constrained implementation attachment (PLAY0800)");

        return $"{string.Join("; ", reasons)}{(suffix is null ? "." : $"; {suffix}")}";
    }

    internal IEnumerable<string> ProducedEvents(CommandSyntax command) => command.Produces
        .Where(production => _owners.TryGetValue(command, out var slice) && _productions.IsEventProduction(production, slice))
        .Select(production => production.Event);

    static Dictionary<SyntaxNode, SliceSyntax> Owners(ApplicationSyntax application)
    {
        var owners = new Dictionary<SyntaxNode, SliceSyntax>(ReferenceEqualityComparer.Instance);
        void Feature(FeatureSyntax feature)
        {
            foreach (var slice in feature.Slices)
            {
                owners[slice] = slice;
                foreach (var command in slice.Commands) owners[command] = slice;
                foreach (var reaction in slice.Reactions) owners[reaction] = slice;
                foreach (var specification in slice.Specifications) owners[specification] = slice;
            }
            foreach (var nested in feature.Features) Feature(nested);
        }
        foreach (var module in application.Modules)
        {
            foreach (var feature in module.Features) Feature(feature);
        }

        return owners;
    }

    static Dictionary<SliceSyntax, string[]> Scopes(ApplicationSyntax application)
    {
        var scopes = new Dictionary<SliceSyntax, string[]>(ReferenceEqualityComparer.Instance);
        void Feature(FeatureSyntax feature, string[] parent)
        {
            string[] scope = [.. parent, feature.Name];
            foreach (var slice in feature.Slices) scopes[slice] = [.. scope, slice.Name];
            foreach (var nested in feature.Features) Feature(nested, scope);
        }
        foreach (var module in application.Modules)
        {
            foreach (var feature in module.Features) Feature(feature, [module.Name]);
        }

        return scopes;
    }

    static IEnumerable<string> Feature(bool present, string feature) => present ? [feature] : [];

    // A scalar detail maps whole; a query-sourced detail maps only through one scalar member of its read model.
    static IEnumerable<string> MappableIdentityPaths(ApplicationSyntax application)
    {
        var declarations = new ConsistencyDeclarations(application, ScreenplayValidator.ScopedSlices(application).ToArray());
        bool IsScalar(TypeRefSyntax type) => !type.IsCollection && application.Types?.Any(declared => declared.Name == type.Name) != true;
        foreach (var detail in application.Identity?.Details ?? [])
        {
            if (detail.Source is not QueryIdentitySourceSyntax source)
            {
                if (IsScalar(detail.Type)) yield return detail.Name;
                continue;
            }

            // Another slice can declare a read model of the same name, so follow the detail's own query.
            if (declarations.Resolve(source.Query, new([]), slice => slice.Queries, query => query.Name) is not { } query ||
                declarations.Resolve(query.Node.ReturnType.Name, query.Scope, slice => slice.ReadModels ?? [], model => model.Name) is not { } readModel)
            {
                continue;
            }

            foreach (var member in readModel.Node.Properties.Where(property => IsScalar(property.Type)))
            {
                yield return $"{detail.Name}.{member.Name}";
            }
        }
    }

    static bool ClockRefused(SyntaxNode node)
    {
        var walker = new ClockReadinessWalker();
        walker.Visit(node);
        return walker.Unadmitted;
    }

    string[] UnadmittedFeatures(SyntaxNode node)
    {
        const string streams = "property-path stream id mappings (#407)";
        IEnumerable<string> RouteFeatures(CommandStreamSyntax route) => Feature(
            new[] { route.StreamId?.Source }.Concat(route.StreamIdParts.Select(part => part.Source))
                .Any(source => source is PathExpressionSyntax path && path.Path.Contains('.', StringComparison.Ordinal)),
            streams)
            .Concat(Feature(!SemanticModelBinder.CompositeStreamIdsJoin && route.StreamIdParts.Any(), "composite stream ids (#462)"));
        IEnumerable<string> FixtureFeatures(SpecificationStreamSyntax? route, SpecificationNoStreamSyntax? unrouted) =>
            Feature(!SemanticModelBinder.SpecificationRoutesJoin && (route is not null || unrouted is not null), "specification event routes (#457)")
                .Concat(Feature(!SemanticModelBinder.CompositeStreamIdsJoin && route?.StreamIdParts.Any() == true, "composite stream ids (#462)"));
        IEnumerable<string> LocalFeatures() => node switch
        {
            QuerySyntax query => Feature(query.ByParts.Any() && (query.ReturnType.IsCollection || !query.ReturnType.IsOptional), "composite query by blocks on collections or required single results")
                .Concat(Feature(query.Filters.Any(filter => filter.Source is not null), "context-sourced query filters (#140)"))
                .Concat(Feature(query.Filters.Any() && !query.ReturnType.IsCollection, "query filters on single results (#140)"))
                .Concat(Feature(query.By?.Source is not null || query.ByParts.Any(part => part.Source is not null), "context-sourced query keys"))
                .Concat(Feature(query.Scope is not null, "explicit query scope"))
                .Concat(Feature(query.Performer is not null, "query performers"))
                .Concat(Feature(query.ComputedFields.Any(), "computed query fields (#1600)")),
            EventSourceSyntax source => source.Streams.SelectMany(UnadmittedFeatures),
            EventStreamSyntax stream => Feature(!SemanticModelBinder.CompositeStreamIdsJoin && stream.StreamIdParts.Any(), "composite stream ids (#462)"),
            EventStreamIdPartSyntax => Feature(!SemanticModelBinder.CompositeStreamIdsJoin, "composite stream ids (#462)"),
            CommandStreamSyntax route => RouteFeatures(route),
            SpecificationStreamSyntax route => FixtureFeatures(route, null),
            SpecificationNoStreamSyntax unrouted => FixtureFeatures(null, unrouted),
            SpecificationExampleSyntax example => FixtureFeatures(example.Stream, example.NoStream),
            CommandSyntax command =>
                (command.Stream is { } route ? RouteFeatures(route) : [])
                .Concat(Feature(command.Handler is not null && !DescribedCommandAdmission.IsDescribed(command) && !DescribedCommandAdmission.HasResultContract(command), "command handlers (PLAY0800)"))
                .Concat(Feature(DescribedCommandAdmission.IsDescribed(command) && DescribedCommandAdmission.Refusal(command) is not null, "command handlers")),
            SpecificationSyntax specification =>
                specification.Given.Concat(specification.ThenEvents)
                    .Concat(specification.WhenAppended is { } appended ? [appended] : [])
                    .SelectMany(occurrence => FixtureFeatures(occurrence.Stream, occurrence.NoStream))
                .Concat(Feature(!SemanticModelBinder.SpecificationRoutesJoin && HasSpecificationRoute(specification), "specification event routes (#457)"))
                .Concat(ActionCommands(specification).SelectMany(entry => UnadmittedFeatures(entry.Command))),
            ScenarioSyntax => ["scenarios (#394)"],
            SliceSyntax slice => slice.Commands.Cast<SyntaxNode>().Concat(slice.Reactions).Concat(slice.ReadModels ?? []).Concat(slice.Queries).Concat(slice.Specifications).Concat(slice.Examples).SelectMany(UnadmittedFeatures),
            ApplicationSyntax => application.EventSources.SelectMany(UnadmittedFeatures)
                .Concat(_owners.Keys.OfType<SliceSyntax>().SelectMany(UnadmittedFeatures))
                .Concat(_effective.ResolvedExamples.Select(example => example.Example).SelectMany(UnadmittedFeatures))
                .Concat(Feature(application.Modules.Any(module => ScreenplayValidator.AllFeaturesScoped(module.Features, [module.Name]).Any(entry => entry.Feature.Scenarios.Any())), "scenarios (#394)")),
            _ => []
        };

        return [.. LocalFeatures().Concat(Feature(ClockRefused(node), "clock operands outside command rules (decisions 0106 and 0107)"))
            .Concat(Feature(ComplianceRefused(node), "concept compliance on enum/identity concepts or explicit subject lineage (ESM v13)"))
            .Concat(Feature(IdentityDetailsRead(node), "identity detail reads outside scalar command event mappings (decision 0204)"))
            .Concat(Feature(Operations(node), "operations and systems (#301)"))
            .Concat(Feature(application.SourceOptions.NumericMode == NumericMode.Exact, "exact numbers (#285)"))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(feature => feature switch
            {
                "exact numbers (#285)" => 0,
                "operations and systems (#301)" => 2,
                streams => 3,
                _ => 4
            })];
    }

    bool ComplianceRefused(SyntaxNode node)
    {
        if (_complianceRefusals.IsEmpty) return false;
        if (_complianceReadiness.TryGetValue(node, out var cached)) return cached;
        var walker = new ComplianceReadinessWalker(_complianceRefusals);
        walker.Visit(node);
        _complianceReadiness[node] = walker.Unadmitted;

        return walker.Unadmitted;
    }

    bool HasSpecificationRoute(SpecificationSyntax specification)
    {
        var effective = _effective.Specifications.FirstOrDefault(pair => ReferenceEquals(pair.Authored, specification))?.Effective ?? specification;

        return effective.Given.Concat(effective.ThenEvents).Concat(effective.WhenAppended is { } appended ? [appended] : [])
            .Any(occurrence => occurrence.Stream is not null || occurrence.NoStream is not null) ||
            (effective.WhenRedelivered is { } locator && (locator.Stream is not null || locator.NoStream is not null));
    }

    (CommandSyntax Command, string[] Scope)[] ActionCommands(SpecificationSyntax specification)
    {
        if (specification.When is null || !_owners.TryGetValue(specification, out var slice)) return [];
        var from = _scopes[slice];
        (CommandSyntax Command, string[] Scope)[] Candidates(string reference)
        {
            var segments = reference.Split('.');
            var named = _commands[segments[^1]].ToArray();
            var qualifiers = segments[..^1];
            if (qualifiers.Length > 0)
                return [.. named.Where(entry => qualifiers.Length <= entry.Scope.Length && entry.Scope.Skip(entry.Scope.Length - qualifiers.Length).SequenceEqual(qualifiers, StringComparer.Ordinal))];
            for (var depth = from.Length; depth >= 0; depth--)
            {
                var visible = named.Where(entry => depth <= entry.Scope.Length && from.Take(depth).SequenceEqual(entry.Scope.Take(depth), StringComparer.Ordinal)).ToArray();
                if (visible.Length > 0) return visible;
            }

            return [];
        }
        var command = _effective.Specifications.FirstOrDefault(value => ReferenceEquals(value.Authored, specification))?.Effective.When?.CommandType ?? specification.When.CommandType;
        var candidates = Candidates(command);
        if (candidates.Length == 0 && _imports[command].ToArray() is [var imported]) candidates = Candidates(imported.QualifiedName);

        return candidates;
    }

    // A model that declares an ability admits its systems (ESM v50, #1250); operations stay syntax-only.
    bool AbilitiesAdmitted() => application.Systems.Any(system => system.Abilities.Any());

    bool Operations(SyntaxNode node)
    {
        if (_operations.TryGetValue(node, out var cached)) return cached;
        var result = node switch
        {
            SystemSyntax => !AbilitiesAdmitted(),
            OperationSyntax => true,
            ApplicationSyntax => (application.Systems.Any() && !AbilitiesAdmitted()) || _owners.Keys.OfType<SliceSyntax>().Any(Operations),
            CommandSyntax command => _owners.TryGetValue(command, out var slice) && command.Produces.Any(production => !_productions.IsEventProduction(production, slice)),
            SpecificationSyntax specification => specification.GivenOperationFailures.Any() || specification.ThenOperations.Any() || specification.ThenCompensated.Any() || ActionCommands(specification).Any(entry => Operations(entry.Command)),
            SliceSyntax slice => OperationDeclarations.In(slice).Any() || slice.Commands.Any(Operations) || slice.Specifications.Any(Operations) || slice.Reactions.SelectMany(reaction => reaction.Triggers).SelectMany(trigger => trigger.Produces ?? []).Any(production => !_productions.IsEventProduction(production, slice)),
            _ => false
        };
        _operations[node] = result;

        return result;
    }

    bool IdentityDetailsRead(SyntaxNode node)
    {
        if (_identityDetails.Count == 0) return false;
        if (_identityReads.TryGetValue(node, out var cached)) return cached;
        var walker = new IdentityReadinessWalker(_identityDetails, _mappableIdentityPaths);
        switch (node)
        {
            case ApplicationSyntax value: walker.VisitApplication(value); break;
            case ModuleSyntax value: walker.VisitModule(value); break;
            case FeatureSyntax value: walker.VisitFeature(value); break;
            case SliceSyntax value: walker.VisitSlice(value); break;
            case CommandSyntax value: walker.VisitCommand(value); break;
            case QuerySyntax value: walker.VisitQuery(value); break;
            case EventSyntax value: walker.VisitEvent(value); break;
            case PolicySyntax value: walker.VisitPolicy(value); break;
            case ReactionSyntax value: walker.VisitReaction(value); break;
            case ReactionTriggerSyntax value: walker.VisitReactionTrigger(value); break;
            case CaptureSyntax value: walker.VisitCapture(value); break;
            case ProjectionSyntax value: walker.VisitProjection(value); break;
            case ReducerSyntax value: walker.VisitReducer(value); break;
            case SpecificationSyntax value: walker.VisitSpecification(value); break;
            case ExpressionSyntax value: walker.VisitExpression(value); break;
            default: walker.VisitNode(node); break;
        }
        _identityReads[node] = walker.Unadmitted;

        return walker.Unadmitted;
    }

    sealed class ClockReadinessWalker : ScreenplaySyntaxWalker
    {
        static readonly Dictionary<Type, Action<ClockReadinessWalker, SyntaxNode>> _visits = new()
        {
            [typeof(ApplicationSyntax)] = (walker, node) => walker.VisitApplication((ApplicationSyntax)node),
            [typeof(ModuleSyntax)] = (walker, node) => walker.VisitModule((ModuleSyntax)node),
            [typeof(FeatureSyntax)] = (walker, node) => walker.VisitFeature((FeatureSyntax)node),
            [typeof(SliceSyntax)] = (walker, node) => walker.VisitSlice((SliceSyntax)node),
            [typeof(CommandSyntax)] = (walker, node) => walker.VisitCommand((CommandSyntax)node),
            [typeof(SpecificationSyntax)] = (walker, node) => walker.VisitSpecification((SpecificationSyntax)node),
            [typeof(ReactionSyntax)] = (walker, node) => walker.VisitReaction((ReactionSyntax)node),
            [typeof(ScreenSyntax)] = (walker, node) => walker.VisitScreen((ScreenSyntax)node),
            [typeof(ScreenGuardedActionSyntax)] = (walker, node) => walker.VisitScreenGuardedAction((ScreenGuardedActionSyntax)node),
            [typeof(ScreenActionAlternativeSyntax)] = (walker, node) => walker.VisitScreenActionAlternative((ScreenActionAlternativeSyntax)node)
        };

        public bool Unadmitted { get; private set; }

        public void Visit(SyntaxNode node)
        {
            if (_visits.TryGetValue(node.GetType(), out var visit)) visit(this, node);
            else if (node is ConditionSyntax condition) VisitCondition(condition);
            else if (node is ExpressionSyntax expression) VisitExpression(expression);
            else VisitNode(node);
        }

        // ESM v37 admits the application calendar, command calendars, given time zone and the clock in command rules;
        // a clock operand anywhere else (reactions, screens) stays refused by the binder.
        public override void VisitCommand(CommandSyntax syntax)
        {
        }

        public override void VisitNode(SyntaxNode node) => Unadmitted |= node is ClockOffsetExpressionSyntax or DateOfExpressionSyntax;
    }

    sealed class ComplianceReadinessWalker(ImmutableArray<Diagnostic> refusals) : ScreenplaySyntaxWalker
    {
        static readonly Dictionary<Type, Action<ComplianceReadinessWalker, SyntaxNode>> _visits = new()
        {
            [typeof(ApplicationSyntax)] = static (walker, node) => walker.VisitApplication((ApplicationSyntax)node),
            [typeof(ModuleSyntax)] = static (walker, node) => walker.VisitModule((ModuleSyntax)node),
            [typeof(FeatureSyntax)] = static (walker, node) => walker.VisitFeature((FeatureSyntax)node),
            [typeof(SliceSyntax)] = static (walker, node) => walker.VisitSlice((SliceSyntax)node),
            [typeof(ConceptSyntax)] = static (walker, node) => walker.VisitConcept((ConceptSyntax)node),
            [typeof(EventSyntax)] = static (walker, node) => walker.VisitEvent((EventSyntax)node),
            [typeof(EventSourceSyntax)] = static (walker, node) => walker.VisitEventSource((EventSourceSyntax)node),
            [typeof(EventStreamSyntax)] = static (walker, node) => walker.VisitEventStream((EventStreamSyntax)node),
            [typeof(CommandSyntax)] = static (walker, node) => walker.VisitCommand((CommandSyntax)node),
            [typeof(ReactionSyntax)] = static (walker, node) => walker.VisitReaction((ReactionSyntax)node),
            [typeof(ReactionTriggerSyntax)] = static (walker, node) => walker.VisitReactionTrigger((ReactionTriggerSyntax)node),
            [typeof(ProducesSyntax)] = static (walker, node) => walker.VisitProduces((ProducesSyntax)node)
        };

        internal bool Unadmitted { get; private set; }

        public override void VisitNode(SyntaxNode node) => Unadmitted |= refusals.Any(refusal => refusal.Location == node.Location);

        public override void VisitConcept(ConceptSyntax syntax)
        {
            Unadmitted |= refusals.Any(refusal => refusal.Message.StartsWith($"Concept '{syntax.Name}'", StringComparison.Ordinal));
            base.VisitConcept(syntax);
        }

        internal void Visit(SyntaxNode node)
        {
            var visit = _visits.FirstOrDefault(entry => entry.Key.IsInstanceOfType(node)).Value ?? (static (walker, value) => walker.VisitNode(value));
            visit(this, node);
        }
    }

    sealed class IdentityReadinessWalker(IReadOnlySet<string> details, IReadOnlySet<string> mappablePaths) : ScreenplaySyntaxWalker
    {
        readonly HashSet<ExpressionSyntax> _recordedValues = new(ReferenceEqualityComparer.Instance);

        internal bool Unadmitted { get; private set; }

        public override void VisitIdentity(IdentitySyntax syntax)
        {
            // The declaration's own source is not an executable detail read.
        }

        public override void VisitCommand(CommandSyntax syntax)
        {
            var values = syntax.Produces.SelectMany(production => production.Mappings).Select(mapping => mapping.Source)
                .OfType<IdentityExpressionSyntax>().Where(expression => mappablePaths.Contains(expression.Path)).ToArray();
            _recordedValues.UnionWith(values);
            base.VisitCommand(syntax);
            _recordedValues.ExceptWith(values);
        }

        public override void VisitComparisonCondition(ComparisonConditionSyntax syntax)
        {
            const string Identity = "$identity.";
            if (syntax.LeftExpression is null && syntax.Left.StartsWith(Identity, StringComparison.Ordinal) && details.Contains(syntax.Left[Identity.Length..].Split('.')[0]))
                Unadmitted = true;
            base.VisitComparisonCondition(syntax);
        }

        public override void VisitIdentityExpression(IdentityExpressionSyntax syntax)
        {
            if (!_recordedValues.Contains(syntax) && details.Contains(syntax.Path.Split('.')[0])) Unadmitted = true;
        }
    }
}
