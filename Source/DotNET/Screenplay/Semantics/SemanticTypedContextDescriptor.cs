// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>Closed type-kind vocabulary for typed contexts.</summary>
public static class SemanticContextTypeKinds
{
    public const string Runtime = "runtime";
    public const string Shape = "shape";
    public const string Model = "model";
}

/// <summary>Closed source-kind vocabulary for typed contexts.</summary>
public static class SemanticContextSourceKinds
{
    public const string ContextContract = "context-contract";
    public const string Derived = "derived";
    public const string Command = "command";
    public const string ReadModel = "read-model";
    public const string CurrentEvent = "current-event";
    public const string EventSourceId = "event-source-id";
    public const string ModelProperty = "model-property";
    public const string ConceptValue = "concept-value";
    public const string ValidatedProperty = "validated-property";
    public const string ValidatedArtifact = "validated-artifact";
    public const string AuthorizedOperation = "authorized-operation";
    public const string CommandIdentifier = "command-identifier";
    public const string QueryKey = "query-key";

    /// <summary>A time-zone member the application declares in its <c>context</c> block (decision 0132); its path names the member.</summary>
    public const string ApplicationContext = "application-context";
    public const string Unavailable = "unavailable";

    /// <summary>A value a <c>provide</c> adds to the context for everything beneath the level that declares it (ESM v53); its path names the provided value.</summary>
    public const string Provided = "provided";

    /// <summary>The name of the state machine whose entry body runs.</summary>
    public const string StateMachine = "state-machine";

    /// <summary>The name of the state entered by the fact.</summary>
    public const string MachineState = "machine-state";

    /// <summary>The event payload of the fact that enters the state.</summary>
    public const string EnteringFact = "entering-fact";

    /// <summary>The workflow a compute body belongs to (contract revision 6).</summary>
    public const string Workflow = "workflow";

    /// <summary>The compute node a body belongs to (contract revision 6).</summary>
    public const string WorkflowNode = "workflow-node";

    /// <summary>The event that triggers the workflow run (contract revision 6).</summary>
    public const string TriggerFact = "trigger-fact";

    /// <summary>A value another workflow node returned (contract revision 6).</summary>
    public const string NodeResult = "node-result";
}

/// <summary>Portable tokens for non-model values supplied by the runtime.</summary>
public static class SemanticContextRuntimeTokens
{
    public const string Text = "Text";
    public const string WholeNumber = "WholeNumber";
    public const string Boolean = "Boolean";
    public const string DateTime = "DateTime";
    public const string TenantId = "TenantId";
    public const string Identity = "Identity";
    public const string CausedBy = "CausedBy";
    public const string Causation = "Causation";

    /// <summary>An IANA time zone id supplied by the host; present only for commands whose calendar reads <c>$context.timeZone</c>.</summary>
    public const string TimeZone = "TimeZone";
}

/// <summary>A portable type in a code context: either a model type, a shaped declaration, or a named runtime contract.</summary>
/// <param name="Kind"></param>
/// <param name="ModelType"></param>
/// <param name="Shape"></param>
/// <param name="RuntimeToken"></param>
public sealed record SemanticContextType(string Kind, SemanticTypeReference? ModelType, SemanticId? Shape, string? RuntimeToken)
{
    /// <summary>The declared properties of a shaped payload, in model order. Optional members stay distinct from a nullable payload.</summary>
    public ImmutableArray<SemanticContextProperty> Properties { get; init; } = [];
}

/// <summary>A model-declared property on a shaped payload.</summary>
/// <param name="Name"></param>
/// <param name="Id"></param>
/// <param name="Type"></param>
public sealed record SemanticContextProperty(string Name, SemanticId Id, SemanticTypeReference Type);

/// <summary>Where a context member obtains its value. Runtime and derived values do not masquerade as model properties.</summary>
/// <param name="Kind"></param>
/// <param name="SemanticId"></param>
/// <param name="Path"></param>
public sealed record SemanticContextSource(string Kind, SemanticId? SemanticId, string Path)
{
    /// <summary>A literal supplied by the declaration, never interpreted as a source path.</summary>
    public string? ConstantValue { get; init; }

    /// <summary>The current revision of an event contract, when this source is an event payload.</summary>
    public EventContractRevision? EventRevision { get; init; }
}

