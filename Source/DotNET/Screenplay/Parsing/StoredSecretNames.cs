// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Holds the rules for the name of a stored secret and for the retired <c>{env:NAME}</c> request value.
/// </summary>
/// <remarks>
/// A stored secret is registered with Chronicle by the client and can never be read back. The model only names it; the name
/// may hold <c>{key}</c> once, which stands for the key of the instance being written, so one declaration names a secret per
/// instance. The compiler cannot know which secrets are registered; <c>EnvironmentRequirements</c> lists the names so an
/// operator can provision them.
/// </remarks>
internal static partial class StoredSecretNames
{
    /// <summary>
    /// The placeholder a per-instance secret name holds.
    /// </summary>
    internal const string KeyPlaceholder = "{key}";

    /// <summary>
    /// The outcome of checking a name.
    /// </summary>
    internal enum Problem
    {
        None,
        Empty,
        InvalidCharacters,
        RetiredEnvironmentValue,
        Placeholder
    }

    /// <summary>
    /// Checks the name of a stored secret.
    /// </summary>
    /// <param name="name">The name as written.</param>
    /// <returns>The <see cref="Problem"/> found, or <see cref="Problem.None"/>.</returns>
    internal static Problem Check(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return Problem.Empty;
        if (HasEnvironmentValue(name)) return Problem.RetiredEnvironmentValue;
        var count = name.Split(KeyPlaceholder).Length - 1;
        var rest = name.Replace(KeyPlaceholder, string.Empty, StringComparison.Ordinal);
        if (count > 1 || rest.Contains('{') || rest.Contains('}')) return Problem.Placeholder;
        return ValidRegex().IsMatch(name.Replace(KeyPlaceholder, "k", StringComparison.Ordinal)) ? Problem.None : Problem.InvalidCharacters;
    }

    /// <summary>
    /// Determines whether text holds the retired <c>{env:NAME}</c> request value.
    /// </summary>
    /// <param name="text">The text of a header value or route.</param>
    /// <returns><see langword="true"/> when it holds one.</returns>
    internal static bool HasEnvironmentValue(string text) => EnvironmentValueRegex().IsMatch(text);

    [GeneratedRegex(@"\{env:[^}]*\}", RegexOptions.NonBacktracking)]
    private static partial Regex EnvironmentValueRegex();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._/-]*$", RegexOptions.NonBacktracking)]
    private static partial Regex ValidRegex();
}
