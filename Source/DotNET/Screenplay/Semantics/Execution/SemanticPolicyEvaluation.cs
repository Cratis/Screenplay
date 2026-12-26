// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution;

internal enum SemanticPolicyOutcome
{
    Allow,
    Deny,
    Unsupported
}

internal readonly record struct SemanticPolicyDecision(SemanticPolicyOutcome Outcome, string? Policy = null, string? Details = null, bool StateUnavailable = false);

internal static class SemanticPolicyEvaluation
{
    internal static SemanticPolicyDecision Evaluate(
        SemanticAuthorization? authorization,
        SemanticExecutionPlan plan,
        SemanticCaller? caller,
        IReadOnlyDictionary<string, SemanticValue> artifact,
        SemanticValue? subject,
        IEnumerable<SemanticProperty> properties,
        SemanticReactionIdentity? runsAs = null,
        SemanticPolicyBodyExecution? bodies = null,
        string? tenant = null,
        DateTimeOffset? occurred = null,
        bool hasPolicySubject = true,
        System.Collections.Immutable.ImmutableArray<SemanticReadModelInstance> readModels = default,
        string? stateUnavailable = null,
        CancellationToken cancellationToken = default)
        => Evaluate(authorization, plan.Model.Application, caller, artifact, subject, properties, runsAs, bodies, tenant, occurred, hasPolicySubject, readModels, stateUnavailable, cancellationToken);

    internal static SemanticPolicyDecision Evaluate(
        SemanticAuthorization? authorization,
        SemanticApplication application,
        SemanticCaller? caller,
        IReadOnlyDictionary<string, SemanticValue> artifact,
        SemanticValue? subject,
        IEnumerable<SemanticProperty> properties,
        SemanticReactionIdentity? runsAs = null,
        SemanticPolicyBodyExecution? bodies = null,
        string? tenant = null,
        DateTimeOffset? occurred = null,
        bool hasPolicySubject = true,
        System.Collections.Immutable.ImmutableArray<SemanticReadModelInstance> readModels = default,
        string? stateUnavailable = null,
        CancellationToken cancellationToken = default)
    {
        if (authorization is null || IsAnonymous(authorization, application)) return new(SemanticPolicyOutcome.Allow);
        if (runsAs is not null)
        {
            if (runsAs is not { Kind: SemanticReactionIdentityKind.System, Roles.IsDefault: false }) return new(SemanticPolicyOutcome.Deny);
            caller = new(true, runsAs.Roles, []);
        }
        if (caller is not { Roles.IsDefault: false, Claims.IsDefault: false }) return new(SemanticPolicyOutcome.Deny);

        SemanticPolicyContext Context() => new(
            new([.. properties.Where(property => artifact.ContainsKey(property.Name)).Select(property => new SemanticPropertyValue(property.Id, artifact[property.Name]))]),
            hasPolicySubject && (subject is SemanticTextValue or SemanticNumberValue or SemanticBooleanValue) ? SemanticValueRules.CaptureText(subject) : null,
            SemanticBodyIdentity.From(caller),
            tenant,
            occurred);
        return EvaluateAuthorization(authorization, application, new(caller, runsAs is not null) { ReadModels = readModels.IsDefault ? [] : readModels, StateUnavailable = stateUnavailable }, artifact, subject, properties, bodies ?? SemanticPolicyBodyExecution.None, Context, cancellationToken);
    }

    internal static bool AllowsCaller(SemanticPolicyCondition condition, SemanticCaller caller) =>
        AllowsCondition(condition, null, new(caller, false), new Dictionary<string, SemanticValue>(), null, []);

    // Like a missing state read, a missing identifier or user name makes the policy unavailable before Boolean composition.
    // Each is required only by a condition that uses it, and neither stands in for the other.
    static bool AllowsCondition(
        SemanticPolicyCondition condition,
        SemanticApplication? application,
        Principal caller,
        IReadOnlyDictionary<string, SemanticValue> artifact,
        SemanticValue? subject,
        IEnumerable<SemanticProperty> properties) =>
        (!string.IsNullOrEmpty(caller.Caller.Id) || !SemanticModelValidator.UsesCallerIdentity(condition)) &&
        (!string.IsNullOrEmpty(caller.Caller.UserName) || !SemanticModelValidator.UsesCallerUserName(condition)) &&
        EvaluateCondition(condition, application, caller, artifact, subject, properties).IsTrue;

    static bool IsAnonymous(SemanticAuthorization authorization, SemanticApplication application) =>
        authorization is SemanticPolicyReference reference &&
        application.Policies.Any(policy => policy.Name == reference.Name && policy.Condition is SemanticAnonymousCondition);

