// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Scaffolding;

/// <summary>
/// The exception that is thrown when the current model does not compile and cannot receive scaffolded declarations.
/// </summary>
/// <param name="message">The refusal message and compilation errors.</param>
public sealed class RecordScaffoldRefused(string message) : Exception(message);
