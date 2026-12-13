// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal sealed class PropertyChoiceValidator(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context) : ScreenplaySyntaxWalker
{
    readonly List<string> _scope = [];

    public override void VisitModule(ModuleSyntax syntax) => Within(syntax.Name, () => base.VisitModule(syntax));

    public override void VisitFeature(FeatureSyntax syntax) => Within(syntax.Name, () => base.VisitFeature(syntax));

    public override void VisitSlice(SliceSyntax syntax) => Within(syntax.Name, () => base.VisitSlice(syntax));

    public override void VisitScreenToolbar(ScreenToolbarSyntax syntax)
    {
        foreach (var item in syntax.Items.Where(item => item.Choices.Any()))
        {
            var command = declarations.Resolve(item.Target, new(_scope), slice => slice.Commands, command => command.Name)?.Node;
            Check(item.Choices, item.Parameters, command, ($"Toolbar item '{item.Name}'", DiagnosticCodes.UnknownScreenDirective));
        }

        base.VisitScreenToolbar(syntax);
    }

    public override void VisitToolbarButton(ToolbarButtonSyntax syntax)
    {
        if (syntax.Slice is { } target && syntax.Choices.Any())
        {
            var slices = ToolbarButtonValidator.AllSlices(application);
            var command = HookValidator.ResolveSlice(slices, target) is { Type: SliceType.StateChange } slice && slice.Commands.ToArray() is [var only] ? only : null;
            Check(syntax.Choices, [], command, ($"Toolbar button '{syntax.Id}'", DiagnosticCodes.InvalidToolbarButton));
        }

        base.VisitToolbarButton(syntax);
    }

    internal static void Validate(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context) =>
        new PropertyChoiceValidator(application, declarations, context).VisitApplication(application);

    void Within(string name, Action visit)
    {
        _scope.Add(name);
        visit();
        _scope.RemoveAt(_scope.Count - 1);
    }

    void Check(IEnumerable<PropertyChoiceSyntax> choices, IEnumerable<ScreenNavigationParameterSyntax> parameters, CommandSyntax? command, (string Name, string Code) host)
    {
        foreach (var choice in choices)
        {
            if (command is null)
            {
                context.Error(host.Code, $"{host.Name} must invoke a single command to choose '{choice.Property}'", choice.Location);
                continue;
            }

            CheckInput(choice, parameters, command, host.Name);
        }
    }

    void CheckInput(PropertyChoiceSyntax choice, IEnumerable<ScreenNavigationParameterSyntax> parameters, CommandSyntax command, string host)
    {
        var inputs = command.Properties.Where(property => !property.IsGenerated).ToArray();
        if (Array.Find(inputs, property => property.Name == choice.Property) is not { } input)
        {
            var names = string.Join(", ", inputs.Select(property => property.Name).DefaultIfEmpty("none"));
            context.Error(DiagnosticCodes.UnknownChosenInput, $"{host} chooses '{choice.Property}', which is not a choosable input of '{command.Name}' - inputs: {names}", choice.Location);
            return;
        }

        if (parameters.Any(parameter => parameter.Name == choice.Property))
        {
            context.Error(DiagnosticCodes.ConflictingInputChoice, $"{host} both chooses '{choice.Property}' and binds it with 'parameter'", choice.Location);
        }

        CheckQuery(choice, input);
    }

    void CheckQuery(PropertyChoiceSyntax choice, PropertySyntax input)
    {
        var query = declarations.Resolve(choice.Query, new(_scope), slice => slice.Queries, query => query.Name);
        var model = query is { } found
            ? declarations.Resolve(found.Node.ReturnType.Name, found.Scope, slice => slice.ReadModels ?? [], model => model.Name)?.Node
            : null;
        var subject = $"Input '{choice.Property}'";
        if (!FormFieldChoices.Check(context, subject, (choice.Query, choice.Show, choice.Location), (query?.Node, model))) return;

        CheckKey(choice, input.Type.Name, model);
        CheckParameters(choice, query!.Value.Node);
    }

    void CheckKey(PropertyChoiceSyntax choice, string conceptName, ReadModelSyntax? model)
    {
        var subject = $"Input '{choice.Property}'";

        var keys = model?.Properties.Count(property => property.IsKey && !property.Type.IsOptional && !property.Type.IsCollection && property.Type.Name == conceptName) ?? 0;
        if (keys != 1 || application.Concepts.Count(concept => concept.Name == conceptName) != 1)
        {
            context.Error(DiagnosticCodes.InvalidFormFieldChoices, $"{subject} chooses from query '{choice.Query}', whose rows must have exactly one key of concept '{conceptName}'", choice.Location);
        }
    }

    void CheckParameters(PropertyChoiceSyntax choice, QuerySyntax query)
    {
        var parameters = query.Filters.Concat(query.ByParts);
        if (query.By is { } by) parameters = parameters.Prepend(by);
        if (parameters.FirstOrDefault(parameter => !parameter.Type.IsOptional && parameter.Source is null) is { } required)
        {
            context.Error(DiagnosticCodes.InvalidFormFieldChoices, $"Input '{choice.Property}' chooses from query '{choice.Query}', which requires parameter '{required.Name}'", choice.Location);
        }
    }
}
