// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Languages;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Files;

/// <summary>
/// Merges the parsed documents of a folder into the one application they describe, then resolves the cross
/// references of the whole.
/// </summary>
/// <remarks>
/// The rule the merge is built on: <b>the documents of a folder are one document</b>. Modules and features
/// therefore combine by name rather than collide - that is what lets a slice live in its own file while still
/// belonging to its feature - and everything else accumulates exactly as it would within a single document.
/// <para>
/// Where a name can only mean one thing, the merge reports a duplicate <b>only when it is declared in more
/// than one file</b>. A duplicate inside one file keeps whatever the single document compiler already does
/// with it, so compiling one document is unaffected by any of this.
/// </para>
/// </remarks>
internal static partial class PlayFolderMerge
{
    /// <summary>
    /// Merges parsed documents into one application and resolves its cross references.
    /// </summary>
    /// <param name="documents">The <see cref="CompilationResult{TResult}">parsed documents</see>, in path order.</param>
    /// <param name="allowUnresolvedPersonaPolicies">Whether draft authoring may retain unresolved persona references as warnings.</param>
    /// <returns>The <see cref="CompilationResult{TResult}"/> of the folder as a whole.</returns>
    public static CompilationResult<ApplicationSyntax> Merge(IReadOnlyList<CompilationResult<ApplicationSyntax>> documents, bool allowUnresolvedPersonaPolicies = false)
    {
        var context = ParserContext.ForDiagnostics();
        var application = MergeApplications([.. documents.Select(document => document.Value).OfType<ApplicationSyntax>()], context);
        var validation = new ParserContext(new([]), languages: new ScreenplayLanguageRegistry(triggers: application.RegisteredTriggers?.Values)) { SourceOptions = application.SourceOptions };
        application = ScreenplayValidator.Validate(application, validation, allowUnresolvedPersonaPolicies);

        // A document that declares 'Time' beside its own 'concept X : Time' has already said so.
        var reported = documents.SelectMany(document => document.Diagnostics)
            .Where(diagnostic => diagnostic.Code == DiagnosticCodes.UnknownPrimitiveType)
            .Select(diagnostic => diagnostic.Location).ToHashSet();
        var merged = validation.Diagnostics.Where(diagnostic => diagnostic.Code != DiagnosticCodes.UnknownPrimitiveType || !reported.Contains(diagnostic.Location));

        return new(application, [.. documents.SelectMany(document => document.Diagnostics), .. context.Diagnostics, .. merged, .. ProductionDestinationDiagnostics.In(application)]);
    }

