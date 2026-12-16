// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Completeness;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Indexing;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Comparison;

internal static partial class StructuralComparison
{
    sealed class Snapshot
    {
        // The executable model names and references these declarations by name rather than semantic ID.
        // Workflow, node, persona, theme and storyline IDs are not catalog-backed yet.
        static readonly HashSet<string> _nameIdentifiedKinds = ["Policy", "Constraint", "Workflow", "WorkflowNode", "Persona", "Theme", "Storyline"];

        readonly AuthoringSnapshot _source;
        readonly WorkspaceSyntaxIndex _syntax;
        readonly bool _sourceComplete;
        readonly bool _matchByAddress;
        readonly bool _declarationLevelOnly;
        readonly Dictionary<string, WorkspaceSyntaxEntry[]> _physical;
        readonly Dictionary<(string Kind, string Address), AuthoredDeclaration[]> _indexed;
        readonly Dictionary<(string Name, SourceLocation Location), SpecificationSyntax> _effectiveSpecifications;
        readonly bool _exampleExpansionFailed;
        readonly HashSet<string> _storedTypeNames;
        readonly int _invalidEnumerations;

        internal Snapshot(ScreenplayWorkspace workspace, AuthoringSnapshot? source, WorkspaceSyntaxIndex? syntax, bool matchByAddress, bool declarationLevelOnly)
        {
            Workspace = workspace;
            _matchByAddress = matchByAddress;
            _declarationLevelOnly = declarationLevelOnly;
            _source = source ?? WorkspaceAuthoringAnalysis.For(workspace).Source;
            _syntax = syntax ?? WorkspaceAuthoringAnalysis.For(workspace).Syntax;
            Assignments = declarationLevelOnly ? [] : workspace.IdentityCatalog.Semantics.ToDictionary(assignment => matchByAddress ? AddressKey(assignment.Address) : assignment.Id.ToString(), StringComparer.Ordinal);
            HashSet<(string Kind, string Address)> assignedKeys = [.. Assignments.Values.Select(assignment => (Kind(assignment.Address), Address(assignment.Address)))];
            _physical = _syntax.Entries.Where(entry => entry.SemanticId is not null).GroupBy(entry => entry.SemanticId!.Value.ToString()).ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
            _indexed = _source.Index.Declarations.GroupBy(declaration => (declaration.Kind, declaration.Address)).ToDictionary(group => group.Key, group => group.ToArray());
            var roots = ApplicationRoots();
            _storedTypeNames = new(roots.SelectMany(StoredTypeNames.For), StringComparer.Ordinal);
            var enumerations = _indexed.Where(pair => pair.Key.Kind == "Concept").SelectMany(pair => pair.Value).Select(declaration => declaration.Syntax).OfType<ConceptSyntax>().Where(concept => concept.IsEnum).ToArray();
            HasEnumerations = enumerations.Length > 0;
            _invalidEnumerations = enumerations.Count(concept => !ComparableEnumeration(concept));
            var expanded = roots.Select(SpecificationExamples.Expand).ToArray();
            _effectiveSpecifications = expanded.SelectMany(value => value.Specifications).GroupBy(value => (value.Authored.Name, value.Authored.Location))
                .Where(group => group.Count() == 1).ToDictionary(group => group.Key, group => group.Single().Effective);
            _exampleExpansionFailed = expanded.SelectMany(value => value.Diagnostics).Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            _indexed[("Application", string.Empty)] = [.. roots.Select(root => new AuthoredDeclaration("Application", string.Empty, [], root.Location, null, null, root))];
            Nodes = Assignments.ToDictionary(pair => pair.Key, pair => FindNodes(pair.Value), StringComparer.Ordinal);
            Unassigned = _indexed.Where(pair => pair.Value.Length > 0 && !assignedKeys.Contains(pair.Key)).ToDictionary(pair => $"{pair.Key.Kind}:{pair.Key.Address}", pair => pair.Value, StringComparer.Ordinal);
            _sourceComplete = !_syntax.Diagnostics.Concat(_source.Compilation.Diagnostics).Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error) && _syntax.UnresolvedPlacementDocuments.IsEmpty;
        }

