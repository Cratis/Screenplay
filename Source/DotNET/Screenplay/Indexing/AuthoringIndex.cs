// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Syntax.Specifications;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Indexing;

sealed class AuthoringIndex : ScreenplaySyntaxWalker
{
    readonly List<AuthoredDeclaration> _declarations = [];
    readonly List<AuthoredReference> _references = [];
    readonly HashSet<int> _projectionTargets = [];
    readonly List<ApplicationSyntax> _applications = [];
    readonly List<string> _scope = [];
    readonly List<ReadOwner> _hierarchy = [];
    readonly ReadOwnership _ownership = new();
    readonly Dictionary<SyntaxNode, AuthoredDeclaration> _owners = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<(string Kind, string Name, string Scope), AuthoredDeclaration> _scaffolds = [];
    AuthoringReferences _queries = null!;
    Lazy<WorkspacePropertyLinks> _propertyLinks = null!;
    bool _inRefusal;
    ConstraintSyntax? _constraint;
    SpecificationSyntax? _specification;
    int _scenarioDepth;

    internal EventSourceReadConfidence? SourceConfidence { get; set; }

    internal AuthoringReadiness Readiness { get; private set; } = null!;

    internal IEnumerable<AuthoredDeclaration> Declarations => _declarations;
    internal IEnumerable<AuthoredReference> References => _references;

    internal WorkspacePropertyLinks PropertyLinks => _propertyLinks.Value;

    internal IEnumerable<ReferenceResolution> ResolvedReferences => _queries.ResolvedReferences;

    internal int ResolutionCount => _queries.ResolutionCount;

    internal int CandidateInspectionCount => _queries.CandidateInspectionCount;

    /// <inheritdoc/>
    public override void VisitApplication(ApplicationSyntax syntax)
    {
        _applications.Add(syntax);
        Readiness ??= new(syntax);
        _ownership.VisitApplication(syntax);
        base.VisitApplication(syntax);
    }

    /// <inheritdoc/>
    public override void VisitApplicationContext(ApplicationContextSyntax syntax)
    {
        Declare("Context", "context", syntax, syntax.Description, new { authoringMetadata = true, syntaxOnly = Readiness.SyntaxOnly(syntax), executionReadiness = Readiness.ExecutionReadiness(syntax) });
        _scope.Add("context");
        base.VisitApplicationContext(syntax);
        _scope.RemoveAt(_scope.Count - 1);
    }

    /// <inheritdoc/>
    public override void VisitIdentity(IdentitySyntax syntax)
    {
        Declare("Identity", "identity", syntax, syntax.Description, new { syntaxOnly = true, authoringMetadata = true });
        _scope.Add("identity");
        base.VisitIdentity(syntax);
        _scope.RemoveAt(_scope.Count - 1);
    }

    /// <inheritdoc/>
    public override void VisitOnboarding(OnboardingSyntax syntax)
    {
        Declare("Onboarding", "onboarding", syntax, null, new { syntaxOnly = true, authoringMetadata = true });
        _scope.Add("onboarding");
        base.VisitOnboarding(syntax);
        _scope.RemoveAt(_scope.Count - 1);
    }

    /// <inheritdoc/>
    public override void VisitEventSource(EventSourceSyntax syntax)
    {
        _ownership.VisitEventSource(syntax);
        Declare("EventSource", syntax.Name, syntax, syntax.Description, new { syntaxOnly = Readiness.SyntaxOnly(syntax), executionReadiness = Readiness.ExecutionReadiness(syntax) });
        _scope.Add(syntax.Name);
        base.VisitEventSource(syntax);
        _scope.RemoveAt(_scope.Count - 1);
    }

    /// <inheritdoc/>
    public override void VisitModule(ModuleSyntax syntax)
    {
        var declaration = Declare("Module", syntax.Name, syntax, syntax.Description);
        _hierarchy.Add(declaration.Owner);
        _scope.Add(syntax.Name);
        base.VisitModule(syntax);
        _scope.RemoveAt(_scope.Count - 1);
        _hierarchy.RemoveAt(_hierarchy.Count - 1);
    }

    /// <inheritdoc/>
    public override void VisitFeature(FeatureSyntax syntax)
    {
        var declaration = Declare("Feature", syntax.Name, syntax, syntax.Description);
        _hierarchy.Add(declaration.Owner);
        _scope.Add(syntax.Name);
        base.VisitFeature(syntax);
        _scope.RemoveAt(_scope.Count - 1);
        _hierarchy.RemoveAt(_hierarchy.Count - 1);
    }