    static ApplicationSyntax MergeApplications(IReadOnlyList<ApplicationSyntax> applications, ParserContext context)
    {
        // A concept and a type name the same kind of thing to everything that references one, so they share a
        // namespace and are checked against each other rather than each on their own.
        var named = new Dictionary<string, SourceLocation>(StringComparer.Ordinal);
        var concepts = DeclaredInOneFile(applications.SelectMany(application => application.Concepts), concept => concept.Name, concept => concept.Location, "declaration of", context, claimed: named);
        var types = DeclaredInOneFile(applications.SelectMany(application => application.Types ?? []), type => type.Name, type => type.Location, "declaration of", context, claimed: named);

        return new(
            [.. applications.SelectMany(application => application.Imports)
                .GroupBy(import => import.QualifiedName, StringComparer.Ordinal)
                .Select(group => group.First())],
            concepts,
            DeclaredInOneFile(applications.SelectMany(application => application.Policies), policy => policy.Name, policy => policy.Location, "policy", context),
            MergeModules(applications.SelectMany(application => application.Modules), context),
            applications.Count > 0 ? applications[0].Location : SourceLocation.Start,
            OnlyOne(applications.Select(application => application.Domain), domain => domain.Location, "domain", context),
            DeclaredInOneFile(applications.SelectMany(application => application.Personas ?? []), persona => persona.Name, persona => persona.Location, "persona", context),
            [.. applications.SelectMany(application => application.Seeds ?? [])],
            OnlyOne(applications.Select(application => application.Authentication), authentication => authentication.Location, "authentication block", context),
            types,
            DeclaredInOneFile(applications.SelectMany(application => application.UiProfiles ?? []), profile => profile.Name, profile => profile.Location, "ui profile", context),
            DeclaredInOneFile(applications.SelectMany(application => application.Themes ?? []), theme => theme.Name, theme => theme.Location, "theme", context),
            DeclaredInOneFile(applications.SelectMany(application => application.Triggers ?? []), trigger => trigger.Name, trigger => trigger.Location, "trigger", context),
            DeclaredInOneFile(applications.SelectMany(application => application.Layouts ?? []), layout => layout.Name, layout => layout.Location, "layout", context))
        {
            // A behavior is declared at the top level, so it merges and is name-checked across the folder the
            // same way a layout or a theme is. Without this a 'uses' in one file cannot see a behavior declared
            // in another - and the folder is one application.
            Users = DeclaredInOneFile(applications.SelectMany(application => application.Users), user => user.Name, user => user.Location, "user", context),
            Storylines = DeclaredInOneFile(applications.SelectMany(application => application.Storylines), storyline => storyline.Name, storyline => storyline.Location, "storyline", context),
            Shapes = DeclaredInOneFile(applications.SelectMany(application => application.Shapes), shape => shape.Name, shape => shape.Location, "shape", context),
            Screens = [.. applications.SelectMany(application => application.Screens)],
            ReactionProductionMode = MergeReactionProductionMode(applications, context),
            CommandReadMode = MergeCommandReadMode(applications, context),
            TimeZone = MergeTimeZone(applications, context),
            DefaultLocale = MergeDefaultLocale(applications, context),
            Platform = MergePlatform(applications, context),
            Context = OnlyOne(applications.Select(application => application.Context), value => value.Location, "context block", context),
            Identity = OnlyOne(applications.Select(application => application.Identity), identity => identity.Location, "identity block", context),
            DesignSystems = OnlyOne(applications.SelectMany(application => application.DesignSystems), designSystem => designSystem.Location, "design system", context) is { } designSystem ? [designSystem] : [],
            Onboarding = OnlyOne(applications.Select(application => application.Onboarding), onboarding => onboarding.Location, "onboarding block", context),
            Agents = MergeAgents(applications, context),
            SourceOptions = SourceNumericModes.Consensus(applications, context.Add),
            Examples = [.. applications.SelectMany(application => application.Examples)],
            Systems = [.. applications.SelectMany(application => application.Systems)],
            StateMachines = DeclaredInOneFile(applications.SelectMany(application => application.StateMachines), machine => machine.Name, machine => machine.Location, "state machine", context),
            Workflows = DeclaredInOneFile(applications.SelectMany(application => application.Workflows), workflow => workflow.Name, workflow => workflow.Location, "workflow", context),
            SampleDataPacks = DeclaredInOneFile(applications.SelectMany(application => application.SampleDataPacks), pack => pack.Name, pack => pack.Location, "sample data pack", context),
            Purposes = DeclaredInOneFile(applications.SelectMany(application => application.Purposes), purpose => purpose.Name, purpose => purpose.Location, "purpose", context),
            Provides = [.. applications.SelectMany(application => application.Provides)],
            Audiences = DeclaredInOneFile(applications.SelectMany(application => application.Audiences), audience => audience.Name, audience => audience.Location, "audience", context),
            Availabilities = DeclaredInOneFile(applications.SelectMany(application => application.Availabilities), availability => availability.Name, availability => availability.Location, "availability", context),

            // Sink names are compared ignoring case across the whole application, so the validator reports duplicates.
            Sinks = [.. applications.SelectMany(application => application.Sinks)],
            Services = [.. applications.SelectMany(application => application.Services)],

            // Secret names are compared ignoring case across the whole application, so the validator reports duplicates.
            Secrets = [.. applications.SelectMany(application => application.Secrets)],

            // Rehearsal names are compared ignoring case across the whole application, so the validator reports duplicates.
            Rehearsals = [.. applications.SelectMany(application => application.Rehearsals)],

            // Role names are compared across the whole application, so the validator reports duplicates.
            Roles = [.. applications.SelectMany(application => application.Roles)],
            Groups = [.. applications.SelectMany(application => application.Groups)],

            // Preserve physical parents; a duplicate source makes every child scope ambiguous.
            EventSources = [.. applications.SelectMany(application => application.EventSources)],
            Behaviors = DeclaredInOneFile(applications.SelectMany(application => application.Behaviors), behavior => behavior.Name ?? string.Empty, behavior => behavior.Location, "behavior", context),
            SourceComments = [.. applications.SelectMany(application => application.SourceComments)],
            StickyNotes = [.. applications.SelectMany(application => application.StickyNotes)],
            Exposures = [.. applications.SelectMany(application => application.Exposures)],
            InstanceContributions = [.. applications.SelectMany(application => application.InstanceContributions)],
            FileImports = [.. applications.SelectMany(application => application.FileImports)],
            RegisteredTriggers = MergeRegisteredTriggers(applications, context)
        };
    }