/// <summary>One data or derived property of a context (not an accessor method).</summary>
/// <param name="Name"></param>
/// <param name="Type"></param>
/// <param name="IsNullable"></param>
/// <param name="IsDerived"></param>
/// <param name="Source"></param>
public sealed record SemanticTypedContextMember(string Name, SemanticContextType Type, bool IsNullable, bool IsDerived, SemanticContextSource Source);

/// <summary>A wrapper-ready context for one requirement and, for policies, one authorized operation.</summary>
/// <param name="RequirementId"></param>
/// <param name="Role"></param>
/// <param name="ContextVersion"></param>
/// <param name="OperationId"></param>
/// <param name="Members"></param>
public sealed record SemanticTypedContextDescriptor(
    string RequirementId,
    SemanticImplementationRole Role,
    uint ContextVersion,
    SemanticId? OperationId,
    ImmutableArray<SemanticTypedContextMember> Members)
{
    /// <summary>Independent version of this sidecar contract; not an ESM schema or attachment revision.</summary>
    public const uint ContractRevision = 1;

    /// <summary>The sidecar contract revision written when any descriptor carries the <c>TimeZone</c> runtime token; otherwise <see cref="ContractRevision"/> and its bytes are unchanged.</summary>
    public const uint TimeZoneContractRevision = 2;

    /// <summary>The sidecar contract revision written when any descriptor reads a declared application context member (decision 0132); it adds the <c>application-context</c> source kind and the top-level <c>contextMembers</c> registry.</summary>
    public const uint ContextMembersContractRevision = 3;

    /// <summary>Gets the revision that adds the <c>provided</c> source kind for a value a <c>provide</c> adds to the context (ESM v53).</summary>
    public const uint ProvidedContractRevision = 4;

    /// <summary>Gets the revision written when a <c>StateEntryBody</c> descriptor is present (decision 0191).</summary>
    public const uint StateEntryContractRevision = 5;

    /// <summary>Gets the revision written when a <c>WorkflowCompute</c> descriptor is present (decision 0159, section 6).</summary>
    public const uint WorkflowComputeContractRevision = 6;

    /// <summary>Gets the result-v2 handler contract; null for other contexts.</summary>
    public SemanticHandlerResultDescriptor? Result { get; init; }

    /// <summary>Gets the compute-body result contract; null for other contexts.</summary>
    public SemanticComputeResultDescriptor? Compute { get; init; }

    /// <summary>Revision of the ESM produced in the same compilation; null for failed compilations such as unbound handlers.</summary>
    public SemanticRevision? ModelRevision { get; internal init; }

    /// <summary>Whether a provider can render this descriptor without an unresolved model or missing type definition.</summary>
    public bool IsWrapperReady => ModelRevision is not null && HasResolvedTypes;

    /// <summary>Transitive definitions for every referenced concept and composite type, in depth-first discovery order.</summary>
    public ImmutableArray<SemanticContextTypeDefinition> Types { get; init; } = [];

    /// <summary>Whether all referenced model type definitions were resolved during derivation.</summary>
    internal bool HasResolvedTypes { get; init; }
}

/// <summary>A self-contained definition for a referenced model type.</summary>
/// <param name="Id"></param>
/// <param name="Name"></param>
/// <param name="Kind"></param>
/// <param name="Primitive"></param>
/// <param name="Properties"></param>
public sealed record SemanticContextTypeDefinition(SemanticId Id, string Name, SemanticTypeReferenceKind Kind, SemanticPrimitiveType Primitive, ImmutableArray<SemanticContextProperty> Properties);

/// <summary>One value a compute node declares with <c>returns</c>.</summary>
/// <param name="Name">The declared field name.</param>
/// <param name="Type">The field type.</param>
public sealed record SemanticComputeReturn(string Name, SemanticContextType Type);

/// <summary>The result contract of a workflow compute body: the outlets it may choose and the values it must return.</summary>
/// <param name="ResultVersion">The result contract version.</param>
/// <param name="Outlets">The declared outlets; a single <c>next</c> may be omitted by the body.</param>
/// <param name="Returns">The declared returned fields, all required.</param>
public sealed record SemanticComputeResultDescriptor(uint ResultVersion, ImmutableArray<string> Outlets, ImmutableArray<SemanticComputeReturn> Returns);