    static SemanticPolicyDecision EvaluateAuthorization(
        SemanticAuthorization authorization,
        SemanticApplication application,
        Principal caller,
        IReadOnlyDictionary<string, SemanticValue> artifact,
        SemanticValue? subject,
        IEnumerable<SemanticProperty> properties,
        SemanticPolicyBodyExecution bodies,
        Func<SemanticPolicyContext> context,
        CancellationToken cancellationToken)
    {
        if (authorization is SemanticPolicyReference reference)
        {
            var policy = application.Policies.Single(policy => policy.Name == reference.Name);

            // As when it stands alone, an anonymous policy holds without consulting anything it declares.
            if (policy.Condition is SemanticAnonymousCondition) return new(SemanticPolicyOutcome.Allow);
            if (policy.Condition is SemanticOpaquePolicyCondition opaque)
            {
                return bodies.HasProvider
                    ? bodies.Authorize(policy, opaque, context(), cancellationToken)
                    : new(SemanticPolicyOutcome.Unsupported, reference.Name);
            }
            IReadOnlyDictionary<string, IReadOnlyDictionary<SemanticId, SemanticValue>>? state = null;
            if (!policy.Reads.IsDefaultOrEmpty)
            {
                if (caller.StateUnavailable is not null) return new(SemanticPolicyOutcome.Unsupported, policy.Name, $"Policy '{policy.Name}' reads recorded state. {caller.StateUnavailable}", true);
                state = ReadState(policy, reference, caller, artifact);
                if (state is null) return new(SemanticPolicyOutcome.Deny, policy.Name, "No recorded state exists for the policy.");
            }

            return new(AllowsCondition(policy.Condition, application, caller with { State = state }, artifact, subject, properties)
                ? SemanticPolicyOutcome.Allow : SemanticPolicyOutcome.Deny);
        }

        if (authorization is not SemanticLogicalAuthorization logical ||
            logical.Operator is not (SemanticLogicalOperator.And or SemanticLogicalOperator.Or))
        {
            throw new InvalidSemanticContract("Unknown authorization node or operator.");
        }

        var left = EvaluateAuthorization(logical.Left, application, caller, artifact, subject, properties, bodies, context, cancellationToken);

        // Preserve authored order: an opaque left operand cannot be skipped to evaluate the right.
        if ((logical.Operator == SemanticLogicalOperator.And && left.Outcome == SemanticPolicyOutcome.Deny) ||
            (logical.Operator == SemanticLogicalOperator.Or && left.Outcome == SemanticPolicyOutcome.Allow))
        {
            return left;
        }

        // State that cannot be read never decides by itself, but the other branch can: an allow settles 'or' and a deny settles 'and'.
        // An opaque policy that was not evaluated wins over unread state, so that no later branch can decide past it.
        if (left.StateUnavailable)
        {
            var other = EvaluateAuthorization(logical.Right, application, caller, artifact, subject, properties, bodies, context, cancellationToken);
            var settles = logical.Operator == SemanticLogicalOperator.Or ? SemanticPolicyOutcome.Allow : SemanticPolicyOutcome.Deny;
            var opaque = other.Outcome == SemanticPolicyOutcome.Unsupported && !other.StateUnavailable;
            return other.Outcome == settles || opaque ? other : left;
        }

        if (left.Outcome == SemanticPolicyOutcome.Unsupported) return left;

        return EvaluateAuthorization(logical.Right, application, caller, artifact, subject, properties, bodies, context, cancellationToken);
    }

    static SemanticPolicyTruth EvaluateCondition(
        SemanticPolicyCondition condition,
        SemanticApplication? application,
        Principal caller,
        IReadOnlyDictionary<string, SemanticValue> artifact,
        SemanticValue? subject,
        IEnumerable<SemanticProperty> properties) => condition switch
        {
            SemanticAuthenticatedCondition => new(caller.Caller.Authenticated),
            SemanticAnonymousCondition => new(true),
            SemanticNotPolicyCondition not => EvaluateCondition(not.Operand, application, caller, artifact, subject, properties).Not(),
            SemanticRoleCondition role => new(caller.Caller.Roles.Contains(role.Role, StringComparer.Ordinal)),
            SemanticGroupCondition group => new(caller.Caller.Claims.Any(claim => group.Matches(claim.Type, claim.Value))),
            SemanticClaimCondition claim => MatchClaim(claim, application, caller, artifact, subject, properties),
            SemanticStatePolicyCondition state => new(caller.State is not null && SemanticConditionEvaluator.Evaluate(WithCaller(state.Condition, caller.Caller), new Dictionary<SemanticId, SemanticValue>(), null, caller.State)),
            SemanticLogicalPolicyCondition { Operator: SemanticLogicalOperator.And or SemanticLogicalOperator.Or } logical =>
                EvaluateLogicalCondition(logical, application, caller, artifact, subject, properties),
            _ => throw new InvalidSemanticContract("Unknown policy condition node or operator.")
        };