    static CommandReadMode? MergeCommandReadMode(IReadOnlyList<ApplicationSyntax> applications, ParserContext context)
    {
        var declared = applications.Where(application => application.CommandReadMode is not null).ToArray();
        foreach (var extra in declared.Skip(1))
        {
            context.Error(DiagnosticCodes.InvalidCommandReadsDeclaration, "Declare 'command reads protected' once at the application root.", extra.Location);
        }

        return declared.FirstOrDefault()?.CommandReadMode;
    }

    static TimeZoneSyntax? MergeTimeZone(IReadOnlyList<ApplicationSyntax> applications, ParserContext context)
    {
        var declared = applications.Where(application => application.TimeZone is not null).ToArray();
        foreach (var extra in declared.Skip(1))
        {
            context.Error(DiagnosticCodes.InvalidTimeZoneDeclaration, "Declare 'time zone' once at the application root.", extra.Location);
        }

        return declared.FirstOrDefault()?.TimeZone;
    }

    static DefaultLocaleSyntax? MergeDefaultLocale(IReadOnlyList<ApplicationSyntax> applications, ParserContext context)
    {
        var declared = applications.Where(application => application.DefaultLocale is not null).ToArray();
        foreach (var extra in declared.Skip(1))
        {
            context.Error(DiagnosticCodes.InvalidDefaultLocaleDeclaration, "Declare 'default locale' only once across all application-root files.", extra.DefaultLocale!.Location);
        }

        return declared.FirstOrDefault()?.DefaultLocale;
    }

    static PlatformSyntax? MergePlatform(IReadOnlyList<ApplicationSyntax> applications, ParserContext context)
    {
        var declared = applications.Where(application => application.Platform is not null).ToArray();
        foreach (var extra in declared.Skip(1))
        {
            context.Error(DiagnosticCodes.InvalidPlatformDeclaration, "Declare 'platform' only once across all application-root files.", extra.Platform!.Location);
        }

        return declared.FirstOrDefault()?.Platform;
    }

    static ReactionProductionMode? MergeReactionProductionMode(IReadOnlyList<ApplicationSyntax> applications, ParserContext context)
    {
        var declared = applications.Where(application => application.ReactionProductionMode is not null).ToArray();
        foreach (var extra in declared.Skip(1))
        {
            context.Error(DiagnosticCodes.InvalidReactionBatchesDeclaration, "Declare 'reaction batches atomic' once at the application root.", extra.Location);
        }

        return declared.FirstOrDefault()?.ReactionProductionMode;
    }

    static ImmutableDictionary<string, TriggerDefinition> MergeRegisteredTriggers(IReadOnlyList<ApplicationSyntax> applications, ParserContext context)
    {
        var registrations = new Dictionary<string, TriggerDefinition>(StringComparer.Ordinal);
        foreach (var application in applications)
        {
            foreach (var (name, definition) in application.RegisteredTriggers ?? ScreenplayLanguageRegistry.Default.Triggers)
            {
                if (registrations.TryGetValue(name, out var previous) &&
                    ((previous.Values is null) != (definition.Values is null) ||
                        (previous.Values is not null && definition.Values is not null && !previous.Values.SequenceEqual(definition.Values, StringComparer.Ordinal))))
                {
                    context.Error(DiagnosticCodes.InvalidSemanticBinding, $"Documents disagree on the registered shape of trigger '{name}'.", application.Location);
                }

                registrations.TryAdd(name, definition);
            }
        }

        return registrations.ToImmutableDictionary(StringComparer.Ordinal);
    }

