// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpAuthoringWorkflow;

public class when_proposing_a_specification_audit_identity : given.an_authoring_connection
{
    const string Source = """
        module Billing
          feature Invoices
            slice StateChange Registration
              command Register
                id String identifier
                produces Registered
                  for id
                  registeredBy = $context.identity.name
              event Registered
                registeredBy String
              specification Registers
                given caller
                when Register id = "invoice-1"
                then Registered
                  registeredBy = "Ada Clerk"
        """;

    JsonElement _opened;
    JsonElement _run;
    JsonElement _fixture;
    string _sourceBeforeApply;
    string ModelPath => Path.Combine(RootPath, "application.play");

    void Establish()
    {
        File.WriteAllText(ModelPath, Source);
        Initialize();
        _opened = Open();
    }

    void Because()
    {
        var revision = _opened.GetProperty("revision").GetString();
        var target = Node("SpecificationSyntax", revision);
        var proposal = Result("propose-ast", new
        {
            expectedRevision = revision,
            expectedCatalogRevision = _opened.GetProperty("catalogRevision").GetString(),
            formatting = "CanonicalizeTouchedDocuments",
            validation = "Executable",
            operations = new[]
            {
                new
                {
                    operation = "add",
                    parent = target.GetProperty("handle"),
                    member = "givenIdentity",
                    node = new { kind = "SpecificationIdentitySyntax", name = "Ada Clerk" }
                }
            }
        });
        _sourceBeforeApply = File.ReadAllText(ModelPath);
        _run = Result("run-specifications", new { proposalId = proposal.GetProperty("proposalId").GetString() });
        Apply(_opened, proposal);
        _fixture = Node("SpecificationSyntax", Open().GetProperty("revision").GetString()).GetProperty("node");
    }

    [Fact] void should_leave_source_untouched_until_apply() => _sourceBeforeApply.ShouldEqual(Source);
    [Fact] void should_run_the_candidate_with_its_audit_identity() => _run.GetProperty("passed").GetInt32().ShouldEqual(1);
    [Fact] void should_expose_the_authored_identity_separately_from_the_caller()
    {
        _fixture.GetProperty("givenIdentity").GetProperty("name").GetString().ShouldEqual("Ada Clerk");
        _fixture.GetProperty("givenCaller").GetProperty("authenticated").GetBoolean().ShouldBeFalse();
    }
}
