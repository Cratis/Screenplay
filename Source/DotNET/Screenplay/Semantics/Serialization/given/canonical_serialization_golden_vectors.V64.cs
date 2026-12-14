// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Extensions;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>
/// Supplies the ESM v64 golden: the v63 source plus a protected command read with a refusal message.
/// </summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>
    /// Gets the source of the v64 golden, including the query tone from v63.
    /// </summary>
    public static string ReadMessageSource => QueryToneSource + """


        module Accounts
          feature Closing
            slice StateChange CloseAccount
              event AccountOpened
                name String
              event AccountClosed
              command CloseAccount
                id String identifier
                reads ClosableAccount message "No such account"
                produces AccountClosed
                  for id

            slice StateView ClosableAccounts
              readmodel ClosableAccount
                id String key
                name String
              projection BuildClosableAccount => ClosableAccount
                from AccountOpened
                  id = $eventSourceId
                  name = name
                remove with AccountClosed
        """;

    /// <summary>
    /// Gets the canonical bytes of the v64 golden.
    /// </summary>
    public static byte[] EsmV64Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v64.json");

    /// <summary>
    /// Creates the v64 golden model.
    /// </summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV64()
    {
        using var fixture = ExtensionFixture.Locked("acme/wallet", "1", ExtensionComponentContract);
        var previous = ExtensionContractResolver.Current;
        ExtensionContractResolver.Current = fixture.Resolver();
        try
        {
            var result = property_order_binding.AdmitScreens(ReadMessageSource);
            if (!result.Success) throw new InvalidSemanticContract(string.Join('\n', result.Refusals));
            return ExecutableSemanticModel.Create(LanguageVersion.V64, SemanticVersion.V64, WithoutOperationIdentities(result.Compilation!.Model.Application), 2026);
        }
        finally
        {
            ExtensionContractResolver.Current = previous;
        }
    }
}
#endif
