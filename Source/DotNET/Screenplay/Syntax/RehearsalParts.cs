// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Resolves the <c>/</c>-separated part paths a rehearsal suspends against the modules, features and slices of an application.
/// </summary>
/// <remarks>
/// A path names a module, then features down through nested features, and may end with a slice:
/// <c>Payments</c>, <c>Payments/Settlement</c> or <c>Payments/Settlement/SettleInvoice</c>. Names compare ordinally.
/// </remarks>
public static class RehearsalParts
{
    /// <summary>
    /// Gets whether a part path names a module, feature or slice of an application.
    /// </summary>
    /// <param name="application">The <see cref="ApplicationSyntax"/> to resolve in.</param>
    /// <param name="path">The <c>/</c>-separated part path.</param>
    /// <returns><see langword="true"/> when the path names a part.</returns>
    public static bool Exists(ApplicationSyntax application, string path)
    {
        var segments = path.Split('/');
        return application.Modules.Any(module => module.Name == segments[0] && Exists(module.Features, [], segments[1..]));
    }

    static bool Exists(IEnumerable<FeatureSyntax> features, IEnumerable<SliceSyntax> slices, string[] segments)
    {
        if (segments.Length == 0) return true;
        var name = segments[0];
        if (segments.Length == 1 && slices.Any(slice => slice.Name == name)) return true;
        return features.Any(feature => feature.Name == name && Exists(feature.Features, feature.Slices, segments[1..]));
    }
}
