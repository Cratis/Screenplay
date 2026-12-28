// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Warns about every value an action or a toolbar item passes to a dialog template, which declares no key that receives it.
/// </summary>
/// <remarks>
/// It walks the authored tree rather than the places interactions are resolved from, so an opener is reported once
/// wherever it is nested, and a shared behavior is reported where it is declared rather than for each <c>uses</c>.
/// </remarks>
internal sealed class DialogTemplateValueValidator : ScreenplaySyntaxWalker
{
    readonly List<(string Template, string Name, SourceLocation Location)> _values = [];

    /// <summary>
    /// Validates every value passed to a dialog template in the application.
    /// </summary>
    /// <param name="application">The application to validate.</param>
    /// <param name="context">The context diagnostics are reported to.</param>
    public static void Validate(ApplicationSyntax application, ParserContext context)
    {
        var validator = new DialogTemplateValueValidator();
        validator.VisitApplication(application);
        foreach (var (template, name, location) in validator._values
            .OrderBy(value => value.Location.Path ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(value => value.Location.Line)
            .ThenBy(value => value.Location.Column))
        {
            context.Warning(DiagnosticCodes.DialogTemplateParameterNotExported, $"Parameter '{name}' is left out of the UI contract - dialog template '{template}' declares no key that receives it", location);
        }
    }

    /// <inheritdoc/>
    public override void VisitOpenDialogAction(OpenDialogActionSyntax syntax)
    {
        _values.AddRange(syntax.Arguments.Select(argument => (syntax.DialogTemplate, argument.Name, argument.Location)));
        base.VisitOpenDialogAction(syntax);
    }

    /// <inheritdoc/>
    public override void VisitScreenToolbar(ScreenToolbarSyntax syntax)
    {
        foreach (var item in syntax.Items.Where(item => item.Kind == ToolbarItemKind.Dialog))
        {
            _values.AddRange(item.Parameters.Select(parameter => (item.Target, parameter.Name, parameter.Location)));
        }

        base.VisitScreenToolbar(syntax);
    }
}
