// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>Resolves the named persona or policy in an approval declaration.</summary>
internal static class PersonaOrPolicyReference
{
    internal static (PersonaSyntax? Persona, PolicySyntax? Policy) Resolve(ApplicationSyntax application, string name) =>
        ((application.Personas ?? []).FirstOrDefault(persona => persona.Name == name), application.Policies.FirstOrDefault(policy => policy.Name == name));
}
