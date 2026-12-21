// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Defines semantic artifact kinds used as identity domain separators.
/// </summary>
public enum SemanticKind
{
    /// <summary>
    /// An unknown kind. Unknown values are never admitted.
    /// </summary>
    Unknown = -1,

    /// <summary>
    /// An application.
    /// </summary>
    Application = 0,

    /// <summary>
    /// A module.
    /// </summary>
    Module = 1,

    /// <summary>
    /// A feature.
    /// </summary>
    Feature = 2,

    /// <summary>
    /// A slice.
    /// </summary>
    Slice = 3,

    /// <summary>
    /// A concept.
    /// </summary>
    Concept = 4,

    /// <summary>
    /// A composite type.
    /// </summary>
    CompositeType = 5,

    /// <summary>
    /// A property.
    /// </summary>
    Property = 6,

    /// <summary>
    /// A command.
    /// </summary>
    Command = 7,

    /// <summary>
    /// An event contract.
    /// </summary>
    EventContract = 8,

    /// <summary>
    /// A read model.
    /// </summary>
    ReadModel = 9,

    /// <summary>
    /// A projection.
    /// </summary>
    Projection = 10,

    /// <summary>
    /// A query.
    /// </summary>
    Query = 11,

    /// <summary>
    /// A specification.
    /// </summary>
    Specification = 12,

    /// <summary>
    /// A keyed-query argument.
    /// </summary>
    QueryArgument = 13,

    /// <summary>
    /// An application trigger.
    /// </summary>
    Trigger = 14,

    /// <summary>
    /// A reaction.
    /// </summary>
    Reaction = 15,

    /// <summary>
    /// A capture.
    /// </summary>
    Capture = 16,

    /// <summary>
    /// An application event source.
    /// </summary>
    EventSource = 17,

    /// <summary>
    /// An event stream owned by a source.
    /// </summary>
    EventStream = 18,

    /// <summary>
    /// A screen in a slice.
    /// </summary>
    Screen = 19,

    /// <summary>
    /// An application system.
    /// </summary>
    System = 20,

    /// <summary>
    /// An application workflow.
    /// </summary>
    Workflow = 21,

    /// <summary>
    /// A node in an application workflow.
    /// </summary>
    WorkflowNode = 22
}

/// <summary>
/// Defines the role of a part in a <see cref="SemanticAddress"/>.
/// </summary>
public enum SemanticAddressPartKind
{
    /// <summary>
    /// An unknown part. Unknown values are never admitted.
    /// </summary>
    Unknown = -1,

    /// <summary>
    /// An application identity.
    /// </summary>
    Application = 0,

    /// <summary>
    /// A module name.
    /// </summary>
    Module = 1,

    /// <summary>
    /// A feature name.
    /// </summary>
    Feature = 2,

    /// <summary>
    /// A slice name.
    /// </summary>
    Slice = 3,

    /// <summary>
    /// A declaration name.
    /// </summary>
    Declaration = 4,

    /// <summary>
    /// A member name.
    /// </summary>
    Member = 5,

    /// <summary>
    /// A stable explicit discriminator used outside semantic addresses.
    /// </summary>
    Discriminator = 6,

    /// <summary>
    /// The semantic kind of a member's owner.
    /// </summary>
    OwnerKind = 7,

    /// <summary>An event-contract generation, scoped to one property owner.</summary>
    Generation = 8
}

/// <summary>
/// Represents one typed, Unicode-normalized component of a semantic address.
/// </summary>
/// <param name="Kind">The role of the component.</param>
/// <param name="Key">The Unicode NFC key.</param>
public readonly record struct SemanticAddressPart(SemanticAddressPartKind Kind, string Key)
{
    /// <summary>
    /// Creates a validated address part.
    /// </summary>
    /// <param name="kind">The role of the component.</param>
    /// <param name="key">The key to normalize to Unicode NFC.</param>
    /// <returns>The validated part.</returns>
    /// <exception cref="InvalidSemanticContract">The kind or key is invalid.</exception>
    public static SemanticAddressPart Create(SemanticAddressPartKind kind, string key)
    {
        if (!Enum.IsDefined(kind) || kind == SemanticAddressPartKind.Unknown)
        {
            throw new InvalidSemanticContract($"Semantic address part kind '{(int)kind}' is unknown.");
        }

        return new(kind, SemanticDocumentText.NormalizeRequiredUnicode(key, "semantic address component key"));
    }
}