        internal ScreenplayWorkspace Workspace { get; }
        internal Dictionary<string, SemanticIdentityAssignment> Assignments { get; }
        internal Dictionary<string, SyntaxNode[]> Nodes { get; }
        internal Dictionary<string, AuthoredDeclaration[]> Unassigned { get; }
        internal bool HasEnumerations { get; }

        internal bool IsStored(string conceptName) => _storedTypeNames.Contains(conceptName);

        internal DocumentLocation[] Documents(string id)
        {
            var physicalId = Assignments.TryGetValue(id, out var assignment) ? assignment.Id.ToString() : id;
            var paths = (_physical.GetValueOrDefault(physicalId) ?? []).Select(entry => Workspace.Documents.Single(document => document.Id == entry.Handle.Document).Path.Value)
                .Concat((Nodes.GetValueOrDefault(id) ?? []).Select(node => node.Location.Path).OfType<string>()).ToHashSet(StringComparer.Ordinal);
            return [.. Workspace.Documents.Where(document => paths.Contains(document.Path.Value)).Select(document => new DocumentLocation(document.Id.ToString(), document.Path.Value)).OrderBy(document => document.DocumentId, StringComparer.Ordinal).ThenBy(document => document.Path, StringComparer.Ordinal)];
        }

        internal Dictionary<string, string> EffectiveMembers(IEnumerable<SyntaxNode> nodes) => Members(nodes.Select(node => node is SpecificationSyntax specification
            ? _effectiveSpecifications.GetValueOrDefault((specification.Name, specification.Location)) ?? node
            : node));

        internal IEnumerable<StructuralGap> Reasons(string section)
        {
            if (_matchByAddress && section == "identities")
            {
                yield return new(StructuralGapKind.IdentitiesNotCompared, "Persisted identities are not compared when declarations are matched by exact kind and address.");
                yield break;
            }

            foreach (var reason in SourceReasons(section))
            {
                yield return reason;
            }

            foreach (var reason in ComparabilityReasons(section))
            {
                yield return reason;
            }

            foreach (var reason in AddressReasons(section))
            {
                yield return reason;
            }

            if (section == "dependants" && _source.Index.ResolvedReferences.Any(resolution => new ReferenceEdge(resolution.Reference, resolution.Candidates).Resolution != "resolved"))
            {
                yield return new(StructuralGapKind.UnresolvedDependants, "Dependency index contains unresolved, ambiguous or incomplete references; candidates are reported, not proven runtime dependants.");
            }
        }

        internal IEnumerable<Change> Dependants(string id, string snapshot)
        {
            if (!Assignments.TryGetValue(id, out var assignment)) return [];
            var address = Address(assignment.Address);
            var kinds = Kind(assignment.Address);
            if (assignment.Address.Kind is SemanticKind.Property or SemanticKind.QueryArgument)
            {
                address = address[..address.LastIndexOf('.')];
                kinds = assignment.Address.OwnerKind switch { SemanticKind.EventContract => "Event", SemanticKind.CompositeType => "Type", _ => assignment.Address.OwnerKind.ToString() };
            }
            return Edges(new(address, kinds, assignment.Address.Kind is SemanticKind.Module or SemanticKind.Feature or SemanticKind.Slice), id, snapshot);
        }

        internal IEnumerable<Change> AuthoringDependants(string key, string snapshot)
        {
            if (!Unassigned.TryGetValue(key, out var declarations))
            {
                return [];
            }

            var declaration = declarations[0];
            var includesDescendants = declaration.Kind == "Module" || declaration.Kind == "Feature" || declaration.Kind == "Slice";
            return Edges(new(declaration.Address, declaration.Kind, includesDescendants), null, snapshot);
        }

        internal bool Comparable(string id) => Nodes.TryGetValue(id, out var nodes) && ComparableNodes(nodes);

