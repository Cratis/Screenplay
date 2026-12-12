// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool.for_EnvironmentCommand.given;

public class a_model_with_a_rehearsal : for_ModelCheck.given.a_model
{
    void Establish() => File.WriteAllText(Path.Combine(Root, "application.play"), """
        rehearsal Staging
          description "Against partners' test systems"

        secret PartnerKey

        system PartnerApi
          setting baseUrl = "https://api.partner.com"
          setting baseUrl in Staging = "https://sandbox.partner.com"
          setting apiKey from secret PartnerKey
        """);
}