/// <summary>
/// Represents a legal, structured, location-independent address of a semantic artifact.
/// </summary>
public sealed class SemanticAddress : IEquatable<SemanticAddress>
{
    SemanticAddress(SemanticKind kind, ImmutableArray<SemanticAddressPart> parts)
    {
        Kind = kind;
        Parts = parts;
    }

    /// <summary>
    /// Gets the artifact kind.
    /// </summary>
    public SemanticKind Kind { get; }

    /// <summary>
    /// Gets the typed address parts in parent-to-child order.
    /// </summary>
    public ImmutableArray<SemanticAddressPart> Parts { get; }

    /// <summary>
    /// Gets the declaration or member name represented by the address.
    /// </summary>
    public string Name => Parts[^1].Key;

    /// <summary>
    /// Gets the application identity represented by the address.
    /// </summary>
    public ApplicationIdentity Application => ApplicationIdentity.Parse(Parts[0].Key);

    /// <summary>
    /// Gets the member owner's semantic kind, or <see cref="SemanticKind.Unknown"/> for a non-member address.
    /// </summary>
    public SemanticKind OwnerKind => Kind is SemanticKind.Property or SemanticKind.QueryArgument or SemanticKind.EventStream ? ParseOwnerKind(Parts[^2]) : SemanticKind.Unknown;

    /// <summary>
    /// Creates an application address.
    /// </summary>
    /// <param name="application">The application identity.</param>
    /// <returns>The application address.</returns>
    public static SemanticAddress ForApplication(ApplicationIdentity application) =>
        Build(SemanticKind.Application, [ApplicationPart(application)]);

    /// <summary>
    /// Creates a module address.
    /// </summary>
    /// <param name="application">The application identity.</param>
    /// <param name="module">The module name.</param>
    /// <returns>The module address.</returns>
    public static SemanticAddress ForModule(ApplicationIdentity application, string module) =>
        Build(SemanticKind.Module, [ApplicationPart(application), Part(SemanticAddressPartKind.Module, module)]);

    /// <summary>
    /// Creates a feature address.
    /// </summary>
    /// <param name="application">The application identity.</param>
    /// <param name="module">The module name.</param>
    /// <param name="feature">The feature name.</param>
    /// <returns>The feature address.</returns>
    public static SemanticAddress ForFeature(ApplicationIdentity application, string module, string feature) =>
        ForFeature(application, module, [feature]);

    /// <summary>
    /// Creates a nested feature address.
    /// </summary>
    /// <param name="application">The application identity.</param>
    /// <param name="module">The module name.</param>
    /// <param name="featurePath">The non-empty feature path.</param>
    /// <returns>The feature address.</returns>
    public static SemanticAddress ForFeature(ApplicationIdentity application, string module, ImmutableArray<string> featurePath) =>
        BuildHierarchy(SemanticKind.Feature, application, module, featurePath, null);

    /// <summary>
    /// Creates a slice address.
    /// </summary>
    /// <param name="application">The application identity.</param>
    /// <param name="module">The module name.</param>
    /// <param name="feature">The feature name.</param>
    /// <param name="slice">The slice name.</param>
    /// <returns>The slice address.</returns>
    public static SemanticAddress ForSlice(ApplicationIdentity application, string module, string feature, string slice) =>
        ForSlice(application, module, [feature], slice);

