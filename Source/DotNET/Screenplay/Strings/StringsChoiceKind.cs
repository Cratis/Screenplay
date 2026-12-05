// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings;

/// <summary>
/// Specifies how an ICU MessageFormat choice argument selects a branch.
/// </summary>
public enum StringsChoiceKind
{
    /// <summary>Matches a number exactly or by its cardinal plural category.</summary>
    Plural,

    /// <summary>Matches a value to a selector by name.</summary>
    Select,

    /// <summary>Matches a number exactly or by its ordinal plural category.</summary>
    SelectOrdinal
}