    /// <inheritdoc/>
    public override void VisitSlice(SliceSyntax syntax)
    {
        var declaration = Declare("Slice", syntax.Name, syntax, syntax.Description, new { syntaxOnly = Readiness.SyntaxOnly(syntax), executionReadiness = Readiness.ExecutionReadiness(syntax) });
        _hierarchy.Add(declaration.Owner);
        _scope.Add(syntax.Name);
        base.VisitSlice(syntax);
        _scope.RemoveAt(_scope.Count - 1);
        _hierarchy.RemoveAt(_hierarchy.Count - 1);
    }

    /// <inheritdoc/>
    public override void VisitConstraint(ConstraintSyntax syntax)
    {
        var previous = _constraint;
        _constraint ??= syntax;
        base.VisitConstraint(syntax);
        _constraint = previous;
    }

    /// <inheritdoc/>
    public override void VisitInvocationRefusal(InvocationRefusalSyntax syntax)
    {
        _inRefusal = true;
        base.VisitInvocationRefusal(syntax);
        _inRefusal = false;
    }

    /// <inheritdoc/>
    public override void VisitNode(SyntaxNode node)
    {
        switch (node)
        {
            case CommandSyntax value: Declare("Command", value.Name, value, value.Description, new { produces = Readiness.ProducedEvents(value), generatedProperties = value.Properties.Where(property => property.IsGenerated).Select(property => property.Name), response = value.Response, authoredRoute = value.Stream, ambiguousStreamCandidates = value.StreamCandidates, syntaxOnly = Readiness.SyntaxOnly(value), executionReadiness = Readiness.ExecutionReadiness(value, null) }); break;
            case EventStreamSyntax value: Declare("EventStream", value.Name, value, value.Description, new { syntaxOnly = Readiness.SyntaxOnly(value), executionReadiness = Readiness.ExecutionReadiness(value) }); break;
            case SystemSyntax value: Declare("System", value.Name, value, value.Description, new { syntaxOnly = true, executionReadiness = Readiness.ExecutionReadiness(value) }); break;
            case OperationSyntax value: Declare("Operation", value.Name, value, value.Description, new { syntaxOnly = true, executionReadiness = Readiness.ExecutionReadiness(value) }); break;
            case QuerySyntax value: Declare("Query", value.Name, value); break;
            case EventSyntax value: Declare("Event", value.Name, value, value.Description); break;
            case ReadModelSyntax value: Declare("ReadModel", value.Name, value); break;
            case ScreenSyntax value: Declare("Screen", value.Name, value, value.Description); break;
            case ShapeSyntax value: Declare("Shape", value.Name, value, value.Description); break;
            case ConceptSyntax value: Declare("Concept", value.Name, value, value.Description); break;
            case PurposeSyntax value: Declare("Purpose", value.Name, value, value.Description, new { reportOnly = true }); break;
            case TypeSyntax value: Declare("Type", value.Name, value); break;
            case PolicySyntax value: Declare("Policy", value.Name, value, value.Description); break;
            case AudienceSyntax value: Declare("Audience", value.Name, value, value.Description); break;
            case AvailabilitySyntax value: Declare("Availability", value.Name, value, value.Description); break;
            case RehearsalSyntax value: Declare("Rehearsal", value.Name, value, value.Description); break;
            case RoleSyntax value: Declare("Role", value.Name, value, value.Description, new { carries = value.Carries.Select(carried => carried.Role).ToArray(), operatorOnly = value.OperatorOnly }); break;
            case GroupSyntax value: Declare("Group", value.Name, value, value.Description); break;
            case PersonaSyntax value: Declare("Persona", value.Name, value); break;
            case UserSyntax value: Declare("User", value.Name, value); break;
            case StorylineSyntax value: Declare("Storyline", value.Name, value, value.Description); break;
            case SinkSyntax value: Declare("Sink", value.Name, value, details: new { kind = value.Stores == SinkKind.Graphs ? "graphs" : "readmodels", realizationMetadata = true }); break;
            case ContextMemberSyntax value: Declare("ContextMember", value.Name, value, details: new { type = "time zone", syntaxOnly = Readiness.SyntaxOnly(value), executionReadiness = Readiness.ExecutionReadiness(value) }); break;
            case ProvideSyntax value: Declare("Provide", value.Name, value, details: new { value.Type, source = value.Source switch { QueryProvideSourceSyntax => "query", HostProvideSourceSyntax => "host", ValueProvideSourceSyntax => "value", CodeProvideSourceSyntax => "code", _ => "file" }, opaque = value.Source is HostProvideSourceSyntax or CodeProvideSourceSyntax or FileProvideSourceSyntax, syntaxOnly = true, authoringMetadata = true }); break;
            case IdentityDetailSyntax value: Declare("IdentityDetail", value.Name, value, details: new { value.Type, value.Source, syntaxOnly = true, authoringMetadata = true }); break;
            case LayoutSyntax value: Declare("Layout", value.Name, value); break;
            case ScreenTemplateSyntax value: Declare("ScreenTemplate", value.Name, value); break;
            case DialogTemplateSyntax value: Declare("DialogTemplate", value.Name, value); break;
            case FormSyntax value: Declare("Form", value.Name, value, value.Description); break;
            case OutletSyntax { Kind: not null } value: Declare("ContributionPoint", value.Name, value); break;
            case UiProfileSyntax value: Declare("UiProfile", value.Name, value); break;
            case ThemeSyntax value: Declare("Theme", value.Name, value); break;
            case DesignSystemSyntax value: Declare("DesignSystem", value.Name, value); break;
            case SampleDataPackSyntax value: Declare("SampleDataPack", value.Name, value); break;
            case TriggerSyntax value: Declare("Trigger", value.Name, value); break;
            case StateMachineSyntax value: Declare("StateMachine", value.Name, value, value.Description); break;
            case WorkflowSyntax value: Declare("Workflow", value.Name, value, value.Description); break;
            case ReactionSyntax value: Declare("Reaction", value.Name, value, value.Description); break;
            case ProjectionSyntax value: Declare("Projection", value.Name, value, value.Description); break;
            case ReducerSyntax value: Declare("Reducer", value.Name, value); break;
            case CaptureSyntax value: Declare("Capture", value.Name, value); break;
            case ConstraintSyntax value when ReferenceEquals(value, _constraint): Declare("Constraint", value.Name, value, value.Description); break;
            case SpecificationExampleSyntax value:
                Declare("Example", value.Name, value, value.Description, new { value.Type, value.Values, value.For, value.GeneratedValues });
                break;
            case SpecificationSyntax value when _scenarioDepth == 0:
                Declare("Specification", value.Name, value, details: new
                {
                    generatedValues = value.When?.GeneratedValues,
                    thenReturns = value.ThenReturns,
                    syntaxOnly = Readiness.SyntaxOnly(value),
                    executionReadiness = Readiness.ExecutionReadiness(value),
                    given = value.Given.Select(item => item.EventType),
                    when = value.When?.CommandType,
                    whenAppendedEvent = value.WhenAppended?.EventType,
                    thenDenied = value.ThenDenied is not null,
                    then = value.ThenEvents.Select(item => item.EventType),
                    errors = value.ThenErrors.Select(item => item.Name),
                    queries = value.ThenQueries.Select(item => item.Query)
                });
                break;
        }

        RegisterReferences(node);
    }