    /// <summary>
    /// Creates a slice address below a nested feature path.
    /// </summary>
    /// <param name="application">The application identity.</param>
    /// <param name="module">The module name.</param>
    /// <param name="featurePath">The non-empty feature path.</param>
    /// <param name="slice">The slice name.</param>
    /// <returns>The slice address.</returns>
    public static SemanticAddress ForSlice(ApplicationIdentity application, string module, ImmutableArray<string> featurePath, string slice) =>
        BuildHierarchy(SemanticKind.Slice, application, module, featurePath, slice);

    /// <summary>
    /// Creates an application concept address.
    /// </summary>
    /// <param name="application">The application identity.</param>
    /// <param name="name">The concept name.</param>
    /// <returns>The concept address.</returns>
    public static SemanticAddress ForConcept(ApplicationIdentity application, string name) =>
        BuildApplicationDeclaration(SemanticKind.Concept, application, name);

    /// <summary>
    /// Creates an application composite-type address.
    /// </summary>
    /// <param name="application">The application identity.</param>
    /// <param name="name">The type name.</param>
    /// <returns>The composite-type address.</returns>
    public static SemanticAddress ForCompositeType(ApplicationIdentity application, string name) =>
        BuildApplicationDeclaration(SemanticKind.CompositeType, application, name);

    /// <summary>
    /// Creates an application event-source address.
    /// </summary>
    /// <param name="application">The application identity.</param>
    /// <param name="name">The source name.</param>
    /// <returns>The event-source address.</returns>
    public static SemanticAddress ForEventSource(ApplicationIdentity application, string name) =>
        BuildApplicationDeclaration(SemanticKind.EventSource, application, name);

    /// <summary>
    /// Creates a stream address owned by an event source.
    /// </summary>
    /// <param name="source">The owning event-source address.</param>
    /// <param name="name">The stream name.</param>
    /// <returns>The event-stream address.</returns>
    /// <exception cref="InvalidSemanticContract">The owner is not an event source.</exception>
    public static SemanticAddress ForEventStream(SemanticAddress source, string name)
    {
        if (source is null || source.Kind != SemanticKind.EventSource)
        {
            throw new InvalidSemanticContract("An event-stream address requires an event-source owner.");
        }

        return Build(SemanticKind.EventStream, [.. source.Parts, OwnerKindPart(source.Kind), Part(SemanticAddressPartKind.Member, name)]);
    }

    /// <summary>
    /// Creates a command address in a slice.
    /// </summary>
    /// <param name="slice">The owning slice address.</param>
    /// <param name="name">The command name.</param>
    /// <returns>The command address.</returns>
    public static SemanticAddress ForCommand(SemanticAddress slice, string name) => BuildSliceDeclaration(SemanticKind.Command, slice, name);

    /// <summary>
    /// Creates an event-contract address in a slice.
    /// </summary>
    /// <param name="slice">The owning slice address.</param>
    /// <param name="name">The exact event name.</param>
    /// <returns>The event-contract address.</returns>
    public static SemanticAddress ForEventContract(SemanticAddress slice, string name) => BuildSliceDeclaration(SemanticKind.EventContract, slice, name);

    /// <summary>
    /// Creates a read-model address in a slice.
    /// </summary>
    /// <param name="slice">The owning slice address.</param>
    /// <param name="name">The read-model name.</param>
    /// <returns>The read-model address.</returns>
    public static SemanticAddress ForReadModel(SemanticAddress slice, string name) => BuildSliceDeclaration(SemanticKind.ReadModel, slice, name);

    /// <summary>
    /// Creates a projection address in a slice.
    /// </summary>
    /// <param name="slice">The owning slice address.</param>
    /// <param name="name">The projection name.</param>
    /// <returns>The projection address.</returns>
    public static SemanticAddress ForProjection(SemanticAddress slice, string name) => BuildSliceDeclaration(SemanticKind.Projection, slice, name);

    /// <summary>
    /// Creates a query address in a slice.
    /// </summary>
    /// <param name="slice">The owning slice address.</param>
    /// <param name="name">The query name.</param>
    /// <returns>The query address.</returns>
    public static SemanticAddress ForQuery(SemanticAddress slice, string name) => BuildSliceDeclaration(SemanticKind.Query, slice, name);

