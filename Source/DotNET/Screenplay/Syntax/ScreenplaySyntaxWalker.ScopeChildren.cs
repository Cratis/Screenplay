// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Syntax;

public abstract partial class ScreenplaySyntaxWalker
{
    void VisitScopeIntent(
        IEnumerable<PurposeReferenceSyntax> purposes,
        IEnumerable<ProvideSyntax> provides,
        IEnumerable<AvailableSyntax> available,
        IEnumerable<SpecificationExampleSyntax> examples)
    {
        foreach (var purpose in purposes) VisitPurposeReference(purpose);
        foreach (var provide in provides) VisitProvide(provide);
        foreach (var gate in available) VisitAvailable(gate);
        foreach (var example in examples) VisitSpecificationExample(example);
    }

    void VisitScopeRequirements(IEnumerable<DependsOnSyntax> dependencies, IEnumerable<FileImportSyntax> imports, AuthorizeSyntax? authorize)
    {
        foreach (var dependency in dependencies) VisitDependsOn(dependency);

        foreach (var import in imports)
        {
            VisitFileImport(import);
        }

        if (authorize is not null)
        {
            VisitAuthorize(authorize);
        }
    }

    void VisitModuleScreens(ModuleSyntax syntax)
    {
        foreach (var screenTemplate in syntax.ScreenTemplates)
        {
            VisitScreenTemplate(screenTemplate);
        }

        foreach (var dialogTemplate in syntax.DialogTemplates ?? [])
        {
            VisitDialogTemplate(dialogTemplate);
        }

        foreach (var form in syntax.Forms ?? [])
        {
            VisitForm(form);
        }

        foreach (var contribution in syntax.Contributions ?? [])
        {
            VisitContribution(contribution);
        }

        foreach (var outlet in syntax.Outlets)
        {
            VisitOutlet(outlet);
        }

        foreach (var screen in syntax.Screens) VisitScreen(screen);
    }
}
