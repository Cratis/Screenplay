// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>An application's declared caller identity details.</summary>
/// <param name="Description">Optional author-provided description.</param>
/// <param name="Details">The details in declaration order.</param>
public sealed record SemanticIdentity(string? Description, ImmutableArray<SemanticIdentityDetail> Details);

/// <summary>A typed entry in the caller's identity.</summary>
/// <param name="Name">The name authors use to read the detail.</param>
/// <param name="Type">The type and optionality of the value.</param>
/// <param name="Source">The sole source of the value.</param>
public sealed record SemanticIdentityDetail(string Name, SemanticTypeReference Type, SemanticIdentitySource Source);

/// <summary>The source a host uses to resolve one identity detail.</summary>
public abstract record SemanticIdentitySource;

/// <summary>A claim supplied by the caller's verified identity.</summary>
/// <param name="Claim">The name of the claim.</param>
public sealed record SemanticClaimIdentitySource(string Claim) : SemanticIdentitySource;

/// <summary>A keyed read run as the caller against pre-command state.</summary>
/// <param name="Query">The executable query's identity.</param>
/// <param name="By">The literal or token-derived key.</param>
public sealed record SemanticQueryIdentitySource(SemanticId Query, SemanticContextOperand By) : SemanticIdentitySource;

/// <summary>Code a host requires to supply a caller's detail.</summary>
/// <param name="RequirementId">The identity of the application-owned requirement.</param>
public sealed record SemanticCodeIdentitySource(string RequirementId) : SemanticIdentitySource;