    /// <summary>
    /// Creates a query-argument address below a query.
    /// </summary>
    /// <param name="query">The owning query address.</param>
    /// <param name="name">The argument name.</param>
    /// <returns>The query-argument address.</returns>
    /// <exception cref="InvalidSemanticContract"></exception>
    public static SemanticAddress ForQueryArgument(SemanticAddress query, string name)
    {
        if (query is null || query.Kind != SemanticKind.Query)
        {
            throw new InvalidSemanticContract("A query-argument address requires a query owner.");
        }

        return Build(SemanticKind.QueryArgument, [.. query.Parts, OwnerKindPart(query.Kind), Part(SemanticAddressPartKind.Member, name)]);
    }

    /// <summary>
    /// Creates a specification address in a slice.
    /// </summary>
    /// <param name="slice">The owning slice address.</param>
    /// <param name="name">The specification name.</param>
    /// <returns>The specification address.</returns>
    public static SemanticAddress ForSpecification(SemanticAddress slice, string name) => BuildSliceDeclaration(SemanticKind.Specification, slice, name);

    /// <summary>
    /// Creates an application trigger address.
    /// </summary>
    /// <param name="application">The application identity.</param>
    /// <param name="name">The trigger name.</param>
    /// <returns>The trigger address.</returns>
    public static SemanticAddress ForTrigger(ApplicationIdentity application, string name) =>
        BuildApplicationDeclaration(SemanticKind.Trigger, application, name);

    /// <summary>
    /// Creates an application system address.
    /// </summary>
    /// <param name="application">The application identity.</param>
    /// <param name="name">The system name.</param>
    /// <returns>The system address.</returns>
    public static SemanticAddress ForSystem(ApplicationIdentity application, string name) =>
        BuildApplicationDeclaration(SemanticKind.System, application, name);

    /// <summary>
    /// Creates an application workflow address.
    /// </summary>
    /// <param name="application">The application identity.</param>
    /// <param name="name">The workflow name.</param>
    /// <returns>The workflow address.</returns>
    public static SemanticAddress ForWorkflow(ApplicationIdentity application, string name) =>
        BuildApplicationDeclaration(SemanticKind.Workflow, application, name);

    /// <summary>
    /// Creates a node address in an application workflow.
    /// </summary>
    /// <param name="application">The application identity.</param>
    /// <param name="workflow">The owning workflow name.</param>
    /// <param name="node">The node name.</param>
    /// <returns>The workflow node address.</returns>
    public static SemanticAddress ForWorkflowNode(ApplicationIdentity application, string workflow, string node) =>
        Build(SemanticKind.WorkflowNode, [ApplicationPart(application), Part(SemanticAddressPartKind.Declaration, workflow), Part(SemanticAddressPartKind.Member, node)]);

    /// <summary>
    /// Creates a reaction address in a slice.
    /// </summary>
    /// <param name="slice">The owning slice address.</param>
    /// <param name="name">The reaction name.</param>
    /// <returns>The reaction address.</returns>
    public static SemanticAddress ForReaction(SemanticAddress slice, string name) => BuildSliceDeclaration(SemanticKind.Reaction, slice, name);

    /// <summary>
    /// Creates a capture address in a slice.
    /// </summary>
    /// <param name="slice">The owning slice address.</param>
    /// <param name="name">The capture name.</param>
    /// <returns>The capture address.</returns>
    public static SemanticAddress ForCapture(SemanticAddress slice, string name) => BuildSliceDeclaration(SemanticKind.Capture, slice, name);

    /// <summary>
    /// Creates a screen address in a slice.
    /// </summary>
    /// <param name="slice">The owning slice address.</param>
    /// <param name="name">The screen name.</param>
    /// <returns>The screen address.</returns>
    public static SemanticAddress ForScreen(SemanticAddress slice, string name) => BuildSliceDeclaration(SemanticKind.Screen, slice, name);