    /// <inheritdoc/>
    public override void VisitScenario(ScenarioSyntax syntax)
    {
        var declaration = Declare("Scenario", syntax.Name, syntax, syntax.Description, new { steps = syntax.Steps.Select(step => step.Name), syntaxOnly = true });
        _hierarchy.Add(declaration.Owner);
        _scenarioDepth++;
        base.VisitScenario(syntax);
        _scenarioDepth--;
        _hierarchy.RemoveAt(_hierarchy.Count - 1);
    }

    /// <inheritdoc/>
    public override void VisitSpecification(SpecificationSyntax syntax)
    {
        _specification = syntax;
        base.VisitSpecification(syntax);
        _specification = null;
    }

    /// <inheritdoc/>
    public override void VisitSpecificationParameter(SpecificationParameterSyntax syntax)
    {
        _scope.Add(_specification!.Name);
        Declare("SpecificationParameter", syntax.Name, syntax);
        base.VisitSpecificationParameter(syntax);
        _scope.RemoveAt(_scope.Count - 1);
    }

    /// <inheritdoc/>
    public override void VisitSpecificationCase(SpecificationCaseSyntax syntax)
    {
        _scope.Add(_specification!.Name);
        Declare("SpecificationCase", syntax.Name, syntax);
        base.VisitSpecificationCase(syntax);
        _scope.RemoveAt(_scope.Count - 1);
    }

