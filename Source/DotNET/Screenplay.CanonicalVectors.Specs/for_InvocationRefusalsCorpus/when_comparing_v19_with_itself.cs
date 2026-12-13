// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.CanonicalCorpus;
using Cratis.Screenplay.Comparison;

namespace Cratis.Screenplay.CanonicalVectors.Specs.for_InvocationRefusalsCorpus;

public class when_comparing_v19_with_itself : Specification
{
    ModelDifference _result = null!;

    void Because()
    {
        var vector = InvocationRefusalsCorpus.V19;
        var sources = vector.SourceForms[0].Documents.ToDictionary(document => document.DisplayPath, document => document.Text, StringComparer.Ordinal);
        _result = ModelComparison.Compare(ComparedModel.FromSources(vector.ApplicationName, sources), ComparedModel.FromSources(vector.ApplicationName, sources));
    }

    [Fact] void should_compare_declarations_completely() => _result.Sections.Single(section => section.Section == ComparisonSectionKind.Declarations).Complete.ShouldBeTrue();
    [Fact] void should_compare_members_completely() => _result.Sections.Single(section => section.Section == ComparisonSectionKind.Members).Complete.ShouldBeTrue();
    [Fact] void should_not_report_an_address_keys_only_gap() => _result.Sections.SelectMany(section => section.Gaps).Any(gap => gap.Kind == ComparisonGapKind.AddressKeysOnly).ShouldBeFalse();
}