    /// <summary>
    /// Creates the address of a screen declared free of any slice. The declaration key is qualified by the module and feature
    /// the screen is declared in, so screens of the same name in different scopes keep different identities.
    /// </summary>
    /// <param name="application">The application identity.</param>
    /// <param name="scope">The module and feature names the screen is declared in; empty for a screen at the top level.</param>
    /// <param name="name">The screen name.</param>
    /// <returns>The screen address.</returns>
    public static SemanticAddress ForFreeScreen(ApplicationIdentity application, IEnumerable<string> scope, string name) =>
        Build(SemanticKind.Screen, [ApplicationPart(application), Part(SemanticAddressPartKind.Declaration, string.Join('.', scope.Append(name)))]);

    /// <summary>
    /// Creates a property address below a legal property owner.
    /// </summary>
    /// <param name="owner">A composite-type, trigger, command, event-contract, or read-model address.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The property address.</returns>
    /// <exception cref="InvalidSemanticContract"></exception>
    public static SemanticAddress ForProperty(SemanticAddress owner, string name)
    {
        if (owner is null || owner.Kind is not (SemanticKind.CompositeType or SemanticKind.Trigger or SemanticKind.Command or SemanticKind.EventContract or SemanticKind.ReadModel))
        {
            throw new InvalidSemanticContract("A property address requires a composite-type, trigger, command, event-contract, or read-model owner.");
        }

        return Build(SemanticKind.Property, [.. owner.Parts, OwnerKindPart(owner.Kind), Part(SemanticAddressPartKind.Member, name)]);
    }

    /// <summary>Creates a revision-scoped property address for a multi-generation event.</summary>
    /// <param name="owner"></param>
    /// <param name="revision"></param>
    /// <param name="name"></param>
    /// <exception cref="InvalidSemanticContract"></exception>
    public static SemanticAddress ForEventProperty(SemanticAddress owner, EventContractRevision revision, string name)
    {
        if (owner is null || owner.Kind != SemanticKind.EventContract || !revision.IsValid || revision.Value == uint.MaxValue)
        {
            throw new InvalidSemanticContract("A revision-scoped property requires an event owner and valid revision.");
        }

        return Build(SemanticKind.Property, [.. owner.Parts, Part(SemanticAddressPartKind.Generation, revision.Value.ToString(CultureInfo.InvariantCulture)), OwnerKindPart(owner.Kind), Part(SemanticAddressPartKind.Member, name)]);
    }

