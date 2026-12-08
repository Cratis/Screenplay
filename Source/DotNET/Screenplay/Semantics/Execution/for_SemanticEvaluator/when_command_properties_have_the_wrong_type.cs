// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticEvaluator;

public class when_command_properties_have_the_wrong_type : Specification
{
    const string Id = "9b49547a-611e-4772-9725-003d3690af9c";
    const string Instant = "2026-12-31T00:00:00.0000000Z";
    const string DateTimeType = "DateTime with seven fractional digits and an explicit offset or Z";
    const string Source = """
        concept LoanId : Uuid
        concept SignedOn : Date pii
        concept RecoveryId : Uuid secret
        concept LoanReference : String
          validate
            matches "^LOAN-[0-9]{3}$" message "A loan reference needs a prefix and three digits"
        concept Status : Enum
          pending
          accepted
          closed
          expired
          archived
          reopened
        module Loans
          feature Lending
            slice StateChange RecordLoans
              command RecordLoan
                loanId LoanId identifier
                assetId Uuid
                title String
                count Int
                fee Decimal
                confirmed Bool
                dueDate DateTime
                reviewedOn Date
                signedOn SignedOn
                recoveryId RecoveryId
                recoveryIds RecoveryId[]
                reference LoanReference
                status Status
                produces LoanRecorded
                  for loanId
              event LoanRecorded
        """;

    static readonly Dictionary<string, SemanticValue> Valid = new()
    {
        ["loanId"] = SemanticValue.Text(Id),
        ["assetId"] = SemanticValue.Text(Id),
        ["title"] = SemanticValue.Text("hello"),
        ["count"] = SemanticValue.Number(42),
        ["fee"] = SemanticValue.Number(12.5m),
        ["confirmed"] = SemanticValue.Boolean(true),
        ["dueDate"] = SemanticValue.Text(Instant),
        ["reviewedOn"] = SemanticValue.Text("2026-12-31"),
        ["signedOn"] = SemanticValue.Text("2026-12-31"),
        ["recoveryId"] = SemanticValue.Text(Id),
        ["recoveryIds"] = new SemanticArrayValue([SemanticValue.Text(Id)]),
        ["reference"] = SemanticValue.Text("LOAN-123"),
        ["status"] = SemanticValue.Text("pending")
    };

    SemanticExecutionPlan _plan = null!;

    void Establish() => _plan = SemanticExecutionPlan.Compile(query_filter_source.Compile(Source).Model).Plan!;

    [Theory]
    [InlineData("assetId", "Uuid", Id, true, "'wrong'")]
    [InlineData("loanId", "LoanId (Uuid)", Id, true, "an empty value", "")]
    [InlineData("loanId", "LoanId (Uuid)", Id, true, "an empty value", null)]
    [InlineData("title", "String", "'hello'", false, "false")]
    [InlineData("count", "Int", "42", true, "'wrong'")]
    [InlineData("fee", "Decimal", "12.5", true, "'wrong'")]
    [InlineData("confirmed", "Bool", "true", true, "'wrong'")]
    [InlineData("reviewedOn", "Date", "2026-12-31", true, "'wrong'")]
    [InlineData("dueDate", DateTimeType, Instant, true, "'31.12.2026'", "31.12.2026")]
    [InlineData("dueDate", DateTimeType, Instant, true, "'2026-12-31T10:30'", "2026-12-31T10:30")]
    [InlineData("dueDate", DateTimeType, Instant, true, "'2026-12-31T10:30:45'", "2026-12-31T10:30:45")]
    [InlineData("dueDate", DateTimeType, Instant, true, "'2026-12-31T00:00:00Z'", "2026-12-31T00:00:00Z")]
    void should_identify_the_property_and_offer_an_accepted_example(string member, string type, string example, bool text, string received, string? input = "wrong")
    {
        var value = input is null ? SemanticValue.Null : SemanticValue.Text(input);
        var rejection = (SemanticRejected)Execute(member, text ? value : SemanticValue.Boolean(false));
        rejection.Category.ShouldEqual(SemanticRejectionCategory.Contract);
        rejection.Members.Single().ShouldEqual(member);
        Assert.StartsWith($"Command property '{member}' expects {type}", rejection.Details, StringComparison.Ordinal);
        rejection.Details.ShouldContain($"(for example {example})");
        Assert.EndsWith($"received {received}.", rejection.Details, StringComparison.Ordinal);
        rejection.ValidationFailures.Single().Members.Single().ShouldEqual(member);
        Execute(member, ParseExample(member, example)).Kind.ShouldEqual(SemanticExecutionOutcomeKind.Accepted);
    }

