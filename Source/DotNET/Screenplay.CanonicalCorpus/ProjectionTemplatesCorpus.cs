// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.CanonicalCorpus;

/// <summary>Publishes the source and canonical ESM for projection text templates.</summary>
public static class ProjectionTemplatesCorpus
{
    const string Prefix = "Cratis.Screenplay.CanonicalCorpus.Corpus.ProjectionTemplates.v68";
    const string Application = "ProjectionTemplates";

    /// <summary>Gets the canonical source form and identity catalog.</summary>
    public static CanonicalCorpusSourceForm Source
    {
        get
        {
            var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create(Application));
            return new()
            {
                Name = "focused",
                Documents = [new() { StableKey = "contacts", DisplayPath = "module.play", Bytes = Read("source.module.play") }],
                IdentityCatalogBytes = [.. SemanticIdentityCatalogSerializer.Serialize(catalog)]
            };
        }
    }

    /// <summary>Gets the version-68 model and expected specification outcomes.</summary>
    public static CanonicalCorpusVector V68 => new()
    {
        Name = "projection-templates/v68",
        ApplicationName = Application,
        ApplicationIdentity = ApplicationIdentity.Create(Application),
        RuntimeStreamId = "3fa85f64-5717-4562-b3fc-2c963f66afa6",
        SourceForms = [Source],
        EsmBytes = Read("expected.esm-v68.json"),
        SemanticRevision = SemanticRevision.Parse(Encoding.UTF8.GetString(Read("expected.semantic-revision.txt").AsSpan()).Trim()),
        SpecificationExpectations =
        [
            Expect("FullName"),
            Expect("EmptyName")
        ]
    };

    static CanonicalCorpusSpecificationExpectation Expect(string name)
    {
        var application = ApplicationIdentity.Create(Application);
        var slice = SemanticAddress.ForSlice(application, "Contacts", "Registration", "Register");
        return new()
        {
            Specification = SemanticIdentityCatalog.Empty(application).ResolveSemantic(SemanticAddress.ForSpecification(slice, name)),
            Name = name,
            Outcome = SemanticExecutionOutcomeKind.Accepted,
            WorldFactCount = 2
        };
    }

    static ImmutableArray<byte> Read(string name)
    {
        using var stream = typeof(ProjectionTemplatesCorpus).Assembly.GetManifestResourceStream($"{Prefix}.{name}") ??
            throw new InvalidSemanticContract($"Missing projection template corpus resource '{name}'.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return [.. buffer.ToArray()];
    }
}
