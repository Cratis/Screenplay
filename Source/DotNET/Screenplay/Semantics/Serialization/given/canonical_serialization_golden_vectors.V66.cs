// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Extensions;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>Supplies the ESM v66 golden: the v65 source plus a fixed screen query filter.</summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v66 golden.</summary>
    public static byte[] EsmV66Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v66.json");

    /// <summary>Creates the v66 golden model.</summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV66()
    {
        using var fixture = ExtensionFixture.Locked("acme/wallet", "1", ExtensionComponentContract);
        var previous = ExtensionContractResolver.Current;
        ExtensionContractResolver.Current = fixture.Resolver();
        try
        {
            var source = ScreenTitleSource + """


                module ProjectLists
                  feature Tracking
                    slice StateView ActiveProjects
                      readmodel ProjectListRow
                        projectId Uuid key
                        archived Bool
                      query ListProjects => ProjectListRow[]
                        filter archived Bool optional
                      screen ActiveProjects
                        data ProjectListRow[] via query ListProjects
                          filter archived = false
                """;
            var result = property_order_binding.AdmitScreens(source);
            if (!result.Success) throw new InvalidSemanticContract(string.Join('\n', result.Refusals));
            return WithoutOperationIdentities(result.Compilation!.Model, LanguageVersion.V66, SemanticVersion.V66);
        }
        finally
        {
            ExtensionContractResolver.Current = previous;
        }
    }
}
#endif