        internal bool ComparableAuthoring(string key) => Unassigned.TryGetValue(key, out var declarations) && declarations.All(declaration => !declaration.IsImplicit) && ComparableNodes([.. declarations.Select(declaration => declaration.Syntax)]);

        static bool IncludesAssignment(string section, SemanticKind kind) => section switch
        {
            "members" or "declarations" => true,
            "events" => kind == SemanticKind.EventContract,
            "specifications" => kind == SemanticKind.Specification,
            _ => false
        };

        static bool IncludesAuthoring(string section, AuthoredDeclaration[] group) => section switch
        {
            "members" or "declarations" or "identities" => true,
            "events" => group[0].Kind == "Event",
            "specifications" => group[0].Kind == "Specification",
            _ => false
        };

        static bool ComparableEvents(SyntaxNode[] nodes) =>
            nodes.All(node => node is EventSyntax) &&
            nodes.OfType<EventSyntax>().Select(node => node.Generation).Distinct().Count() == nodes.Length &&
            nodes.OfType<EventSyntax>().All(node => node.Properties.Select(property => property.Name).Distinct(StringComparer.Ordinal).Count() == node.Properties.Count());

        static bool IsDeclarationSection(string section) => section == "members" || section == "declarations";

        ApplicationSyntax[] ApplicationRoots() => _source.Compilation.Success && _source.Compilation.Value is { } application
            ? [application]
            : _syntax.Entries.Where(entry => entry.Parent is null).Select(entry => entry.Node).OfType<ApplicationSyntax>().ToArray();

        IEnumerable<StructuralGap> SourceReasons(string section)
        {
            if (_declarationLevelOnly && IsDeclarationSection(section))
            {
                yield return new(StructuralGapKind.DeclarationLevelOnly, "At least one model has no executable model; both sides use authoring declaration keys only, without property-level matching.");
            }

            if (section == "members" && _invalidEnumerations > 0)
            {
                yield return new(StructuralGapKind.EnumerationNotComparable, $"{_invalidEnumerations} enumerations have duplicate members or numbers, or numbers that do not match their members; stored numeric identities were not compared.");
            }

            if (_exampleExpansionFailed && (section == "members" || section == "specifications"))
            {
                yield return new(StructuralGapKind.ExampleResolution, "Typed example resolution is incomplete; effective specification steps cannot be compared.");
            }

            if (!_sourceComplete)
            {
                yield return new(StructuralGapKind.IncompleteSource, "Source syntax or import placement is incomplete; missing declarations/members are not evidence of no change.");
            }
        }

        IEnumerable<StructuralGap> ComparabilityReasons(string section)
        {
            var unavailable = Assignments.Count(pair => !Comparable(pair.Key) && IncludesAssignment(section, pair.Value.Address.Kind));
            if (unavailable > 0)
            {
                yield return new(StructuralGapKind.NotComparableAssigned, $"{unavailable} assigned semantic IDs have no unique comparable authored members; every catalog kind is included in this count.");
            }

            var ambiguous = Unassigned.Count(pair => !ComparableAuthoring(pair.Key) && IncludesAuthoring(section, pair.Value));
            if (ambiguous > 0)
            {
                yield return new(StructuralGapKind.NotComparableIndexed, $"{ambiguous} indexed kind/address groups have no comparable authored members; ambiguous or unsupported groups were not discarded.");
            }
        }

        IEnumerable<StructuralGap> AddressReasons(string section)
        {
            if ((IsDeclarationSection(section) || section == "identities") && Unassigned.Values.Any(group => !_nameIdentifiedKinds.Contains(group[0].Kind)))
            {
                yield return new(StructuralGapKind.AddressKeysOnly, "Unassigned authoring declarations use exact kind/address keys only; semantic rename/identity continuity cannot be established.");
            }

            if (section == "events" && Unassigned.Values.Any(group => group[0].Kind == "Event"))
            {
                yield return new(StructuralGapKind.UnassignedEventContracts, "Unassigned event contracts use authoring addresses only; persisted contract identity cannot be compared.");
            }

            if (section == "specifications" && Unassigned.Values.Any(group => group[0].Kind == "Specification"))
            {
                yield return new(StructuralGapKind.UnassignedSpecifications, "Unassigned specifications use authoring addresses only; specification identity cannot be compared.");
            }
        }