    /// <inheritdoc/>
    public bool Equals(SemanticAddress? other) => other is not null && Kind == other.Kind && Parts.SequenceEqual(other.Parts);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SemanticAddress other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(Kind);
        foreach (var part in Parts)
        {
            hash.Add(part.Kind);
            hash.Add(part.Key, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }

    internal static SemanticAddress FromCanonical(SemanticKind kind, ImmutableArray<SemanticAddressPart> parts) => Build(kind, parts);

    internal static string ProjectionVariantName(string projection, string variant) => $"{projection.Length}:{projection}:{variant}";

    static SemanticAddress BuildApplicationDeclaration(SemanticKind kind, ApplicationIdentity application, string name) =>
        Build(kind, [ApplicationPart(application), Part(SemanticAddressPartKind.Declaration, name)]);

    static SemanticAddress BuildSliceDeclaration(SemanticKind kind, SemanticAddress slice, string name)
    {
        if (slice is null || slice.Kind != SemanticKind.Slice)
        {
            throw new InvalidSemanticContract($"A {kind} address requires a slice address.");
        }

        return Build(kind, [.. slice.Parts, Part(SemanticAddressPartKind.Declaration, name)]);
    }

    static SemanticAddress BuildHierarchy(
        SemanticKind kind,
        ApplicationIdentity application,
        string module,
        ImmutableArray<string> featurePath,
        string? slice)
    {
        if (featurePath.IsDefaultOrEmpty)
        {
            throw new InvalidSemanticContract("A feature path cannot be default or empty.");
        }

        var parts = ImmutableArray.CreateBuilder<SemanticAddressPart>();
        parts.Add(ApplicationPart(application));
        parts.Add(Part(SemanticAddressPartKind.Module, module));
        parts.AddRange(featurePath.Select(_ => Part(SemanticAddressPartKind.Feature, _)));
        if (slice is not null)
        {
            parts.Add(Part(SemanticAddressPartKind.Slice, slice));
        }

        return Build(kind, parts.ToImmutable());
    }

    static SemanticAddress Build(SemanticKind kind, ImmutableArray<SemanticAddressPart> parts)
    {
        if (!Enum.IsDefined(kind) || kind == SemanticKind.Unknown || parts.IsDefaultOrEmpty)
        {
            throw new InvalidSemanticContract("A semantic address kind and parts must be known and non-empty.");
        }

        var normalized = parts.Select(_ => SemanticAddressPart.Create(_.Kind, _.Key)).ToImmutableArray();
        ValidateShape(kind, normalized);
        return new(kind, normalized);
    }

    static void ValidateShape(SemanticKind kind, ImmutableArray<SemanticAddressPart> parts)
    {
        if (!ApplicationIdentity.TryParse(parts[0].Key, out _) || parts[0].Kind != SemanticAddressPartKind.Application)
        {
            throw new InvalidSemanticContract("A semantic address must start with a canonical application identity.");
        }

        var legal = kind switch
        {
            SemanticKind.Application => Matches(parts, SemanticAddressPartKind.Application),
            SemanticKind.Module => Matches(parts, SemanticAddressPartKind.Application, SemanticAddressPartKind.Module),
            SemanticKind.Feature => IsFeature(parts),
            SemanticKind.Slice => IsSlice(parts),
            SemanticKind.Concept or SemanticKind.CompositeType or SemanticKind.Trigger or SemanticKind.EventSource or SemanticKind.System or SemanticKind.Workflow =>
                Matches(parts, SemanticAddressPartKind.Application, SemanticAddressPartKind.Declaration),
            SemanticKind.Command or SemanticKind.EventContract or SemanticKind.ReadModel or SemanticKind.Projection or SemanticKind.Query or SemanticKind.Specification or
                SemanticKind.Reaction or SemanticKind.Capture => IsSliceDeclaration(parts),
            SemanticKind.Screen => IsSliceDeclaration(parts) || Matches(parts, SemanticAddressPartKind.Application, SemanticAddressPartKind.Declaration),
            SemanticKind.Property => IsProperty(parts),
            SemanticKind.QueryArgument => IsQueryArgument(parts),
            SemanticKind.EventStream or SemanticKind.WorkflowNode => IsApplicationDeclarationMember(kind, parts),
            _ => false
        };
        if (!legal)
        {
            throw new InvalidSemanticContract($"Semantic kind '{kind}' cannot use the supplied address-part shape.");
        }
    }

    static bool IsApplicationDeclarationMember(SemanticKind kind, ImmutableArray<SemanticAddressPart> parts) => kind == SemanticKind.WorkflowNode
        ? Matches(parts, SemanticAddressPartKind.Application, SemanticAddressPartKind.Declaration, SemanticAddressPartKind.Member)
        : Matches(parts, SemanticAddressPartKind.Application, SemanticAddressPartKind.Declaration, SemanticAddressPartKind.OwnerKind, SemanticAddressPartKind.Member) &&
            TryParseOwnerKind(parts[^2], out var ownerKind) && ownerKind == SemanticKind.EventSource;

    static bool IsFeature(ImmutableArray<SemanticAddressPart> parts) =>
        parts.Length >= 3 && parts[1].Kind == SemanticAddressPartKind.Module && parts[2..].All(_ => _.Kind == SemanticAddressPartKind.Feature);

    static bool IsSlice(ImmutableArray<SemanticAddressPart> parts) =>
        parts.Length >= 4 && parts[1].Kind == SemanticAddressPartKind.Module &&
        parts[^1].Kind == SemanticAddressPartKind.Slice && parts[2..^1].All(_ => _.Kind == SemanticAddressPartKind.Feature);

    static bool IsSliceDeclaration(ImmutableArray<SemanticAddressPart> parts) =>
        parts.Length >= 5 && parts[^1].Kind == SemanticAddressPartKind.Declaration && IsSlice(parts[..^1]);

    static bool IsQueryArgument(ImmutableArray<SemanticAddressPart> parts) =>
        parts.Length >= 7 && parts[^1].Kind == SemanticAddressPartKind.Member &&
        TryParseOwnerKind(parts[^2], out var ownerKind) && ownerKind == SemanticKind.Query && IsSliceDeclaration(parts[..^2]);

    static bool IsProperty(ImmutableArray<SemanticAddressPart> parts)
    {
        if (parts.Length < 4 || parts[^1].Kind != SemanticAddressPartKind.Member || !TryParseOwnerKind(parts[^2], out var ownerKind))
        {
            return false;
        }

        var ownerParts = parts[..^2];
        if (ownerKind == SemanticKind.EventContract && ownerParts.Length > 0 && ownerParts[^1].Kind == SemanticAddressPartKind.Generation)
        {
            if (!uint.TryParse(ownerParts[^1].Key, NumberStyles.None, CultureInfo.InvariantCulture, out var generation) ||
                generation is 0 or uint.MaxValue || generation.ToString(CultureInfo.InvariantCulture) != ownerParts[^1].Key)
            {
                return false;
            }

            ownerParts = ownerParts[..^1];
        }

        return ownerKind switch
        {
            SemanticKind.CompositeType or SemanticKind.Trigger => Matches(ownerParts, SemanticAddressPartKind.Application, SemanticAddressPartKind.Declaration),
            SemanticKind.Command or SemanticKind.EventContract or SemanticKind.ReadModel => IsSliceDeclaration(ownerParts),
            _ => false
        };
    }

    static bool Matches(ImmutableArray<SemanticAddressPart> parts, params SemanticAddressPartKind[] kinds) =>
        parts.Length == kinds.Length && parts.Select(_ => _.Kind).SequenceEqual(kinds);

    static SemanticAddressPart ApplicationPart(ApplicationIdentity application)
    {
        if (!application.IsSet)
        {
            throw new InvalidSemanticContract("A semantic address requires an application identity.");
        }

        return Part(SemanticAddressPartKind.Application, application.ToString());
    }

    static SemanticAddressPart OwnerKindPart(SemanticKind ownerKind) =>
        Part(SemanticAddressPartKind.OwnerKind, ((int)ownerKind).ToString(CultureInfo.InvariantCulture));

    static SemanticKind ParseOwnerKind(SemanticAddressPart part)
    {
        if (!TryParseOwnerKind(part, out var ownerKind))
        {
            throw new InvalidSemanticContract("A property address contains an invalid owner kind.");
        }

        return ownerKind;
    }

    static bool TryParseOwnerKind(SemanticAddressPart part, out SemanticKind ownerKind)
    {
        ownerKind = SemanticKind.Unknown;
        if (part.Kind != SemanticAddressPartKind.OwnerKind ||
            !int.TryParse(part.Key, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ||
            value.ToString(CultureInfo.InvariantCulture) != part.Key ||
            !Enum.IsDefined(typeof(SemanticKind), value))
        {
            return false;
        }

        ownerKind = (SemanticKind)value;
        return ownerKind is SemanticKind.CompositeType or SemanticKind.Trigger or SemanticKind.Command or SemanticKind.EventContract or SemanticKind.ReadModel or SemanticKind.Query or SemanticKind.EventSource;
    }

    static SemanticAddressPart Part(SemanticAddressPartKind kind, string key) => SemanticAddressPart.Create(kind, key);
}
