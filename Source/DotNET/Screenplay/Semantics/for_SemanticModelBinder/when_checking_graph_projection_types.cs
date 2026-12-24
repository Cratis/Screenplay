// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_checking_graph_projection_types : given.a_semantic_binder
{
    internal const string Source = """
        command reads protected
        concept PersonId : Uuid
        concept DisplayName : String
        concept RegisteredName : String
        module Organization
          feature People
            slice StateView Chart
              event Registered
                id PersonId
                group Uuid
                link Uuid
                name RegisteredName
                nick String
                years Int
                multiplier Int
                optionalYears Int optional
                yearlyTotals Int[]
                joined DateTime
              event Removed
                id PersonId
                group Uuid
                link Uuid
                nick String
              graph Organization
                node Person
                  personId PersonId key
                  age Int
                  joined DateTime
                  label DisplayName
                  note String optional
                  score Int
                node Group
                  id Uuid key
                edge KNOWS source Person target Group identified by linkId
                  linkId Uuid
              projection Chart => graph Organization
                node Person
                  every
                    personId = id
                  from Registered key id
                    age = years
                    label = name
                    note = null
                    add score by years * multiplier
                  remove with Removed key id detach
                edge KNOWS
                  from Registered source id target group identified by link
                    linkId = link
                  remove with Removed source id target group identified by link
        """;

    [Theory]
    [InlineData("from Registered key id", "from Registered key nick")]
    [InlineData("from Registered source id", "from Registered source nick")]
    [InlineData("from Registered source id target group", "from Registered source id target nick")]
    [InlineData("from Registered source id target group identified by link", "from Registered source id target group identified by nick")]
    [InlineData("age = years", "age = nick")]
    [InlineData("personId = id", "personId = nick")]
    [InlineData("linkId = link", "linkId = nick")]
    [InlineData("remove with Removed key id", "remove with Removed key nick")]
    [InlineData("remove with Removed source id", "remove with Removed source nick")]
    [InlineData("remove with Removed source id target group", "remove with Removed source id target nick")]
    [InlineData("remove with Removed source id target group identified by link", "remove with Removed source id target group identified by nick")]
    [InlineData("age = years", "age = optionalYears")]
    [InlineData("age = years", "age = yearlyTotals")]
    [InlineData("add score by years * multiplier", "add score by years * nick")]
    [InlineData("age = years", "age = null")]
    [InlineData("age = years", "increment joined")]
    void should_refuse_an_incompatible_source_at_its_mapping(string compatible, string mismatch)
    {
        var result = Bind(Source.Replace(compatible, mismatch, StringComparison.Ordinal));
        var line = Array.FindIndex(Source.Split('\n'), text => text.Contains(compatible, StringComparison.Ordinal)) + 1;
        result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic => (diagnostic.Code, diagnostic.Location.Line)).ShouldEqual((DiagnosticCodes.InvalidSemanticBinding, line));
    }

    [Fact]
    void should_refuse_a_same_name_mapping_at_the_handler()
    {
        var result = Bind(Source.Replace("joined DateTime\n      event Removed", "joined String\n      event Removed", StringComparison.Ordinal));
        var line = Array.FindIndex(Source.Split('\n'), text => text.Contains("from Registered key id", StringComparison.Ordinal)) + 1;
        result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic => (diagnostic.Code, diagnostic.Location.Line)).ShouldEqual((DiagnosticCodes.InvalidSemanticBinding, line));
    }

    [Theory]
    [InlineData("joined DateTime optional", "", true)]
    [InlineData("joined DateTime", "\n            joined = registeredAt", true)]
    [InlineData("joined DateTime", "", false)]
    [InlineData("joined DateTime", "\n            joined = joined", false)]
    void should_require_a_compatible_source_for_a_same_name_property(string target, string mapping, bool accepted)
    {
        var model = Source.Replace("joined DateTime\n      event Removed", "joined DateTime optional\n        registeredAt DateTime\n      event Removed", StringComparison.Ordinal)
            .Replace("joined DateTime\n          label", $"{target}\n          label", StringComparison.Ordinal)
            .Replace("age = years", $"age = years{mapping}", StringComparison.Ordinal);
        Bind(model).Success.ShouldEqual(accepted);
    }

    [Fact] void should_bind_matching_and_convertible_sources() => Bind(Source).Success.ShouldBeTrue();
}
