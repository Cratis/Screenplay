// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Workspaces;

public static partial class WorkspaceProductionDestinationRepairs
{
    private sealed class DestinationRepair(
        WorkspaceSyntaxIndex index,
        SemanticAddress address,
        ImmutableArray<ProductionDestinationDescriptor> descriptors,
        ProductionDestinationIntent intent)
    {
        internal WorkspaceAuthoringResult Apply(ScreenplayWorkspace workspace, WorkspaceAuthoringRequest request)
        {
            var (operations, error) = CollectOperations();
            if (error is not null) return Refuse(error);

            // Do not use the intent-free discovery verification cache.
            var result = WorkspaceRepairVerification.RequireComments(workspace.ProposeAuthoring(request with { Operations = operations }));
            return result.Accepted ? VerifyCandidate(workspace, result) : result;
        }

        static bool ConfirmsRoute(ProductionDestinationDescriptor descriptor, ProductionDestinationSelection? selection) =>
            selection is not null && descriptor.Route is not null && selection.Route == descriptor.Route;

        static string? DescribeOmission(ProducesSyntax original)
        {
            if (original.For is not null) return null;
            return original.InlineEvent is not null ? "inline identifier default" : "plain legacy omission; allocation/inheritance depends on binding";
        }

        static bool MatchesDestination(SemanticCommand command, SemanticProducedEvent production, SemanticProperty property) =>
            !property.Type.IsOptional && !property.Type.IsCollection &&
            (production.Destination ?? command.Destination?.Value) == SemanticExpression.Property(SemanticExpressionRootKind.Command, property.Id);

        static bool ExistingIdentitiesSurvive(SemanticIdentityCatalog before, SemanticIdentityCatalog after) =>
            before.Application == after.Application && before.Documents.All(after.Documents.Contains) &&
            before.Semantics.All(after.Semantics.Contains) && before.EventContracts.All(after.EventContracts.Contains);

        static ImmutableArray<string> NewIdentities(SemanticIdentityCatalog before, SemanticIdentityCatalog after) =>
            [.. after.Documents.Except(before.Documents).Select(value => value.Id.ToString()),
             .. after.Semantics.Except(before.Semantics).Select(value => value.Id.ToString()),
             .. after.EventContracts.Except(before.EventContracts).Select(value => value.Id.ToString())];

        static IEnumerable<SemanticCommand> Commands(SemanticApplication application) => application.Modules.SelectMany(module => Commands(module.Features));
        static IEnumerable<SemanticCommand> Commands(IEnumerable<SemanticFeature> features) => features.SelectMany(feature => feature.Slices.SelectMany(slice => slice.Commands).Concat(Commands(feature.Features)));

        (ImmutableArray<WorkspaceAstOperation> Operations, string? Error) CollectOperations()
        {
            var operations = ImmutableArray.CreateBuilder<WorkspaceAstOperation>();
            foreach (var descriptor in descriptors)
            {
                var selection = intent.Productions.SingleOrDefault(selection => selection.Subject == descriptor.Subject);
                if (!ConfirmsRoute(descriptor, selection))
                    return ([], "Missing, foreign or stale occurrence, or mismatched/ambiguous named route confirmation.");

                var produced = OriginalProduction(descriptor);
                if (produced.For is null)
                {
                    operations.Add(new ReplaceWorkspaceNode(descriptor.Subject, produced, produced with { For = selection!.For }));
                }
                else if (!SyntaxJson.StructurallyEqual(produced.For, selection!.For))
                {
                    return ([], "An explicit destination cannot be retargeted by this repair.");
                }
            }

            return (operations.ToImmutable(), null);
        }

        WorkspaceAuthoringResult VerifyCandidate(ScreenplayWorkspace workspace, WorkspaceAuthoringResult result)
        {
            var candidate = result.Workspace!;
            if (!ExistingIdentitiesSurvive(workspace.IdentityCatalog, candidate.IdentityCatalog))
                return WorkspaceRepairVerification.Refuse(result, WorkspaceConflictKind.InvalidIdentityMigration, "Existing identity assignments must survive unchanged.");

            var compilation = candidate.Compilation.Value!;
            var bound = FindBoundCommand(candidate, compilation.Model.Application);
            if (bound is null)
                return WorkspaceRepairVerification.Refuse(result, WorkspaceConflictKind.CompilationFailed, "The candidate does not bind the complete selected event-production set.");

            var rows = ConfirmBoundProductions(candidate, bound);
            if (rows.IsDefault)
                return WorkspaceRepairVerification.Refuse(result, WorkspaceConflictKind.CompilationFailed, "A bound destination or route differs from the submitted intent.");

            return result with { ProductionDestinationReport = new(intent, compilation.Model.LanguageVersion, compilation.Model.SemanticVersion, bound, rows, NewIdentities(workspace.IdentityCatalog, candidate.IdentityCatalog)) };
        }

        SemanticCommand? FindBoundCommand(ScreenplayWorkspace candidate, SemanticApplication application)
        {
            var commandId = candidate.IdentityCatalog.ResolveSemantic(address);
            var bound = Commands(application).SingleOrDefault(value => value.Id == commandId);
            return BoundCompleteProductionSet(bound, candidate) ? bound : null;
        }

        bool BoundCompleteProductionSet(SemanticCommand? bound, ScreenplayWorkspace candidate) =>
            bound is not null && bound.Produces.Length == descriptors.Length &&
            !candidate.Compilation.Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.ExplicitProducesTargetsRequired);

