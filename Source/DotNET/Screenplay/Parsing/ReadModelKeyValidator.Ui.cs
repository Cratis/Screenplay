// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class ReadModelKeyValidator
{
    private sealed partial class KeyChecks
    {
        internal void ValidateScreens(SliceSyntax slice, DeclarationScope scope)
        {
            foreach (var screen in slice.Screens)
            {
                var walker = new Lookups(
                    queryName => _declarations.Resolve(queryName, scope, owner => owner.Queries, query => query.Name),
                    ValidateUi,
                    navigation => ValidateNavigation(navigation, scope));
                walker.VisitScreen(screen);
            }
        }

        internal void ValidateForms(ApplicationSyntax application)
        {
            foreach (var module in application.Modules)
            {
                foreach (var form in module.Forms ?? []) ValidateForm(form, new DeclarationScope([module.Name]));
            }
        }

        void ValidateForm(FormSyntax form, DeclarationScope scope)
        {
            if (form.Populate is FormPopulateViaQuerySyntax populate)
            {
                ValidatePopulate(populate, scope);
            }
            if (form.OnSubmit is { } navigation) ValidateNavigation(navigation, scope);
        }

        void ValidatePopulate(FormPopulateViaQuerySyntax populate, DeclarationScope scope)
        {
            var query = _declarations.Resolve(populate.Query, scope, owner => owner.Queries, item => item.Name);
            if (query is { } resolved) ValidateUi(resolved, populate.By, populate.Location);
        }

        void ValidateNavigation(ScreenNavigateSyntax navigation, DeclarationScope scope)
        {
            if (_declarations.Resolve(navigation.Screen, scope, owner => owner.Screens, screen => screen.Name) is not { } resolved) return;
            var collector = new DataLookups();
            collector.VisitScreen(resolved.Node);
            foreach (var data in collector.Data)
            {
                if (_declarations.Resolve(data.Query, resolved.Scope, owner => owner.Queries, query => query.Name) is { } query)
                {
                    ValidateUi(query, navigation.By, navigation.Location);
                }
            }
        }

        void ValidateUi((QuerySyntax Node, DeclarationScope Scope) resolved, string? by, SourceLocation location)
        {
            if (!resolved.Node.ReturnType.IsCollection)
            {
                var key = _declarations.ViewKey(resolved.Node.ReturnType.Name, resolved.Scope);
                if (key.Length > 1) Complete(key, by is null ? [] : [by], location);
            }
        }
    }

    sealed class Lookups(
        Func<string, (QuerySyntax Node, DeclarationScope Scope)?> resolve,
        Action<(QuerySyntax Node, DeclarationScope Scope), string?, SourceLocation> check,
        Action<ScreenNavigateSyntax> navigate) : ScreenplaySyntaxWalker
    {
        public override void VisitScreenData(ScreenDataSyntax syntax)
        {
            if (resolve(syntax.Query) is { } query) check(query, syntax.By, syntax.Location);
            base.VisitScreenData(syntax);
        }

        public override void VisitScreenNavigate(ScreenNavigateSyntax syntax)
        {
            navigate(syntax);
            base.VisitScreenNavigate(syntax);
        }
    }

    sealed class DataLookups : ScreenplaySyntaxWalker
    {
        internal List<ScreenDataSyntax> Data { get; } = [];

        public override void VisitScreenData(ScreenDataSyntax syntax)
        {
            Data.Add(syntax);
            base.VisitScreenData(syntax);
        }
    }
}
