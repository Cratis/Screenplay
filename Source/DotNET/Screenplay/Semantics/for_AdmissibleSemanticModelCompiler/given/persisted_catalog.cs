// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_AdmissibleSemanticModelCompiler.given;

public class persisted_catalog : Specification
{
    protected const string Record = """
        concept RecordId : Uuid
        type Details
          value String
        module M
          feature F
            slice StateChange Record
              command Record
                recordId RecordId identifier
                details Details
                produces Recorded
                  for recordId
                  details = details
              event Recorded
                details Details
        """ + "\n";

    protected const string Review = """
            slice StateView Review
              event Reviewed
                details Details
              readmodel ReviewView
                reviewId String
              query AllReviews => ReviewView[]
        """ + "\n";

    protected const string Scoped = "        scoped to identity\n";
    protected readonly SemanticModelCompiler _compiler = new();
    protected readonly ApplicationIdentity _application = ApplicationIdentity.Create("Example");
    protected SemanticIdentityCatalog _catalog;

    void Establish()
    {
        var initial = _compiler.Compile("Example", Documents(Record + Review, SemanticIdentityCatalog.Empty(_application)));
        Assert.True(initial.Success, string.Join('\n', initial.Diagnostics.Select(diagnostic => diagnostic.Message)));
        var index = SemanticCompilationIndex.Create(initial.Value!.Model.Application, _application);
        var catalog = SemanticIdentityCatalog.Create(
            _application,
            [new("main", DocumentId.Create("main"), SemanticIdentityOrigin.Persisted)],
            [.. index.Declarations.Keys.Select((address, position) => new SemanticIdentityAssignment(address, SemanticId.Create(address.Kind, $"persisted-{position}"), SemanticIdentityOrigin.Persisted))],
            [.. index.Events.Select(entry => new EventContractIdentityAssignment(entry.Key, EventContractId.Create(_application, entry.Key.Name), entry.Value.Revision, SemanticIdentityOrigin.Persisted))]);
        _catalog = SemanticIdentityCatalogSerializer.Deserialize(SemanticIdentityCatalogSerializer.Serialize(catalog));
    }

    protected static SemanticDocumentSet Documents(string source, SemanticIdentityCatalog catalog) =>
        SemanticDocumentSet.Create([SemanticSourceDocument.Create(catalog.ResolveDocument("main"), "main", "main.play", source)], catalog);
}