        bool ComparableNodes(SyntaxNode[] nodes)
        {
            if (nodes.Length == 0 || nodes.OfType<ConceptSyntax>().Any(concept => concept.IsEnum && !ComparableEnumeration(concept)))
            {
                return false;
            }

            if (_exampleExpansionFailed && nodes.Any(node => node is SpecificationSyntax))
            {
                return false;
            }

            return nodes.Any(node => node is EventSyntax) ? ComparableEvents(nodes) : nodes.Length == 1;
        }

        SyntaxNode[] FindNodes(SemanticIdentityAssignment assignment)
        {
            var physical = (_physical.GetValueOrDefault(assignment.Id.ToString()) ?? []).Select(entry => entry.Node).ToArray();
            var kind = assignment.Address.Kind;
            if (kind == SemanticKind.Application)
            {
                // The source assembly owns merged root meaning. Never compare just one fragment.
                return _source.Compilation.Success && _source.Compilation.Value is { } application ? [application] : physical;
            }

            var candidates = _indexed.GetValueOrDefault((Kind(assignment.Address), Address(assignment.Address))) ?? [];
            if (kind is SemanticKind.Module or SemanticKind.Feature)
            {
                // LogicalDeclarations exposes merged own members and retains physical locations.
                return _source.Compilation.Success && candidates.Length == 1 ? [candidates[0].Syntax] : physical;
            }

            if (physical.Length > 0)
            {
                return physical;
            }

            if (assignment.Address is { Kind: SemanticKind.Property, OwnerKind: SemanticKind.Trigger })
            {
                return TriggerProperties(assignment);
            }

            return candidates.All(candidate => !candidate.IsImplicit) ? [.. candidates.Select(candidate => candidate.Syntax)] : [];
        }

        SyntaxNode[] TriggerProperties(SemanticIdentityAssignment assignment)
        {
            var triggers = _indexed.GetValueOrDefault(("Trigger", Owner(assignment.Address))) ?? [];
            return triggers.Length == 1 && triggers[0].Syntax is TriggerSyntax trigger
                ? [.. trigger.Data.Where(data => data.Name == assignment.Address.Name)]
                : [];
        }

        IEnumerable<Change> Edges(DependencyTarget target, string? id, string snapshot)
        {
            var index = _source.Index;
            var targets = target.IncludesDescendants ? index.Declarations.Where(target.Matches) : index.Find(target.Address, target.Kind);
            var recordKind = id is null ? target.Kind : Kind(Assignments[id].Address);
            return targets.SelectMany(index.Incoming).Distinct().Where(resolution => resolution.Reference.Owner is { } owner && target.IsExternal(owner.Address))
                .Select(resolution => new Change("dependants", "direct", id, recordKind, snapshot == "before" ? target.Address : null, snapshot == "after" ? target.Address : null, Snapshot: snapshot, DependantAddress: resolution.Reference.Owner!.Address, Role: resolution.Reference.Role, Resolution: new ReferenceEdge(resolution.Reference, resolution.Candidates).Resolution)).Distinct();
        }

        readonly record struct DependencyTarget(string Address, string Kind, bool IncludesDescendants)
        {
            internal bool Matches(AuthoredDeclaration declaration) => (declaration.Address == Address && declaration.Kind == Kind) || IsDescendant(declaration.Address);

            internal bool IsExternal(string address) => !IncludesDescendants || (address != Address && !IsDescendant(address));

            bool IsDescendant(string address) => address.StartsWith($"{Address}.", StringComparison.Ordinal);
        }
    }
}
