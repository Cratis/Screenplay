// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Collects the body of a feature - written beneath a <c>feature</c> header, or at the top level of a file
/// imported into the feature.
/// </summary>
/// <param name="name">The name of the feature.</param>
internal sealed class FeatureBody(string name)
{
    /// <summary>
    /// What a feature body may hold, as it reads in a diagnostic.
    /// </summary>
    public const string Expected = "description, documentation, depends on <Name>, authorize, available, provide, import, feature, slice, screen, contribute, outlet, example, 'on <trigger>' or 'uses <Behavior>'";

    readonly List<FeatureSyntax> _features = [];
    readonly List<SliceSyntax> _slices = [];
    readonly List<ScreenSyntax> _screens = [];
    readonly List<ScenarioSyntax> _scenarios = [];
    readonly HashSet<string> _scenarioNames = new(StringComparer.Ordinal);
    readonly List<SpecificationExampleSyntax> _examples = [];
    readonly Dictionary<string, SourceLocation> _directiveLocations = [];
    readonly List<ContributionSyntax> _contributions = [];
    readonly List<BehaviorSyntax> _behaviors = [];
    readonly List<UsesBehaviorSyntax> _usedBehaviors = [];
    readonly List<FileImportSyntax> _fileImports = [];
    readonly List<DependsOnSyntax> _dependsOn = [];
    readonly List<TemplateAssignmentSyntax> _templates = [];
    readonly List<OutletSyntax> _outlets = [];
    readonly List<RetiredForm> _retiredForms = [];
    readonly List<PurposeReferenceSyntax> _purposes = [];
    readonly List<ProvideSyntax> _provides = [];
    readonly List<AvailableSyntax> _available = [];
    string? _description;
    string? _documentation;
    AuthorizeSyntax? _authorize;
    bool _authorizationDepthExceeded;

    /// <summary>
    /// Parses one already consumed line of the body.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="line">The consumed <see cref="SourceLine"/>.</param>
    /// <returns><c>true</c> when the line belongs to a feature body; otherwise <c>false</c>, and nothing was reported.</returns>
    public bool TryParse(ParserContext context, SourceLine line)
    {
        switch (LineText.FirstWord(line.Content))
        {
            case "runs":
                ReactionIdentityParser.Misplaced(context, line);
                return true;
            case "description":
                var previousDescription = _description;
                _description = DescriptionParser.Parse(context, line, _description, $"Feature '{name}'");
                if (previousDescription is null && _description is not null)
                {
                    _directiveLocations["description"] = line.Location;
                }

                return true;
            case "documentation":
                _documentation = DocumentationParser.Parse(context, line, _documentation, $"Feature '{name}'", _directiveLocations);
                return true;
            case "depends":
                DependsOnParser.Parse(context, line, _dependsOn, DiagnosticCodes.UnknownFeatureDirective);
                return true;
            case "purpose":
                PurposeParser.ParseReference(context, line, _purposes);
                return true;
            case "available":
                AvailabilityParser.AddGate(context, line, _available);
                return true;
            case "provide":
                ProvideParser.Parse(context, line, _provides);
                return true;
            case "authorize":
                var diagnosticCount = context.Diagnostics.Count;
                var next = AuthorizeParser.Parse(context, line);
                if (next is null && context.Diagnostics.Skip(diagnosticCount).Any(diagnostic => diagnostic.Code == DiagnosticCodes.ConditionDepthExceeded))
                {
                    _authorize = null;
                    _authorizationDepthExceeded = true;
                }

                if (!_authorizationDepthExceeded)
                {
                    var previous = _authorize;
                    _authorize = AuthorizeParser.Combine(_authorize, next, context);
                    _authorizationDepthExceeded = previous is not null && _authorize is null;
                }

                if (_authorizationDepthExceeded) AuthorizeParser.RecordOwnerRefusal(_fileImports);
                return true;
            case "import":
                FileImportParser.Parse(context, line, _fileImports);
                return true;
            case "on":
            case "uses":
                InteractionParser.ParseAttachment(context, line, _behaviors, _usedBehaviors);
                return true;
            case "feature":
                _features.Add(ScreenplayParser.ParseFeature(context, line));
                return true;
            case "example":
                _examples.Add(SpecificationParser.ParseExample(context, line));
                return true;
            case "scenario":
                var scenario = SpecificationParser.ParseScenario(context, line);
                SpecificationParser.CheckScenarioName(context, _scenarioNames, scenario.Name, "scenario", scenario.Location);
                _scenarios.Add(scenario);
                return true;
            case "step":
                return SpecificationParser.RejectMisplacedScenario(context, line);
            case "slice":
                _slices.Add(SliceParser.Parse(context, line));
                return true;
            case "screen" when !ScreenParser.IsTemplateHeader(line.Content):
                _screens.Add(ScreenParser.Parse(context, line));
                return true;
            case "contribute":
                _contributions.Add(ContributionParser.Parse(context, line));
                return true;
            case "toolbar":
                _retiredForms.Add(ScreenParser.ReportFeatureToolbar(context, line, "feature"));
                return true;
            case "outlet":
                OutletParser.AddOverride(context, line, "feature", _outlets);
                return true;
            case "template":
                if (TemplateAssignmentParser.Parse(context, line) is { } template)
                {
                    _templates.Add(template);
                }

                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Builds the feature from what the body held.
    /// </summary>
    /// <param name="location">The <see cref="SourceLocation"/> of the feature header, or of the placed file.</param>
    /// <param name="isPlacement">Whether the feature only places an imported file rather than being written in it.</param>
    /// <returns>The <see cref="FeatureSyntax"/>.</returns>
    public FeatureSyntax Build(SourceLocation location, bool isPlacement = false) =>
        new(name, _features, _slices, location, _description, _contributions)
        {
            Documentation = _documentation,
            Scenarios = _scenarios,
            Examples = _examples,
            Behaviors = _behaviors,
            UsedBehaviors = _usedBehaviors,
            DependsOn = _dependsOn,
            Authorize = _authorize,
            DirectiveLocations = _directiveLocations,
            FileImports = _fileImports,
            IsPlacement = isPlacement,
            Templates = _templates,
            Purposes = _purposes,
            Provides = _provides,
            Screens = _screens,
            Available = _available,
            Outlets = _outlets,
            RetiredForms = _retiredForms.Count == 0 ? [] : [.. _retiredForms]
        };
}
