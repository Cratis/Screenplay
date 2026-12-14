// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.given;

public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v81 golden.</summary>
    public static byte[] EsmV81Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v81.json");

    /// <summary>Creates the v81 model with claim, query and code detail sources and an event mapping.</summary>
    public static ExecutableSemanticModel CreateSemanticModelV81() => CreateIdentityModel(string.Empty);

    static ExecutableSemanticModel CreateIdentityModel(string extraFeature)
    {
        var model = query_filter_source.Compile(
            """
            identity
              description "Verified caller details"
              department String optional from claim "department"
              office Office optional from query MyOffice by $identity.id
              subscribed Bool
                ```csharp
                return true;
                ```

            module Projects
              feature Registration
                slice StateChange RegisterProject
                  command RegisterProject
                    projectId Uuid identifier
                    produces ProjectRegistered
                      for projectId
                      department = "Finance"
                  event ProjectRegistered
                    department String optional

              feature Directory
                slice StateView FindOffice
                  readmodel Office
                    person String
                  query MyOffice => Office optional
                    by person String
            """ + extraFeature).Model;
        var application = model.Application;
        var detail = application.Identity!.Details[0];
        var module = application.Modules[0];
        var feature = module.Features.Single(feature => feature.Name == "Registration");
        var slice = feature.Slices[0];
        var command = slice.Commands[0];
        var produced = command.Produces[0];
        var mapping = produced.Mappings[0] with { Source = new SemanticIdentityDetailExpression(detail.Name, detail.Type) };
        var updated = command with { Produces = [produced with { Mappings = [mapping] }] };
        var registration = feature with { Slices = [slice with { Commands = [updated] }] };
        return ExecutableSemanticModel.Create(model.LanguageVersion, model.SemanticVersion, application with
        {
            Modules = [module with { Features = module.Features.Replace(feature, registration) }]
        });
    }
}
#endif