    /// <inheritdoc/>
    public override void VisitCaseValueExpression(CaseValueExpressionSyntax syntax)
    {
        if (_specification is not null)
        {
            _references.Add(new(syntax.Parameter, ["SpecificationParameter"], [.. _scope, _specification.Name], syntax.Location, "caseParameter", _owners.GetValueOrDefault(_specification)?.Owner));
        }
        base.VisitCaseValueExpression(syntax);
    }

    internal void Initialize(ApplicationSyntax application) => Readiness = new(application);

    internal void Complete(ApplicationSyntax? application)
    {
        if (application is not null)
        {
            LogicalDeclarations.Complete(_declarations, application);
        }

        SpecializeProjectionTargets();
        RemovePrimitiveTimeReferences();
        _declarations.AddRange([.. LogicalReadModels.From(_declarations)]);
        var productions = new ProductionInventory([.. _declarations]);
        var sources = _declarations.Where(declaration => declaration.Kind == "EventSource" && declaration.Scope.Length == 0)
            .ToLookup(declaration => declaration.Name, StringComparer.Ordinal);
        for (var referenceIndex = 0; referenceIndex < _references.Count; referenceIndex++)
        {
            var reference = _references[referenceIndex];
            if (reference.Kinds.Contains("EventSource", StringComparer.Ordinal) || reference.Kinds.Contains("EventStream", StringComparer.Ordinal))
            {
                var parts = reference.Name.Split('.');
                var confidence = SourceConfidence?.Resolve(parts[0], reference.Kinds.Contains("EventStream", StringComparer.Ordinal) ? parts.ElementAtOrDefault(1) ?? string.Empty : null);
                _references[referenceIndex] = reference with
                {
                    AmbiguousSourceOwner = reference.AmbiguousSourceOwner || sources[parts[0]].Count() > 1 || confidence?.State == "ambiguous",
                    IncompleteSourceOwner = confidence?.State == "incomplete",
                    SourceConfidenceReasons = confidence?.Reasons ?? []
                };
            }
        }
        for (var index = 0; index < _references.Count; index++)
        {
            var reference = _references[index];
            if (reference.Role is not ("produces" or "refusalProduces")) continue;
            var targets = productions.ResolveReference(reference.Name, reference.Scope);
            _references[index] = reference with { Kinds = targets is [var target] ? [target.Kind] : ["Event", "Operation"] };
        }
        _queries = new(_declarations, _references, productions, application?.Imports.Select(import => import.Name) ?? []);
        _propertyLinks = new(() => new(WorkspacePropertyLinks.Entries(_applications), this));
    }

    internal AuthoredDeclaration[] Resolve(AuthoredReference reference) => _queries.Resolve(reference);

    internal ReferenceEdge ResolveProduction(string name, string[] scope)
    {
        var reference = new AuthoredReference(name, ["Event", "Operation"], scope, new(0, 0, string.Empty), "production", null)
        {
            UseProductionCandidates = true
        };

        return new(reference, Resolve(reference));
    }

    internal AuthoredDeclaration[] Find(string address, string kind)
    {
        var matches = _queries.Find(address, kind);
        if (matches.Length > 0 || kind != "Specification") return matches;

        return [.. _declarations.Where(declaration => declaration.Syntax is SpecificationSyntax).SelectMany(declaration =>
            ((SpecificationSyntax)declaration.Syntax).Cases.Where(row => string.Join('.', declaration.Scope.Append($"{declaration.Name}_{row.Name}")) == address)
                .Select(row => declaration with { Case = row.Name }))];
    }

    internal bool HasExactOwnershipCollision(string kind, string name, string[] scope) => _queries.HasExactOwnershipCollision(kind, name, scope);

    internal IEnumerable<ReferenceResolution> Incoming(AuthoredDeclaration declaration) => _queries.Incoming(declaration);

    internal IEnumerable<AuthoredReference> Outgoing(ReadOwner owner) => _queries.Outgoing(owner);

    internal IEnumerable<AuthoredReference> Outgoing(string ownerAddress) => _queries.Outgoing(ownerAddress);

    static SourceLocation ReferenceLocation(SyntaxNode node) => node switch
    {
        CommandStreamSyntax route => route.ReferenceLocation,
        SpecificationStreamSyntax route => route.ReferenceLocation,
        _ => node.Location
    };

    static bool HasVariants(IEnumerable<ProjectionBlockSyntax> blocks) => blocks.Any(block => block switch
    {
        ProjectionVariantSyntax => true,
        ChildrenSyntax children => HasVariants(children.Blocks),
        NestedSyntax nested => HasVariants(nested.Blocks),
        _ => false
    });

