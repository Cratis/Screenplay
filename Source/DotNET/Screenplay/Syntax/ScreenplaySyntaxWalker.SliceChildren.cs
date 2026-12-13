// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

public abstract partial class ScreenplaySyntaxWalker
{
    void VisitSliceIntent(SliceSyntax syntax)
    {
        foreach (var purpose in syntax.Purposes) VisitPurposeReference(purpose);
        foreach (var provide in syntax.Provides) VisitProvide(provide);
        foreach (var gate in syntax.Available) VisitAvailable(gate);
        foreach (var placement in syntax.Placements) VisitNode(placement);
        foreach (var example in syntax.Examples) VisitSpecificationExample(example);

        if (syntax.File is not null)
        {
            VisitFileReference(syntax.File);
        }

        foreach (var used in syntax.UsedScreens) VisitUsesScreen(used);
    }

    void VisitSliceCommandsAndEvents(SliceSyntax syntax)
    {
        foreach (var command in syntax.Commands)
        {
            VisitCommand(command);
        }

        foreach (var operation in syntax.Operations) VisitOperation(operation);

        foreach (var @event in syntax.Events)
        {
            VisitEvent(@event);
        }

        foreach (var constraint in syntax.Constraints)
        {
            VisitConstraint(constraint);
        }

        foreach (var query in syntax.Queries)
        {
            VisitQuery(query);
        }
    }

    void VisitSliceState(SliceSyntax syntax)
    {
        foreach (var projection in syntax.Projections)
        {
            VisitProjection(projection);
        }

        foreach (var readModel in syntax.ReadModels ?? [])
        {
            VisitReadModel(readModel);
        }

        foreach (var graph in syntax.Graphs)
        {
            VisitGraph(graph);
        }

        foreach (var graphProjection in syntax.GraphProjections)
        {
            VisitGraphProjection(graphProjection);
        }

        foreach (var graphQuery in syntax.GraphQueries)
        {
            VisitGraphQuery(graphQuery);
        }

        foreach (var reducer in syntax.Reducers ?? [])
        {
            VisitReducer(reducer);
        }
    }

    void VisitSliceAutomationAndPresentation(SliceSyntax syntax)
    {
        foreach (var capture in syntax.Captures)
        {
            VisitCapture(capture);
        }

        foreach (var reaction in syntax.Reactions)
        {
            VisitReaction(reaction);
        }

        foreach (var screen in syntax.Screens)
        {
            VisitScreen(screen);
        }

        foreach (var specification in syntax.Specifications)
        {
            VisitSpecification(specification);
        }
    }
}
