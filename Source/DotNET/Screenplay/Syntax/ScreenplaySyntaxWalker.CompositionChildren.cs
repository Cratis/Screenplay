// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

public abstract partial class ScreenplaySyntaxWalker
{
    void VisitSlotArrangement(IEnumerable<SlotSyntax> slots, ArrangementSyntax? arrangement)
    {
        foreach (var slot in slots)
        {
            VisitSlot(slot);
        }

        if (arrangement is not null)
        {
            VisitArrangement(arrangement);
        }
    }

    void VisitTemplateContent(IEnumerable<TemplateSlotContentSyntax> contents, IEnumerable<OutletSyntax> outlets)
    {
        foreach (var content in contents)
        {
            VisitTemplateSlotContent(content);
        }

        foreach (var outlet in outlets)
        {
            VisitOutlet(outlet);
        }
    }

    void VisitInstanceContribution(InstanceContributionSyntax contribution)
    {
        VisitNode(contribution);
        if (contribution.Value is not null) VisitExpression(contribution.Value);
        foreach (var item in contribution.Items ?? [])
        {
            VisitNode(item);
            foreach (var value in item.Values)
            {
                VisitNode(value);
                VisitExpression(value.Value);
            }
        }
    }
}