    static AgentsSyntax? MergeAgents(IEnumerable<ApplicationSyntax> applications, ParserContext context)
    {
        AgentsSyntax? result = null;
        foreach (var agents in applications.Select(application => application.Agents).OfType<AgentsSyntax>())
        {
            if (result is not null)
            {
                context.Error(DiagnosticCodes.DuplicateAgentsDeclaration, "An application can declare only one agents block", agents.Location);
            }
            else
            {
                result = agents;
            }
        }

        return result;
    }

    /// <summary>
    /// Keeps the first of a declaration the application can only have one of, reporting every later one.
    /// </summary>
    /// <typeparam name="TSyntax">The type of the declaration.</typeparam>
    /// <param name="declarations">The declaration of each document, absent as <c>null</c>.</param>
    /// <param name="location">Reads the <see cref="SourceLocation"/> of a declaration.</param>
    /// <param name="keyword">The name of the construct, used in the diagnostic.</param>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    /// <returns>The first declaration, or <c>null</c> when no document declares one.</returns>
    /// <remarks>
    /// Each document holds at most one already - the parser rejects a second within a document - so anything
    /// found here came from another file.
    /// </remarks>
    static TSyntax? OnlyOne<TSyntax>(
        IEnumerable<TSyntax?> declarations,
        Func<TSyntax, SourceLocation> location,
        string keyword,
        ParserContext context)
        where TSyntax : class
    {
        var declared = declarations.OfType<TSyntax>().ToList();
        foreach (var extra in declared.Skip(1))
        {
            context.Error(
                DiagnosticCodes.RepeatedSingularDeclarationAcrossFiles,
                $"The folder already declares a {keyword} in '{Describe(location(declared[0]).Path)}' - a folder compiles to one application, which can have at most one",
                location(extra));
        }

        return declared.Count > 0 ? declared[0] : null;
    }

    /// <summary>
    /// Keeps every declaration whose name is not already claimed by another file, reporting the ones that are.
    /// </summary>
    /// <typeparam name="TSyntax">The type of the declaration.</typeparam>
    /// <param name="declarations">The declarations of every document, in path order.</param>
    /// <param name="name">Reads the name of a declaration.</param>
    /// <param name="location">Reads the <see cref="SourceLocation"/> of a declaration.</param>
    /// <param name="keyword">The name of the construct, used in the diagnostic.</param>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    /// <param name="within">The declaration the names have to be unique within, used in the diagnostic.</param>
    /// <param name="claimed">The names already claimed, when several kinds of declaration share one namespace.</param>
    /// <returns>The declarations that survive.</returns>
    static List<TSyntax> DeclaredInOneFile<TSyntax>(
        IEnumerable<TSyntax> declarations,
        Func<TSyntax, string> name,
        Func<TSyntax, SourceLocation> location,
        string keyword,
        ParserContext context,
        string? within = null,
        Dictionary<string, SourceLocation>? claimed = null)
    {
        var kept = new List<TSyntax>();
        claimed ??= new(StringComparer.Ordinal);

        foreach (var declaration in declarations)
        {
            var current = location(declaration);
            if (claimed.TryGetValue(name(declaration), out var first) && !string.Equals(first.Path, current.Path, StringComparison.Ordinal))
            {
                context.Error(
                    DiagnosticCodes.RepeatedDeclarationAcrossFiles,
                    $"Duplicate {keyword} '{name(declaration)}'{(within is null ? string.Empty : $" in {within}")} - already declared in '{Describe(first.Path)}'",
                    current);
                continue;
            }

            claimed.TryAdd(name(declaration), current);
            kept.Add(declaration);
        }

        return kept;
    }

    static string Describe(string? path) => path ?? "another file";
}
