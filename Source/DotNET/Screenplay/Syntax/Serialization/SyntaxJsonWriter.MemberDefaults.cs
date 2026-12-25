// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;

namespace Cratis.Screenplay.Syntax.Serialization;

internal static partial class SyntaxJsonWriter
{
    static readonly Dictionary<string, Predicate<SyntaxNode>> _nullDefaults = new(StringComparer.Ordinal)
    {
        ["possibleEvents"] = node => node is HandlerSyntax,
        ["identity"] = node => node is ApplicationSyntax,
        ["context"] = node => node is ApplicationSyntax,
        ["onboarding"] = node => node is ApplicationSyntax,
        ["agents"] = node => node is ApplicationSyntax,
        ["reactionProductionMode"] = node => node is ApplicationSyntax,
        ["commandReadMode"] = node => node is ApplicationSyntax,
        ["origin"] = node => node is EventSyntax or ImportSyntax,
        ["direction"] = node => node is SliceSyntax,
        ["from"] = node => node is ReactionSyntax or ReducerSyntax,
        ["stream"] = node => node is ProducesSyntax or Specifications.SpecificationExampleSyntax or Specifications.SpecificationRedeliverySyntax,
        ["message"] = node => node is ReadsSyntax,
        ["scope"] = node => node is ConceptAttributeSyntax,
        ["specialCategory"] = node => node is ConceptAttributeSyntax,
        ["valueNumbers"] = node => node is ConceptSyntax,
        ["generation"] = node => node is ConceptSyntax,
        ["prefix"] = node => node is EventStreamSyntax,
        ["file"] = node => node is GenerationSyntax,
        ["code"] = node => node is GenerationSyntax,
        ["partsKey"] = node => node is Projections.RemoveWithSyntax,
        ["forEach"] = node => node is Projections.GraphFromSyntax or Projections.GraphRemoveSyntax,
        ["ordering"] = node => node is Projections.ChildrenSyntax,
        ["narrow"] = node => node is QuerySyntax,
        ["id"] = node => node is Specifications.SpecificationCallerSyntax,
        ["userName"] = node => node is Specifications.SpecificationCallerSyntax,
        ["inputs"] = node => node is PolicySyntax,
        ["mappings"] = node => node is AuthorizeSyntax,
        ["approve"] = node => node is CommandSyntax,
        ["reads"] = node => node is PolicySyntax,
        ["documentation"] = node => node is not EventSyntax,
        ["description"] = HasOptionalDescription,
        ["givenCallerPersona"] = node => node is Specifications.SpecificationSyntax,
        ["givenIdentity"] = node => node is Specifications.SpecificationSyntax,
        ["caseValue"] = node => node is Specifications.SpecificationErrorSyntax,
        ["inlineProperty"] = _ => true,
        ["noStream"] = node => node is Specifications.SpecificationExampleSyntax or Specifications.SpecificationRedeliverySyntax,
        ["otherwise"] = node => node is InteractionBindingSyntax,
        ["whenRedelivered"] = node => node is Specifications.SpecificationSyntax
    };

    static readonly Dictionary<string, Predicate<SyntaxNode>> _emptyDefaults = new(StringComparer.Ordinal)
    {
        ["collects"] = node => node is GraphQuerySyntax,
        ["tones"] = node => node is QuerySyntax,
        ["computedFields"] = node => node is QuerySyntax,
        ["abilities"] = node => node is SystemSyntax,
        ["inputs"] = node => node is PolicySyntax,
        ["mappings"] = node => node is AuthorizeSyntax,
        ["reads"] = node => node is PolicySyntax,
        ["byParts"] = node => node is QuerySyntax or ReadsSyntax,
        ["scenarios"] = node => node is FeatureSyntax,
        ["examples"] = _ => true,
        ["parameters"] = node => node is Specifications.SpecificationSyntax,
        ["cases"] = node => node is Specifications.SpecificationSyntax,
        ["graphs"] = node => node is SliceSyntax,
        ["graphProjections"] = node => node is SliceSyntax,
        ["graphQueries"] = node => node is SliceSyntax,
        ["givenGraphs"] = node => node is Specifications.SpecificationSyntax,
        ["thenGraphs"] = node => node is Specifications.SpecificationSyntax,
        ["purposes"] = _ => true,
        ["provides"] = _ => true,
        ["audiences"] = _ => true,
        ["availabilities"] = _ => true,
        ["available"] = _ => true
    };

    static bool OmitMember(SyntaxNode node, SyntaxMember member, object? value) =>
        OmitScalarDefault(node, member, value) ||
        OmitEmptyCollection(node, member.Name, value) ||
        OmitStructuredDefault(node, member, value) ||
        SyntaxJsonDefaults.Omit(node, member.Name, value);

    static bool OmitScalarDefault(SyntaxNode node, SyntaxMember member, object? value) => value switch
    {
        null => _nullDefaults.TryGetValue(member.Name, out var matches) && matches(node),
        false => OmitFalse(node, member.Name),
        EventVisibility.Private => (node, member.Name) is (EventSyntax or ImportSyntax, "visibility"),
        SourceOptions options => member.Type == typeof(SourceOptions) && Equals(options, SourceOptions.Legacy),
        _ => false
    };

    static bool OmitFalse(SyntaxNode node, string name) => (node, name) is
        (ConceptAttributeSyntax, "criminal") or
        (ReadModelSyntax, "isPassive") or
        (Projections.FromSyntax, "updateOnly") or
        (Projections.AllSyntax, "includeUnmatchedJoins") or
        (PropertySyntax, "isSubject" or "isKey") or
        (Specifications.SpecificationSyntax, "thenNoEvents");

    static bool HasOptionalDescription(SyntaxNode node) => node is
        Specifications.SpecificationSyntax or ConceptSyntax or PolicySyntax or ConstraintSyntax or
        Projections.ProjectionSyntax or Projections.GraphProjectionSyntax or ScreenSyntax or FormSyntax or
        AudienceSyntax or AvailabilitySyntax;

    static bool OmitEmptyCollection(SyntaxNode node, string name, object? value) =>
        value is IEnumerable items && _emptyDefaults.TryGetValue(name, out var matches) && matches(node) && !items.Cast<object>().Any();

    static bool OmitStructuredDefault(SyntaxNode node, SyntaxMember member, object? value) => (node, member.Name, value) switch
    {
        (HandlerSyntax, "possibleEvents", PossibleEventsSyntax possible) => !possible.Events.Any(),
        (SampleDataFieldSyntax, "rows", IEnumerable<SampleDataRowSyntax> rows) => !rows.Any(),
        (InteractionBindingSyntax binding, "alternatives", _) => !binding.Alternatives.Any(),
        (InvokesSyntax invocation, "onRefused", _) => !invocation.OnRefused.Any(),
        (_, "dependsOn", IEnumerable<DependsOnSyntax> dependencies) => member.ElementType == typeof(DependsOnSyntax) && !dependencies.Any(),
        _ => false
    };
}
