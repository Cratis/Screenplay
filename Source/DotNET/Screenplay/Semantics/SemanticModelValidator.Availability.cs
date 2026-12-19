// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    static readonly HashSet<string> _reservedProvideNames = new(StringComparer.Ordinal)
    {
        "tenant", "identity", "causedBy", "causation", "occurred", "audiences", "command", "arguments"
    };

    // ESM v53 constructs: audiences, availabilities, availability gates and provided values.
    // ESM v74 construct: a rehearsal with its availability preset.
    internal static bool UsesRehearsals(SemanticApplication application) => !application.Rehearsals.IsDefaultOrEmpty;

    // ESM v77 construct: who may select a rehearsal and override availability in it.
    internal static bool UsesRehearsalAccess(SemanticApplication application) =>
        !application.Rehearsals.IsDefaultOrEmpty && application.Rehearsals.Any(UsesRehearsalAccess);

    internal static bool UsesRehearsalAccess(SemanticRehearsal rehearsal) =>
        !rehearsal.Availability.IsDefaultOrEmpty || rehearsal.Policy is not null || rehearsal.Overrides is not null;

    internal static bool UsesAvailability(SemanticApplication application) =>
        !application.Audiences.IsDefaultOrEmpty ||
        !application.Availabilities.IsDefaultOrEmpty ||
        !application.Provides.IsDefaultOrEmpty ||
        application.Modules.Any(module => !module.Available.IsDefaultOrEmpty || !module.Provides.IsDefaultOrEmpty || module.Features.Any(UsesAvailability)) ||
        SlicesOf(application).Any(slice => !slice.Available.IsDefaultOrEmpty || !slice.Provides.IsDefaultOrEmpty ||
            slice.Commands.Any(command => !command.Available.IsDefaultOrEmpty) ||
            slice.Queries.Any(query => !query.Available.IsDefaultOrEmpty) ||
            slice.Screens.Any(screen => !screen.Available.IsDefaultOrEmpty || HasElementGates(screen))) ||
        application.Screens.Any(screen => !screen.Available.IsDefaultOrEmpty || HasElementGates(screen));

    // ESM v55 construct: an exact ordered tag expectation on a then event.
    internal static bool UsesExpectedTags(SemanticApplication application) =>
        SlicesOf(application).Any(slice => slice.Specifications.Any(specification =>
            !specification.ThenEvents.IsDefaultOrEmpty && specification.ThenEvents.Any(value => value.ExpectedTags is not null)));

    // ESM v57 constructs: a provided value computed by a file or an inline code block.
    internal static bool UsesCodeProvides(SemanticApplication application) =>
        HasCodeProvide(application.Provides) ||
        application.Modules.Any(module => HasCodeProvide(module.Provides) || module.Features.Any(UsesCodeProvides)) ||
        SlicesOf(application).Any(slice => HasCodeProvide(slice.Provides));

    // ESM v59 constructs: an explicit availability gate on a screen action or a screen data element.
    internal static bool UsesElementGates(SemanticApplication application) =>
        application.Screens.Any(HasElementGates) ||
        SlicesOf(application).Any(slice => slice.Screens.Any(HasElementGates));

    // ESM v58 constructs: a negated audience (not <Audience>) in an availability gate or a reusable availability.
    internal static bool UsesNegatedAudiences(SemanticApplication application) =>
        (!application.Availabilities.IsDefaultOrEmpty && application.Availabilities.Any(availability => HasNegatedAudience(availability.Requirements))) ||
        application.Screens.Any(screen => HasNegatedAudience(screen.Available)) ||
        application.Modules.Any(module => HasNegatedAudience(module.Available) || module.Features.Any(UsesNegatedAudiences)) ||
        SlicesOf(application).Any(slice =>
            HasNegatedAudience(slice.Available) ||
            slice.Commands.Any(command => HasNegatedAudience(command.Available)) ||
            slice.Queries.Any(query => HasNegatedAudience(query.Available)) ||
            slice.Screens.Any(screen => HasNegatedAudience(screen.Available)));

    static bool HasElementGates(SemanticScreen screen) =>
        screen.Data.Any(data => !data.Available.IsDefaultOrEmpty) ||
        screen.Actions.Any(action => !action.Available.IsDefaultOrEmpty);

    static bool UsesNegatedAudiences(SemanticFeature feature) =>
        HasNegatedAudience(feature.Available) || feature.Features.Any(UsesNegatedAudiences);

    static bool HasNegatedAudience(ImmutableArray<SemanticAvailabilityRequirement> gates) =>
        !gates.IsDefaultOrEmpty && gates.Any(HasNegatedAudience);

    static bool HasNegatedAudience(SemanticAvailabilityRequirement requirement) => requirement switch
    {
        SemanticAudienceRequirement audience => audience.Negated,
        SemanticLogicalAvailability logical => HasNegatedAudience(logical.Left) || HasNegatedAudience(logical.Right),
        _ => false
    };

    static void ValidateExpectedTagsVersion(SemanticApplication application, SemanticVersion version) =>
        ValidateFeatureVersion(
            UsesExpectedTags(application),
            version,
            SemanticVersion.V55,
            "An ESM v55 model must declare an expected tag set on a then event.",
            "Expected tag sets on then events require ESM v55.");

    static bool UsesAvailability(SemanticFeature feature) =>
        !feature.Available.IsDefaultOrEmpty || !feature.Provides.IsDefaultOrEmpty || feature.Features.Any(UsesAvailability);

    static bool UsesCodeProvides(SemanticFeature feature) =>
        HasCodeProvide(feature.Provides) || feature.Features.Any(UsesCodeProvides);

    static bool HasCodeProvide(ImmutableArray<SemanticProvidedValue> provides) =>
        !provides.IsDefaultOrEmpty && provides.Any(provided => provided.Source is SemanticCodeProvideSource);

    static void ValidateAvailabilityVersion(SemanticApplication application, SemanticVersion version)
    {
        ValidateFeatureVersion(
            UsesRehearsals(application),
            version,
            SemanticVersion.V74,
            "An ESM v74 model must declare a rehearsal.",
            "Rehearsals require ESM v74.");
        ValidateFeatureVersion(
            UsesRehearsalAccess(application),
            version,
            SemanticVersion.V77,
            "An ESM v77 model must declare who may select a rehearsal or override availability in it.",
            "Rehearsal access requires ESM v77.");
        if (UsesRehearsals(application)) ValidateRehearsals(application);
        ValidateFeatureVersion(
            UsesElementGates(application),
            version,
            SemanticVersion.V59,
            "An ESM v59 model must declare an availability gate on a screen action or data element.",
            "An availability gate on a screen action or data element requires ESM v59.");
        ValidateFeatureVersion(
            UsesNegatedAudiences(application),
            version,
            SemanticVersion.V58,
            "An ESM v58 model must declare a negated audience.",
            "A negated audience requires ESM v58.");
        ValidateFeatureVersion(
            UsesCodeProvides(application),
            version,
            SemanticVersion.V57,
            "An ESM v57 model must declare a provided value computed by a file or a code block.",
            "A provided value computed by a file or a code block requires ESM v57.");
        ValidateFeatureVersion(
            UsesAvailability(application),
            version,
            SemanticVersion.V53,
            "An ESM v53 model must declare an audience, an availability, an available gate or a provided value.",
            "Audiences, availability gates and provided values require ESM v53.");
        if (!UsesAvailability(application)) return;
        ValidateAvailabilityStructure(application);
    }

    static void ValidateAvailabilityStructure(SemanticApplication application)
    {
        var identityDetails = IdentityDetailNames(application);
        RejectDuplicates(application.Audiences.Select(audience => audience.Name), "audience");
        RejectDuplicates(application.Availabilities.Select(availability => availability.Name), "availability");
        var audiences = application.Audiences.Select(audience => audience.Name).ToHashSet(StringComparer.Ordinal);
        var availabilities = application.Availabilities.ToDictionary(availability => availability.Name, StringComparer.Ordinal);
        var queries = SlicesOf(application).SelectMany(slice => slice.Queries).Select(query => query.Id).ToHashSet();
        foreach (var screen in application.Screens) ValidateScreenGates(screen, availabilities, identityDetails);

        foreach (var audience in application.Audiences) RequireName(audience.Name, "audience");
        foreach (var availability in application.Availabilities)
        {
            RequireName(availability.Name, "availability");
            if (availability.Requirements.IsDefault) throw new InvalidSemanticContract($"Availability '{availability.Name}' must carry its requirements.");
            foreach (var requirement in availability.Requirements) ValidateRequirement(requirement, availabilities, identityDetails);
        }

        ValidateAvailabilityCycles(availabilities);
        ValidateProvides(application.Provides, queries, "application", identityDetails);
        foreach (var module in application.Modules)
        {
            ValidateGates(module.Available, availabilities, identityDetails);
            ValidateProvides(module.Provides, queries, $"module '{module.Name}'", identityDetails);
            foreach (var feature in module.Features) ValidateFeatureAvailability(feature, availabilities, queries, identityDetails);
        }
    }

    static void ValidateRehearsals(SemanticApplication application)
    {
        var identityDetails = IdentityDetailNames(application);
        var audiences = (application.Audiences.IsDefault ? [] : application.Audiences).Select(audience => audience.Name).ToHashSet(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rehearsal in application.Rehearsals)
        {
            if (string.IsNullOrEmpty(rehearsal.Name) || !SemanticRehearsals.IsValidName(rehearsal.Name))
                throw new InvalidSemanticContract($"Rehearsal '{rehearsal.Name}' must start with a letter followed by up to 31 letters, digits or hyphens, and must not be 'Production' or 'Main'.");
            if (!names.Add(rehearsal.Name)) throw new InvalidSemanticContract($"Rehearsal '{rehearsal.Name}' is declared more than once; rehearsal names compare ignoring case.");
            if (rehearsal.Grants.IsDefault || rehearsal.Suspends.IsDefault) throw new InvalidSemanticContract($"Rehearsal '{rehearsal.Name}' must carry its grants and suspensions.");
            foreach (var audience in rehearsal.Grants.Where(audience => !audiences.Contains(audience)))
                throw new InvalidSemanticContract($"Rehearsal '{rehearsal.Name}' grants audience '{audience}', which is not declared.");
            foreach (var path in rehearsal.Suspends.Where(path => !SemanticRehearsals.IsPartPath(path)))
                throw new InvalidSemanticContract($"Rehearsal '{rehearsal.Name}' suspends '{path}', which is not a Module[/Feature...][/Slice] path.");
            ValidateRehearsalAccess(application, rehearsal, identityDetails);
        }
    }

    static void ValidateRehearsalAccess(SemanticApplication application, SemanticRehearsal rehearsal, HashSet<string> identityDetails)
    {
        var availabilities = (application.Availabilities.IsDefault ? [] : application.Availabilities).ToDictionary(availability => availability.Name, StringComparer.Ordinal);
        if (rehearsal.Availability.IsDefault) throw new InvalidSemanticContract($"Rehearsal '{rehearsal.Name}' must carry its availability.");
        ValidateGates(rehearsal.Availability, availabilities, identityDetails);
        ValidateRehearsalPolicy(application, rehearsal.Name, rehearsal.Policy);
        if (rehearsal.Overrides is not { } overrides) return;
        if (!Enum.IsDefined(overrides.Permission)) throw new InvalidSemanticContract($"The overrides of rehearsal '{rehearsal.Name}' must narrow or widen.");
        if (overrides.Availability.IsDefaultOrEmpty) throw new InvalidSemanticContract($"The overrides of rehearsal '{rehearsal.Name}' must name who may override.");
        ValidateGates(overrides.Availability, availabilities, identityDetails);
        ValidateRehearsalPolicy(application, rehearsal.Name, overrides.Policy);
    }

    static void ValidateRehearsalPolicy(SemanticApplication application, string rehearsal, string? policy)
    {
        if (policy is null) return;
        var declared = (application.Policies.IsDefault ? [] : application.Policies).FirstOrDefault(candidate => candidate.Name == policy)
            ?? throw new InvalidSemanticContract($"Rehearsal '{rehearsal}' authorizes with policy '{policy}', which is not declared.");
        if (!declared.Inputs.IsDefaultOrEmpty || !declared.Reads.IsDefaultOrEmpty)
            throw new InvalidSemanticContract($"Rehearsal '{rehearsal}' authorizes with policy '{policy}', which declares inputs or reads only a command or query can supply.");
        if (RequiresCommandOrQuery(declared.Condition))
            throw new InvalidSemanticContract($"Rehearsal '{rehearsal}' authorizes with policy '{policy}', whose condition needs a subject, artifact or recorded state only a command or query can supply.");
    }

    static bool RequiresCommandOrQuery(SemanticPolicyCondition condition) => condition switch
    {
        SemanticClaimCondition { TargetKind: SemanticClaimTargetKind.Subject or SemanticClaimTargetKind.Artifact } or SemanticStatePolicyCondition => true,
        SemanticNotPolicyCondition not => RequiresCommandOrQuery(not.Operand),
        SemanticLogicalPolicyCondition logical => RequiresCommandOrQuery(logical.Left) || RequiresCommandOrQuery(logical.Right),
        _ => false
    };

    static void ValidateFeatureAvailability(SemanticFeature feature, Dictionary<string, SemanticAvailability> availabilities, HashSet<SemanticId> queries, HashSet<string> identityDetails)
    {
        ValidateGates(feature.Available, availabilities, identityDetails);
        ValidateProvides(feature.Provides, queries, $"feature '{feature.Name}'", identityDetails);
        foreach (var nested in feature.Features) ValidateFeatureAvailability(nested, availabilities, queries, identityDetails);
        foreach (var slice in feature.Slices)
        {
            ValidateGates(slice.Available, availabilities, identityDetails);
            ValidateProvides(slice.Provides, queries, $"slice '{slice.Name}'", identityDetails);
            foreach (var command in slice.Commands) ValidateGates(command.Available, availabilities, identityDetails);
            foreach (var query in slice.Queries) ValidateGates(query.Available, availabilities, identityDetails);
            foreach (var screen in slice.Screens) ValidateScreenGates(screen, availabilities, identityDetails);
        }
    }

    static void ValidateScreenGates(SemanticScreen screen, Dictionary<string, SemanticAvailability> availabilities, HashSet<string> identityDetails)
    {
        ValidateGates(screen.Available, availabilities, identityDetails);
        foreach (var data in screen.Data) ValidateGates(data.Available, availabilities, identityDetails);
        foreach (var action in screen.Actions) ValidateGates(action.Available, availabilities, identityDetails);
    }

    static void ValidateGates(ImmutableArray<SemanticAvailabilityRequirement> gates, Dictionary<string, SemanticAvailability> availabilities, HashSet<string> identityDetails)
    {
        if (gates.IsDefaultOrEmpty) return;
        foreach (var gate in gates) ValidateRequirement(gate, availabilities, identityDetails);
    }

    static void ValidateRequirement(SemanticAvailabilityRequirement requirement, Dictionary<string, SemanticAvailability> availabilities, HashSet<string> identityDetails)
    {
        switch (requirement)
        {
            case SemanticAudienceRequirement audience:
                RequireName(audience.Audience, "audience reference");
                break;
            case SemanticAvailabilityReference reference:
                if (!availabilities.ContainsKey(reference.Availability)) throw new InvalidSemanticContract($"An availability gate names unknown availability '{reference.Availability}'.");
                break;
            case SemanticConditionRequirement condition:
                ValidateAvailabilityCondition(condition.Condition, identityDetails);
                break;
            case SemanticLogicalAvailability logical:
                ValidateRequirement(logical.Left, availabilities, identityDetails);
                ValidateRequirement(logical.Right, availabilities, identityDetails);
                break;
            default: throw new InvalidSemanticContract("Unknown availability requirement.");
        }
    }

    static void ValidateAvailabilityCondition(SemanticAvailabilityCondition condition, HashSet<string> identityDetails)
    {
        switch (condition)
        {
            case SemanticAvailabilityComparison comparison:
                RequireContextPath(comparison.Path);
                RejectIdentityDetailPath(comparison.Path, identityDetails, "an availability gate");
                ValidateContextOperand(comparison.Operand, identityDetails, "an availability gate");
                break;
            case SemanticLogicalAvailabilityCondition logical:
                ValidateAvailabilityCondition(logical.Left, identityDetails);
                ValidateAvailabilityCondition(logical.Right, identityDetails);
                break;
            default: throw new InvalidSemanticContract("Unknown availability condition.");
        }
    }

    static void ValidateContextOperand(SemanticContextOperand operand, HashSet<string> identityDetails, string position)
    {
        if ((operand.Path is null) == (operand.Value is null)) throw new InvalidSemanticContract("A context operand is either a context path or a literal.");
        if (operand.Path is null) return;
        RequireContextPath(operand.Path);
        RejectIdentityDetailPath(operand.Path, identityDetails, position);
    }

    static void RequireContextPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.StartsWith("$context", StringComparison.Ordinal) || path.StartsWith('.') || path.EndsWith('.'))
        {
            throw new InvalidSemanticContract($"'{path}' is not a context path; write it without the '$context.' prefix, for example 'vessel.hasReported'.");
        }
    }

    static void ValidateProvides(ImmutableArray<SemanticProvidedValue> provides, HashSet<SemanticId> queries, string owner, HashSet<string> identityDetails)
    {
        if (provides.IsDefaultOrEmpty) return;
        RejectDuplicates(provides.Select(provided => provided.Name), $"provided value of {owner}");
        foreach (var provided in provides)
        {
            RequireName(provided.Name, "provided value");
            if ((provided.Type is null) == (provided.ReadModel is null)) throw new InvalidSemanticContract($"Provided value '{provided.Name}' needs exactly one of a type or a read model.");
            if (_reservedProvideNames.Contains(provided.Name)) throw new InvalidSemanticContract($"'{provided.Name}' is a built-in context name and cannot be provided.");
            ValidateProvideSource(provided, queries, identityDetails);
        }
    }

    static void ValidateProvideSource(SemanticProvidedValue provided, HashSet<SemanticId> queries, HashSet<string> identityDetails)
    {
        switch (provided.Source)
        {
            case SemanticQueryProvideSource query:
                if (!queries.Contains(query.Query)) throw new InvalidSemanticContract($"Provided value '{provided.Name}' names an unknown query.");
                foreach (var operand in query.By.IsDefault ? [] : query.By) ValidateContextOperand(operand, identityDetails, "a provided value");
                break;
            case SemanticHostProvideSource:
                break;
            case SemanticValueProvideSource value:
                ValidateContextOperand(value.Value, identityDetails, "a provided value");
                break;
            case SemanticCodeProvideSource code:
                RequireName(code.Implementation, $"implementation requirement of provided value '{provided.Name}'");
                break;
            default: throw new InvalidSemanticContract($"Provided value '{provided.Name}' has an unknown source.");
        }
    }

    static void ValidateAvailabilityCycles(Dictionary<string, SemanticAvailability> availabilities)
    {
        var state = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var name in availabilities.Keys) Visit(name, availabilities, state);

        static void Visit(string name, Dictionary<string, SemanticAvailability> availabilities, Dictionary<string, int> state)
        {
            if (state.TryGetValue(name, out var seen))
            {
                if (seen == 1) throw new InvalidSemanticContract($"Availability '{name}' builds on itself.");
                return;
            }

            state[name] = 1;
            foreach (var requirement in availabilities[name].Requirements)
            {
                foreach (var reference in References(requirement).Where(availabilities.ContainsKey)) Visit(reference, availabilities, state);
            }

            state[name] = 2;
        }

        static IEnumerable<string> References(SemanticAvailabilityRequirement requirement) => requirement switch
        {
            SemanticAvailabilityReference reference => [reference.Availability],
            SemanticLogicalAvailability logical => References(logical.Left).Concat(References(logical.Right)),
            _ => []
        };
    }

    static void RejectDuplicates(IEnumerable<string> names, string description)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            if (!seen.Add(name)) throw new InvalidSemanticContract($"The {description} '{name}' is declared more than once.");
        }
    }

    static void RequireName(string? name, string description)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidSemanticContract($"An {description} needs a name.");
    }
}
