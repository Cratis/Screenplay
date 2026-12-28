// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    internal const bool SpecificationRoutesJoin = true;
    internal const bool CompositeStreamIdsJoin = true;

    static List<Diagnostic> CommandProductionAdmission(ApplicationSyntax syntax, out bool usesPublicEvents)
    {
        var walker = new CommandProductionAdmissionWalker(syntax.Systems.Any(system => system.Abilities.Any()));
        walker.VisitApplication(syntax);
        usesPublicEvents = walker.UsesPublicEvents || PublicEventUsageValidator.EventTargets(syntax).Count > 0;
        return walker.Diagnostics;
    }

    sealed class CommandProductionAdmissionWalker(bool abilitiesAdmitted) : ScreenplaySyntaxWalker
    {
        bool _inReaction;

        internal List<Diagnostic> Diagnostics { get; } = [];

        /// <summary>Gets whether the model declares a public event, an origin, a direction or an events source.</summary>
        internal bool UsesPublicEvents { get; private set; }

        public override void VisitReaction(ReactionSyntax syntax)
        {
            var previous = _inReaction;
            _inReaction = true;
            base.VisitReaction(syntax);
            _inReaction = previous;
        }

        public override void VisitNode(SyntaxNode node)
        {
            if (node is EventSyntax { Visibility: not EventVisibility.Private } or EventSyntax { Origin: not null })
            {
                UsesPublicEvents = true;
            }

            // An import names a declaration in another file; it carries no shape of its own, so a public or foreign import has
            // nothing to execute. The shape of a foreign public event is the local 'event X from "store"' declaration.
            if (node is ImportSyntax { Visibility: not EventVisibility.Private } or ImportSyntax { Origin: not null })
            {
                Diagnostics.Add(Diagnostic.Error(
                    DiagnosticCodes.UnsupportedSemanticSyntax,
                    "A public or foreign import has no local shape to execute. Declare the foreign public event with its own fields as 'event <Name> from \"<store>\"' instead (#481).",
                    node.Location,
                    DiagnosticArguments.ForIssue("Cratis/Screenplay#481")));
            }

            if (node is SliceSyntax { Direction: not null })
            {
                UsesPublicEvents = true;
            }

            if (node is CaptureSourceSyntax source && CaptureEventsSource.IsEvents(source))
            {
                UsesPublicEvents = true;
            }

            if (node is ScenarioSyntax)
            {
                Diagnostics.Add(Diagnostic.Error(
                    DiagnosticCodes.UnsupportedSemanticSyntax,
                    "Scenarios are not admitted by any supported executable model version yet (#394).",
                    node.Location,
                    DiagnosticArguments.ForIssue("Cratis/Screenplay#394")));
            }

            if (!SpecificationRoutesJoin && (node is SpecificationStreamSyntax or SpecificationNoStreamSyntax))
            {
                Diagnostics.Add(Diagnostic.Error(
                    DiagnosticCodes.UnsupportedSemanticSyntax,
                    "Specification event routes are not admitted by any supported executable model (ESM) version yet (#457).",
                    node.Location,
                    DiagnosticArguments.ForIssue("Cratis/Screenplay#457")));
            }
            if (!CompositeStreamIdsJoin && ((node is EventStreamSyntax declaration && declaration.StreamIdParts.Any()) ||
                (node is CommandStreamSyntax route && route.StreamIdParts.Any()) ||
                (node is SpecificationStreamSyntax fixture && fixture.StreamIdParts.Any())))
            {
                Diagnostics.Add(Diagnostic.Error(
                    DiagnosticCodes.UnsupportedSemanticSyntax,
                    "Composite stream ids are not admitted by any supported executable model (ESM) version yet (#462).",
                    node.Location,
                    DiagnosticArguments.ForIssue("Cratis/Screenplay#462")));
            }

            if (node is ApproveSyntax approval)
            {
                Diagnostics.Add(Diagnostic.Error(
                    DiagnosticCodes.CommandApprovalNotAdmitted,
                    "Command approval operations are not admitted by any supported executable model (ESM) version yet (Cratis/Screenplay#1166; blocked by Cratis/Arc#3717).",
                    approval.Location,
                    DiagnosticArguments.ForIssue("Cratis/Screenplay#1166")));
            }

            if (node is QueryComputedFieldSyntax)
            {
                Diagnostics.Add(Diagnostic.Error(
                    DiagnosticCodes.UnsupportedSemanticSyntax,
                    "Computed query fields are not admitted by any supported executable model (ESM) version yet (#1600).",
                    node.Location,
                    DiagnosticArguments.ForIssue("Cratis/Screenplay#1600")));
            }

            // A model that declares an ability admits its systems (ESM v50, #1250); operations stay syntax-only until their own admission.
            if ((node is SystemSyntax && !abilitiesAdmitted) || node is OperationSyntax or OperationPhaseSyntax or SpecificationOperationFailureSyntax or SpecificationOperationSyntax or SpecificationCompensatedSyntax)
            {
                Diagnostics.Add(Diagnostic.Error(
                    DiagnosticCodes.UnsupportedSemanticSyntax,
                    "Operations are not admitted by any supported executable model (ESM) version yet (#301); a system executes only when the model declares an ability on it (#1250).",
                    node.Location,
                    DiagnosticArguments.ForIssue("Cratis/Screenplay#301")));
            }

            // Ability invocations from reactions, workflow actions, compute nodes and state entries are admitted (ESM v51, #1252); operation phases, approval via and $trigger values parse, print and validate but no supported ESM version carries them yet.
            if (IsUnadmittedInvocationSite(node))
            {
                Diagnostics.Add(Diagnostic.Error(
                    DiagnosticCodes.UnsupportedSemanticSyntax,
                    "Ability invocations from operations, approvals that answer through an ability (via) and $trigger values are not admitted by any supported executable model (ESM) version yet (#1507).",
                    node.Location,
                    DiagnosticArguments.ForIssue("Cratis/Screenplay#1507")));
            }
        }

        // Intent has no production feature gates. Do not dereference malformed hint collections here;
        // named-rule binding reports their typed diagnostics while retaining partial attachments.
        public override void VisitImplementation(ImplementationSyntax syntax) => VisitNode(syntax);

        bool IsUnadmittedInvocationSite(SyntaxNode node) => node switch
        {
            InvokesSyntax { IsAbility: true } or InvocationBranchSyntax => !_inReaction,
            InvocationValueExpressionSyntax value => !_inReaction || value.Source == "trigger",
            WorkflowNodeSyntax { Via: not null } => true,
            _ => false
        };
    }
}
