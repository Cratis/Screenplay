// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { ScreenDataSyntax, ScreenSyntax, ScreenTitleSyntax } from '../Syntax/Screens';
import type { ApplicationSyntax, FeatureSyntax, ModuleSyntax } from '../Syntax/Structure';
import { screenDirectives } from './OutletInventory';
import type { ParserContext } from './ParserContext';
import { RefusalDeclarations } from './RefusalDeclarations';

export function validateScreenTitleBindings(application: ApplicationSyntax, context: ParserContext): void {
    const declarations = new RefusalDeclarations(application);
    const validate = (screen: ScreenSyntax, scope: readonly string[]): void => {
        const titles = [...screenDirectives(screen.directives)].filter(directive => directive.kind === 'ScreenTitleSyntax');
        const effective = [...screen.directives, ...(screen.contributions ?? []).flatMap(contribution => contribution.directives)]
            .find(directive => directive.kind === 'ScreenTitleSyntax') ?? titles[0];
        for (const title of titles) {
            if (title.binding == null) continue;
            if (title !== effective) context.error(DiagnosticCodes.TitleBindingNeedsSingleItem, 'Only the title used as the screen heading can read from data', title.location);
            else validateTitle(screen, title, title.binding.path, scope, declarations, context);
        }
    };
    const walk = (level: ModuleSyntax | FeatureSyntax, scope: readonly string[]): void => {
        for (const screen of level.screens ?? []) validate(screen, scope);
        for (const feature of level.features) walk(feature, [...scope, feature.name]);
    };
    for (const screen of application.screens ?? []) validate(screen, []);
    for (const module of application.modules) walk(module, [module.name]);
    for (const { slice, scope } of declarations.slices) {
        for (const screen of slice.screens) validate(screen, scope);
    }
}

function validateTitle(screen: ScreenSyntax, title: ScreenTitleSyntax, path: string, scope: readonly string[], declarations: RefusalDeclarations, context: ParserContext): void {
    const sources = [...screenDirectives(screen.directives)].filter((directive): directive is ScreenDataSyntax => directive.kind === 'ScreenDataSyntax' && path.startsWith(`${directive.type.name}.`));
    const source = sources[0];
    if (sources.length !== 1) {
        context.error(DiagnosticCodes.TitleBindingSourceNotScreenData, `Title binding '${path}' must name exactly one data source declared on screen '${screen.name}'`, title.location);
        return;
    }
    const query = declarations.resolveInScope(source.query, scope, slice => slice.queries)?.node;
    let fields = declarations.resolveInScope(source.type.name, scope, slice => slice.readModels)?.node.properties ?? null;
    let collection = source.type.isCollection || query?.returnType.isCollection === true;
    for (const segment of path.substring(source.type.name.length + 1).split('.')) {
        if (collection) break;
        const property = declarations.property(fields, segment);
        if (property === null) {
            context.error(DiagnosticCodes.TitleBindingUnknownProperty, `Title binding '${path}' does not name a property of '${source.type.name}'`, title.location);
            return;
        }
        collection = property.type.isCollection;
        fields = declarations.types.get(property.type.name)?.properties ?? null;
    }
    if (collection) context.error(DiagnosticCodes.TitleBindingNeedsSingleItem, `Title binding '${path}' must read a single item, not a collection`, title.location);
}