    static SemanticPolicyTruth EvaluateLogicalCondition(
        SemanticLogicalPolicyCondition logical,
        SemanticApplication? application,
        Principal caller,
        IReadOnlyDictionary<string, SemanticValue> artifact,
        SemanticValue? subject,
        IEnumerable<SemanticProperty> properties)
    {
        var left = EvaluateCondition(logical.Left, application, caller, artifact, subject, properties);
        if ((logical.Operator == SemanticLogicalOperator.And && left.IsFalse) ||
            (logical.Operator == SemanticLogicalOperator.Or && left.IsTrue))
        {
            return left;
        }
        var right = EvaluateCondition(logical.Right, application, caller, artifact, subject, properties);

        return logical.Operator == SemanticLogicalOperator.And ? left.And(right) : left.Or(right);
    }

    static SemanticPolicyTruth MatchClaim(SemanticClaimCondition claim, SemanticApplication? application, Principal caller, IReadOnlyDictionary<string, SemanticValue> artifact, SemanticValue? subject, IEnumerable<SemanticProperty> properties)
    {
        // Arc's system subject claims are not part of the portable identity contract. Unknown remains unknown under not.
        if (caller.IsSystem) return SemanticPolicyTruth.Unknown;

        var target = claim.TargetKind switch
        {
            SemanticClaimTargetKind.Literal => claim.Value,
            SemanticClaimTargetKind.Subject => Text(subject),
            SemanticClaimTargetKind.Artifact when claim.Value is not null && application is not null => Text(ArtifactValue(claim.Value, artifact, application, properties)),
            _ => null
        };
        if (target is null) return SemanticPolicyTruth.Unknown;

        return new(caller.Caller.Claims.Any(value =>
            string.Equals(value.Type, claim.Claim, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(value.Value, target, StringComparison.Ordinal)));
    }

    static SemanticValue? ArtifactValue(string path, IReadOnlyDictionary<string, SemanticValue> artifact, SemanticApplication application, IEnumerable<SemanticProperty> properties)
    {
        var parts = path.Split('.');
        if (!artifact.TryGetValue(parts[0], out var value)) return null;
        var type = properties.Single(property => property.Name == parts[0]).Type;
        foreach (var name in parts.Skip(1))
        {
            if (value is not SemanticCompositeValue composite || type.Kind != SemanticTypeReferenceKind.CompositeType) return null;
            var shape = application.Types.Single(declaration => declaration.Id == type.Target);
            var member = shape.Properties.Single(property => property.Name == name);
            value = composite.Properties.SingleOrDefault(property => property.TargetProperty == member.Id)?.Value;
            if (value is null) return null;
            type = member.Type;
        }

        return value;
    }

    static string? Text(SemanticValue? value) => value is SemanticTextValue text ? text.Value : null;

    // A policy read that finds no instance denies: an absent fact never allows.
    static Dictionary<string, IReadOnlyDictionary<SemanticId, SemanticValue>>? ReadState(SemanticPolicy policy, SemanticPolicyReference reference, Principal caller, IReadOnlyDictionary<string, SemanticValue> artifact)
    {
        var state = new Dictionary<string, IReadOnlyDictionary<SemanticId, SemanticValue>>(StringComparer.Ordinal);
        foreach (var read in policy.Reads)
        {
            var source = reference.Mappings.IsDefaultOrEmpty ? read.By : reference.Mappings.FirstOrDefault(mapping => mapping.Input == read.By)?.Property ?? read.By;
            if (!artifact.TryGetValue(source, out var key) || RefusedReadKeys.IsRefused(key)) return null;
            var instance = caller.ReadModels.FirstOrDefault(candidate => candidate.ReadModel == read.ReadModel && SemanticValueRules.AreEqual(candidate.Key, key));
            if (instance is null) return null;
            state[read.Name] = instance.Values.ToDictionary(value => value.TargetProperty, value => value.Value);
        }

        return state;
    }

    // The caller's identifier and user name are resolved to text values before the comparison. AllowsCondition has already denied a caller
    // without the one the condition uses, so absence cannot grant access.
    static SemanticCondition WithCaller(SemanticCondition condition, SemanticCaller caller) => condition switch
    {
        SemanticComparison comparison => comparison with { Left = CallerOperand(comparison.Left, caller), Right = CallerOperand(comparison.Right, caller) },
        SemanticLogicalCondition logical => logical with { Left = WithCaller(logical.Left, caller), Right = WithCaller(logical.Right, caller) },
        _ => condition
    };

    static SemanticConditionOperand CallerOperand(SemanticConditionOperand operand, SemanticCaller caller) => operand switch
    {
        { CallerId: true } => CallerValue(caller.Id),
        { CallerUserName: true } => CallerValue(caller.UserName),
        _ => operand
    };

    static SemanticConditionOperand CallerValue(string? value) => new(default, value is null ? SemanticValue.Null : SemanticValue.Text(value));

    sealed record Principal(SemanticCaller Caller, bool IsSystem)
    {
        public System.Collections.Immutable.ImmutableArray<SemanticReadModelInstance> ReadModels { get; init; } = [];

        // Why no recorded state can be read, or null when ReadModels is the recorded state.
        public string? StateUnavailable { get; init; }

        public IReadOnlyDictionary<string, IReadOnlyDictionary<SemanticId, SemanticValue>>? State { get; init; }
    }
}
