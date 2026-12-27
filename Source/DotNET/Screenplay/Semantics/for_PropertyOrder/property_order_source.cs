// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_PropertyOrder;

static class property_order_source
{
    internal const string Name = "Work";
    internal const string Source = """
        module Work
          feature Tasks
            slice StateView Browse
              readmodel Task
                name String key
                dueOn Date
              query Tasks => Task[]
                compute daysLate = days from dueOn to today
            slice StateView Labels
              readmodel Label
                name String key
              query Labels => Label[]
        """;

    internal static readonly SemanticCompilationOptions Options = new() { RecordReadModelPropertyOrder = true };

    internal static SemanticIdentityCatalog Catalog => SemanticIdentityCatalog.Empty(ApplicationIdentity.Create(Name));

    internal static SemanticDocumentSet Documents(string source)
    {
        var catalog = Catalog;
        const string key = "work";
        return SemanticDocumentSet.Create([SemanticSourceDocument.Create(catalog.ResolveDocument(key), key, "Work.play", source)], catalog);
    }

    internal static SemanticCompilation Compile(string source, bool record = true)
    {
        var result = new SemanticModelCompiler().Compile(Name, Documents(source), record ? Options : new());
        result.Success.ShouldBeTrue();
        return result.Value!;
    }

    internal static IEnumerable<SemanticSlice> Slices(ExecutableSemanticModel model) => model.Application.Modules.Single().Features.Single().Slices;

    internal static IEnumerable<string> DeclaredNames(SemanticReadModel model) =>
        model.PropertyOrder.Select(id => model.Properties.Single(property => property.Id == id).Name);
}