        ImmutableArray<ProductionDestinationRow> ConfirmBoundProductions(ScreenplayWorkspace candidate, SemanticCommand bound)
        {
            var rows = ImmutableArray.CreateBuilder<ProductionDestinationRow>();
            for (var ordinal = 0; ordinal < descriptors.Length; ordinal++)
            {
                var row = ConfirmBoundProduction(candidate, bound, descriptors[ordinal], bound.Produces[ordinal]);
                if (row is null) return default;
                rows.Add(row);
            }

            return rows.ToImmutable();
        }

        ProductionDestinationRow? ConfirmBoundProduction(ScreenplayWorkspace candidate, SemanticCommand bound, ProductionDestinationDescriptor descriptor, SemanticProducedEvent production)
        {
            var selection = intent.Productions.Single(selection => selection.Subject == descriptor.Subject);
            var property = selection.For is PathExpressionSyntax path ? bound.Properties.SingleOrDefault(property => property.Name == path.Path) : null;
            var route = production.Route ?? bound.Route;
            if (property is null || !MatchesDestination(bound, production, property) || !MatchesRoute(candidate, descriptor.Route!, route)) return null;

            var original = OriginalProduction(descriptor);
            return new(
                descriptor,
                selection,
                DescribeOmission(original),
                original.For is null ? "MadeExplicit" : "ExplicitUnchanged",
                "EstablishedFromInvalidModel",
                property,
                production with { Route = route });
        }

        bool MatchesRoute(ScreenplayWorkspace candidate, ProductionDestinationRoute confirmation, SemanticCommandRoute? route)
        {
            if (confirmation.Kind == "Legacy") return route is null;
            return route is not null &&
                MatchesRouteAddress(candidate, confirmation.Source!, route.Source) &&
                MatchesRouteAddress(candidate, confirmation.Stream!, route.Stream);
        }

        bool MatchesRouteAddress(ScreenplayWorkspace candidate, WorkspaceNodeHandle handle, SemanticId id) =>
            index.Find(handle)?.Address is { } address && id == candidate.IdentityCatalog.ResolveSemantic(address);

        ProducesSyntax OriginalProduction(ProductionDestinationDescriptor descriptor) => (ProducesSyntax)index.Find(descriptor.Subject)!.Node;
    }
}