    static bool IsBareProjectionTarget(string name)
    {
        if (name.Length == 0) return false;

        return !name.Contains('.', StringComparison.Ordinal);
    }

    static bool IsLocalEventTarget(AuthoredReference reference, Dictionary<string, string[]> targets)
    {
        if (!targets.TryGetValue(reference.Name, out var scope)) return false;

        return scope.SequenceEqual(reference.Scope, StringComparer.Ordinal);
    }

    // 'Time' is the primitive unless the application claims the name, so only a claimed use refers to anything.
    void RemovePrimitiveTimeReferences()
    {
        if (_applications.Exists(PrimitiveNames.Claims)) return;
        _references.RemoveAll(reference => reference.Name == PrimitiveNames.Time && reference.Kinds.Contains("Concept", StringComparer.Ordinal) &&
            !_declarations.Exists(declaration => declaration.Name == reference.Name && reference.Kinds.Contains(declaration.Kind, StringComparer.Ordinal)));
    }

    void RegisterReferences(SyntaxNode node)
    {
        var owningSyntax = _ownership.For(node);
        var owner = owningSyntax is null ? null : _owners.GetValueOrDefault(owningSyntax);
        foreach (var reference in ReferenceKinds.For(node, owningSyntax))
        {
            var role = ReferenceRole(node, reference.Role, owningSyntax);
            TrackProjectionTarget(node, role);
            _references.Add(new(reference.Name, reference.Kinds, owningSyntax is IdentityDetailSyntax ? [] : [.. _scope], ReferenceLocation(node), role, owner?.Owner)
            {
                UseProductionCandidates = node is ProducesSyntax or SpecificationOperationSyntax or SpecificationOperationFailureSyntax or SpecificationCompensatedSyntax,
                AmbiguousSourceOwner = node is CommandStreamSyntax { PropertyCandidate: not null }
            });
        }
    }

    string ReferenceRole(SyntaxNode node, string role, SyntaxNode? owningSyntax)
    {
        var owner = owningSyntax is null ? null : _owners.GetValueOrDefault(owningSyntax);
        var refusalProduction = _inRefusal && node is ProducesSyntax;

        return (refusalProduction, owner?.Syntax) switch
        {
            (true, _) => "refusalProduces",
            (_, SpecificationSyntax specification) => SpecificationReferenceRoles.For(specification, node, role),
            _ => role
        };
    }

    void TrackProjectionTarget(SyntaxNode node, string role)
    {
        if (role != "builds") return;
        if (node is not ProjectionSyntax { ReadModel: not null } projection) return;
        if (HasVariants(projection.Blocks)) return;
        _projectionTargets.Add(_references.Count);
    }

    Dictionary<string, string[]> ProjectionEventTargets()
    {
        // Only declared names participate: inferred views must not change this eligibility boundary.
        var readModels = _declarations.Where(declaration => declaration.Kind == "ReadModel")
            .Select(declaration => declaration.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return _declarations.Where(declaration => declaration.Kind == "Event")
            .GroupBy(declaration => declaration.Name, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() == 1).Select(group => group.Single())
            .Where(declaration => IsBareProjectionTarget(declaration.Name) && !readModels.Contains(declaration.Name))
            .ToDictionary(declaration => declaration.Name, declaration => declaration.Scope, StringComparer.Ordinal);
    }

    void SpecializeProjectionTargets()
    {
        var targets = ProjectionEventTargets();
        foreach (var index in _projectionTargets.Where(index => IsLocalEventTarget(_references[index], targets)))
        {
            _references[index] = _references[index] with { Kinds = ["Event"] };
        }
    }

    AuthoredDeclaration Declare(string kind, string name, SyntaxNode node, string? description = null, object? details = null)
    {
        var key = (kind, name, AuthoringReferences.ScopeKey(_scope));
        var isScaffold = kind == "Module" || kind == "Feature";
        if (isScaffold && _scaffolds.TryGetValue(key, out var scaffold))
        {
            scaffold.Parts.Add(node);
            _owners[node] = scaffold;
            return scaffold;
        }

        var declaration = new AuthoredDeclaration(kind, name, [.. _scope], node.Location, description, details, node) { Hierarchy = [.. _hierarchy] };
        _declarations.Add(declaration);
        _owners[node] = declaration;
        if (isScaffold)
        {
            _scaffolds.Add(key, declaration);
        }

        return declaration;
    }
}
