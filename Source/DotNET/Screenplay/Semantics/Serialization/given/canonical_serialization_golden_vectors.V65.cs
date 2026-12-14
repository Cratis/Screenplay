// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Extensions;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>
/// Supplies the ESM v65 golden: the v64 source plus a screen heading bound to the screen item.
/// </summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>
    /// Gets the source of the v65 golden, including a heading bound to data.
    /// </summary>
    public static string ScreenTitleSource => ReadMessageSource + """


        module Projects
          feature Tracking
            slice StateChange StartProject
              command StartProject
                projectId Uuid identifier
                name String
                produces ProjectStarted
                  for projectId
                  name = name
              event ProjectStarted
                name String

            slice StateView ProjectDetails
              readmodel ProjectView
                projectId Uuid
                name String
              projection BuildProjectView => ProjectView
                from ProjectStarted
                  projectId = $eventSourceId
                  name = name
              query GetProject => ProjectView optional
                by projectId Uuid
              screen ProjectDetails
                title "Project" from data ProjectView.name
                data ProjectView via query GetProject by projectId
        """;

    /// <summary>
    /// Gets the canonical bytes of the v65 golden.
    /// </summary>
    public static byte[] EsmV65Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v65.json");

    /// <summary>
    /// Creates the v65 golden model.
    /// </summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV65()
    {
        using var fixture = ExtensionFixture.Locked("acme/wallet", "1", ExtensionComponentContract);
        var previous = ExtensionContractResolver.Current;
        ExtensionContractResolver.Current = fixture.Resolver();
        try
        {
            var result = property_order_binding.AdmitScreens(ScreenTitleSource);
            if (!result.Success) throw new InvalidSemanticContract(string.Join('\n', result.Refusals));
            return WithoutOperationIdentities(result.Compilation!.Model, LanguageVersion.V65, SemanticVersion.V65);
        }
        finally
        {
            ExtensionContractResolver.Current = previous;
        }
    }
}
#endif