    [Theory]
    [InlineData("signedOn", "SignedOn (Date)", "2026-12-31")]
    [InlineData("recoveryId", "RecoveryId (Uuid)", Id)]
    void should_withhold_classified_input(string member, string type, string example)
    {
        const string synthetic = "invalid-classified-input";
        var rejection = (SemanticRejected)Execute(member, SemanticValue.Text(synthetic));
        rejection.Members.Single().ShouldEqual(member);
        rejection.Details.ShouldContain(type);
        rejection.Details.ShouldContain(example);
        rejection.Details.ShouldContain("withheld");
        rejection.Details.ShouldNotContain(synthetic);
        rejection.ValidationFailures.Single().Message.ShouldNotContain(synthetic);
        Execute(member, SemanticValue.Text(example)).Kind.ShouldEqual(SemanticExecutionOutcomeKind.Accepted);
    }

    [Fact]
    void should_accept_a_datetime_with_an_explicit_offset_and_seven_fractional_digits() =>
        Execute("dueDate", SemanticValue.Text("2026-12-31T00:00:00.0000000+01:00")).Kind.ShouldEqual(SemanticExecutionOutcomeKind.Accepted);

    [Fact]
    void should_withhold_a_classified_collection_element_from_the_entire_rejection()
    {
        const string synthetic = "invalid-recovery-element";
        var input = new SemanticArrayValue([SemanticValue.Text(Id), SemanticValue.Text(synthetic)]);
        var rejection = (SemanticRejected)Execute("recoveryIds", input);
        rejection.Category.ShouldEqual(SemanticRejectionCategory.Contract);
        rejection.Members.Single().ShouldEqual("recoveryIds");
        rejection.ValidationFailures.Single().Members.Single().ShouldEqual("recoveryIds");
        rejection.Details.ShouldContain("withheld");
        JsonSerializer.Serialize(rejection).ShouldNotContain(synthetic);
    }

    [Fact]
    void should_omit_the_primitive_example_for_a_concept_with_its_own_validation()
    {
        var rejection = (SemanticRejected)Execute("reference", SemanticValue.Number(42));
        rejection.Category.ShouldEqual(SemanticRejectionCategory.Contract);
        rejection.Members.Single().ShouldEqual("reference");
        rejection.Details.ShouldContain("LoanReference (String)");
        rejection.Details.ShouldNotContain("for example");
        rejection.Details.ShouldNotContain("'hello'");
    }

    [Fact]
    void should_limit_the_preview_to_one_line_and_omit_the_tail()
    {
        var rejection = (SemanticRejected)Execute("count", SemanticValue.Text("bad\r\n" + new string('x', 50) + "tail-marker"));
        rejection.Details.ShouldContain("'bad\\u{D}\\u{A}");
        Assert.EndsWith("…'.", rejection.Details, StringComparison.Ordinal);
        rejection.Details.ShouldNotContain("tail-marker");
        rejection.Details.ShouldNotContain("\r");
        rejection.Details.ShouldNotContain("\n");
    }

    [Fact]
    void should_list_a_bounded_set_of_accepted_enum_values()
    {
        var rejection = (SemanticRejected)Execute("status", SemanticValue.Text("Unknown"));
        rejection.Members.Single().ShouldEqual("status");
        rejection.Details.ShouldContain("Status (String)");
        rejection.Details.ShouldContain("received 'Unknown'");
        rejection.Details.ShouldNotContain("reopened");
        rejection.Details.ShouldContain("…");
        foreach (var member in new[] { "pending", "accepted", "closed", "expired", "archived" })
        {
            rejection.Details.ShouldContain($"'{member}'");
            Execute("status", SemanticValue.Text(member)).Kind.ShouldEqual(SemanticExecutionOutcomeKind.Accepted);
        }
    }

    static SemanticValue ParseExample(string member, string example) => member switch
    {
        "title" => SemanticValue.Text(example.Trim('\'')),
        "count" or "fee" => SemanticValue.Number(decimal.Parse(example, System.Globalization.CultureInfo.InvariantCulture)),
        "confirmed" => SemanticValue.Boolean(bool.Parse(example)),
        _ => SemanticValue.Text(example)
    };

    SemanticExecutionResult Execute(string member, SemanticValue supplied)
    {
        var command = _plan.Commands.Values.Single();
        var values = command.Properties.Select(property => new SemanticPropertyValue(property.Id, property.Name == member ? supplied : Valid[property.Name]));
        return new SemanticEvaluator().Execute(_plan, SemanticWorld.Empty, SemanticExecutionRequest.Create(command.Id, [.. values], []));
    }
}
