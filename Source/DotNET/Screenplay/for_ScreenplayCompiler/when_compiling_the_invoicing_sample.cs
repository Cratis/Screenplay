// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.for_ScreenplayCompiler;

public class when_compiling_the_invoicing_sample : given.a_compiler
{
    CompilationResult<ApplicationSyntax> _result;
    FeatureSyntax _feature;

    void Because()
    {
        _result = _compiler.Compile(given.Samples.Invoicing);
        _feature = _result.Value!.Modules.Single().Features.Single(_ => _.Name == "InvoiceManagement");
    }

    [Fact] void should_succeed() => _result.Success.ShouldBeTrue();
    [Fact] void should_warn_about_legacy_forms() => _result.Diagnostics.Where(diagnostic => diagnostic.Code is not (DiagnosticCodes.OmittedProductionDestination or DiagnosticCodes.EventFromLaterSlice or DiagnosticCodes.InferredActionSubject or DiagnosticCodes.ChangedActionSubject or DiagnosticCodes.NavigationParameterMissesScreenKey)).All(_ => _.Code == DiagnosticCodes.FileConstraintOnlySupportsUniqueness || _.Code == DiagnosticCodes.LegacyInlineCodeFence || _.Code == DiagnosticCodes.LegacyOptionalSuffix || _.Code == DiagnosticCodes.RedundantCompositeKeyBraces || _.Code == DiagnosticCodes.ImplicitAuthorizationConjunction).ShouldBeTrue();
    [Fact] void should_report_exactly_the_backward_dashboard_reference() => _result.Diagnostics.Where(diagnostic => diagnostic.Code == DiagnosticCodes.EventFromLaterSlice).Select(diagnostic => $"{diagnostic.Code}@{diagnostic.Location.Line}").ShouldEqual("PLAY0516@1000");
    [Fact] void should_report_the_dashboard_reference_as_information() => _result.Diagnostics.Single(diagnostic => diagnostic.Code == DiagnosticCodes.EventFromLaterSlice).Severity.ShouldEqual(DiagnosticSeverity.Information);
    [Fact] void should_have_the_domain() => _result.Value!.Domain!.Name.ShouldEqual("Sales");
    [Fact] void should_have_all_imports() => _result.Value!.Imports.Count().ShouldEqual(4);
    [Fact] void should_have_the_customer_import() => _result.Value!.Imports.Select(_ => _.Name).ShouldContain("CustomerRegistered");
    [Fact] void should_have_all_concepts() => _result.Value!.Concepts.Count().ShouldEqual(14);
    [Fact] void should_have_the_enum_concept_values() => _result.Value!.Concepts.Single(_ => _.Name == "InvoiceStatus").Values.Count().ShouldEqual(5);
    [Fact] void should_capture_pii_attributes() => _result.Value!.Concepts.Single(_ => _.Name == "EmailAddress").AttributeNames.ShouldContain("pii");
    [Fact] void should_parse_the_concept_validation_rules() => EmailConceptRules.Count().ShouldEqual(3);
    [Fact] void should_imply_the_concept_value_subject() => EmailConceptRules.All(_ => _.Property == ValidationRuleSyntax.ConceptValue).ShouldBeTrue();
    [Fact] void should_parse_the_concept_rule_inline_code() => EmailConceptRules.Single(_ => _.Rule == ValidationRuleKind.Rule).Code!.Code.ShouldContain("EndsWith");
    [Fact] void should_have_all_policies() => _result.Value!.Policies.Count().ShouldEqual(7);
    [Fact] void should_have_the_sensitive_concept_attributes() => _result.Value!.Concepts.Single(_ => _.Name == "BankAccount").AttributeNames.ShouldContainOnly("pii", "sensitive");
    [Fact] void should_parse_the_code_based_policy() => _result.Value!.Policies.Single(_ => _.Name == "IsAdultCustomer").Code.ShouldNotBeNull();
    [Fact] void should_have_both_personas() => _result.Value!.Personas!.Count().ShouldEqual(2);
    [Fact] void should_have_the_seed_block() => _result.Value!.Seeds!.Single().Groups.Count().ShouldEqual(2);
    [Fact] void should_parse_the_seeded_events_of_the_first_group() => _result.Value!.Seeds!.Single().Groups.First().Events.Select(_ => _.Event).ShouldContainOnly("CustomerRegistered", "InvoiceRegistered");
    [Fact] void should_parse_the_seeded_event_properties() => _result.Value!.Seeds!.Single().Groups.First().Events.First().Properties.Count().ShouldEqual(2);
    [Fact] void should_have_the_accountant_persona_description() => _result.Value!.Personas!.First().Description.ShouldEqual("Keeps the books and approves invoices");
    [Fact] void should_have_the_accountant_persona_policies() => _result.Value!.Personas!.First().Policies.ShouldContainOnly("IsAccountant", "CanManageInvoice");
    [Fact] void should_have_the_invoicing_module() => _result.Value!.Modules.Single().Name.ShouldEqual("Invoicing");
    [Fact] void should_have_the_module_description() => _result.Value!.Modules.Single().Description.ShouldEqual("Everything related to invoicing customers.\nRegistration, lifecycle and payment tracking of invoices.");
    [Fact] void should_have_the_feature_description() => _feature.Description.ShouldEqual("Registering and managing the lifecycle of invoices");
    [Fact] void should_have_the_slice_description() => Slice("RegisterInvoice").Description.ShouldEqual("Registers a new invoice");
    [Fact] void should_have_the_command_description() => RegisterCommand.Description.ShouldEqual("Registers a new invoice with its lines and payment terms");
    [Fact] void should_have_both_screen_templates() => _result.Value!.Modules.Single().ScreenTemplates.Count().ShouldEqual(2);
    [Fact] void should_have_the_master_detail_slots() => _result.Value!.Modules.Single().ScreenTemplates.First().Slots.Select(_ => _.Name).ShouldContainOnly("sidebar", "main");
    [Fact] void should_have_the_slot_the_master_detail_template_fits() => _result.Value!.Modules.Single().ScreenTemplates.First().FitsSlot.ShouldEqual("content");
    [Fact] void should_have_the_dialog_template() => _result.Value!.Modules.Single().DialogTemplates!.Single().Name.ShouldEqual("RegisterInvoiceDialog");
    [Fact] void should_have_the_application_layout() => _result.Value!.Layouts!.Single().Name.ShouldEqual("AppShell");
    [Fact] void should_have_the_application_layout_slots() => _result.Value!.Layouts!.Single().Slots.Select(_ => _.Name).ShouldContainOnly("topbar", "navigation", "content", "footer");
    [Fact] void should_have_the_navigation_outlet_on_the_layout() => _result.Value!.Layouts!.Single().Outlets.Single(_ => _.Name == "Navigation").Slot.ShouldEqual("navigation");
    [Fact] void should_have_the_profile_selecting_the_root_template() => _result.Value!.UiProfiles!.Single().Root!.Name.ShouldEqual("AppShell");
    [Fact] void should_have_all_slices() => _result.Value!.Modules.Single().Features.SelectMany(_ => _.Slices).Count().ShouldEqual(17);
    [Fact] void should_declare_the_payment_dependency() => _result.Value!.Modules.Single().Features.Single(_ => _.Name == "Payments").DependsOn.Single().Target.ShouldEqual("InvoiceManagement");
    [Fact] void should_have_the_fully_auto_mapped_projection() => Slice("CancelledInvoices").Projections.Single().Blocks.OfType<FromSyntax>().Single().Mappings.ShouldBeEmpty();
    [Fact] void should_have_the_nested_feature() => _feature.Features.Single().Name.ShouldEqual("Adjustments");
    [Fact] void should_have_the_nested_feature_slices() => _feature.Features.Single().Slices.Select(_ => _.Name).ShouldContainOnly("ApplyDiscount", "WriteOffInvoice");
    [Fact] void should_parse_conditional_produces() => RegisterCommand.Produces.Count(_ => _.When is not null).ShouldEqual(4);
    [Fact] void should_parse_unconditional_produces_mappings() => RegisterCommand.Produces.First().Mappings.Count().ShouldEqual(14);
    [Fact] void should_parse_the_produces_tag() => ((LiteralExpressionSyntax)RegisterCommand.Produces.First().Tags!.Single().Value).Value.ShouldEqual("audit");
    [Fact] void should_parse_the_event_tags() => RegisteredEvent.Tags!.Count().ShouldEqual(3);
    [Fact] void should_parse_the_static_event_tags() => RegisteredEvent.Tags!.Take(2).Select(_ => ((LiteralExpressionSyntax)_.Value).Value).ShouldContainOnly("invoicing", "billing");
    [Fact] void should_parse_the_dynamic_event_tag() => ((ContextExpressionSyntax)RegisteredEvent.Tags!.Last().Value).Path.ShouldEqual("identity.id");
    [Fact] void should_parse_the_named_predicate_rule() => RegisterCommand.Validations.OfType<DeclarativeValidateSyntax>().Single().Rules.Count(_ => _.Rule == ValidationRuleKind.Rule).ShouldEqual(1);
    [Fact] void should_parse_the_validation_rules() => RegisterCommand.Validations.OfType<DeclarativeValidateSyntax>().Single().Rules.Count().ShouldEqual(8);
    [Fact]
    void should_parse_the_rule_file_reference() => RegisterCommand.Validations.OfType<DeclarativeValidateSyntax>().Single().Rules
        .Single(_ => _.Rule == ValidationRuleKind.Rule).File!.Path.ShouldEqual("Validations/BeUnusedInvoiceNumber.cs");
    [Fact] void should_parse_the_code_validation() => RegisterCommand.Validations.OfType<CodeValidateSyntax>().Count().ShouldEqual(1);
    [Fact] void should_parse_the_authorize_policies() => RegisterCommand.Authorize!.References().Select(_ => _.Name).ShouldContainOnly("CanManageInvoice", "IsAdultCustomer");
    [Fact] void should_parse_the_concurrency_event_source() => RegisterCommand.Concurrency!.EventSource.ShouldBeTrue();
    [Fact] void should_parse_the_concurrency_source_type() => RegisterCommand.Concurrency!.EventSourceType.ShouldEqual("Invoice");
    [Fact] void should_parse_the_concurrency_stream_type() => RegisterCommand.Concurrency!.EventStreamType.ShouldEqual("Invoicing");
    [Fact] void should_parse_the_concurrency_stream_id() => RegisterCommand.Concurrency!.EventStreamId.ShouldEqual("Primary");
    [Fact] void should_parse_the_concurrency_events() => RegisterCommand.Concurrency!.EventTypes.ShouldContainOnly("InvoiceRegistered", "InvoiceCancelled");
    [Fact] void should_parse_the_batch_handler() => Slice("ProcessInvoiceBatch").Commands.Single().Handler!.Code.ShouldNotBeNull();
    [Fact] void should_parse_the_file_handler() => Slice("ArchiveOldInvoices").Commands.Single().Handler!.File!.Path.ShouldEqual("Handlers/ArchiveOldInvoicesHandler.cs");
    [Fact] void should_parse_the_capture() => Slice("LegacyInvoiceSync").Captures.Single().Children.Single().Appends.Count().ShouldEqual(2);
    [Fact] void should_parse_the_capture_append_tag() => ((LiteralExpressionSyntax)Capture.Appends.First(_ => _.Event == "InvoiceStatusChanged").Tags!.Single().Value).Value.ShouldEqual("legacy");
    [Fact] void should_parse_capture_translations() => Capture.Map.OfType<CaptureMapEntrySyntax>().Single(_ => _.Property == "status").Translations.Count().ShouldEqual(4);
    [Fact] void should_parse_the_capture_template_map_entry() => Capture.Map.OfType<CaptureMapEntrySyntax>().Single(_ => _.Property == "summary").Source.ShouldBeOfExactType<TemplateExpressionSyntax>();
    [Fact] void should_parse_the_capture_logical_or_when() => Capture.Appends.Single(_ => _.Event == "InvoiceNeedsAttention").When!.Kind.ShouldEqual(CaptureWhenKind.LogicalOr);
    [Fact] void should_parse_the_capture_logical_and_when() => Capture.Appends.Single(_ => _.Event == "InvoiceFullyApproved").When!.Kind.ShouldEqual(CaptureWhenKind.LogicalAnd);
    [Fact] void should_parse_the_capture_expression_when() => Capture.Appends.Single(_ => _.Event == "InvoiceFlagged").When!.Kind.ShouldEqual(CaptureWhenKind.Expression);
    [Fact] void should_parse_the_capture_split() => Capture.Map.OfType<CaptureSplitSyntax>().Single().Targets.ShouldContainOnly("firstName", "lastName");
    [Fact] void should_parse_the_capture_value_transition_when() => ValueTransitionWhen.Kind.ShouldEqual(CaptureWhenKind.ValueTransition);
    [Fact] void should_parse_the_capture_value_transition_from() => ValueTransitionWhen.FromValue.ShouldEqual("sent");
    [Fact] void should_parse_the_capture_value_transition_to() => ValueTransitionWhen.ToValue.ShouldEqual("paid");
    [Fact] void should_parse_the_capture_children_map() => Capture.Children.Single().Map.OfType<CaptureMapEntrySyntax>().Single().Property.ShouldEqual("productName");
    [Fact] void should_parse_the_capture_nested_block() => Capture.Nested.Single().Property.ShouldEqual("billingContact");
    [Fact] void should_parse_the_capture_nested_map() => Capture.Nested.Single().Map.OfType<CaptureMapEntrySyntax>().Single().Property.ShouldEqual("contactName");
    [Fact] void should_parse_the_capture_nested_append() => Capture.Nested.Single().Appends.Single().Event.ShouldEqual("BillingContactUpdated");

    CaptureSyntax Capture => Slice("LegacyInvoiceSync").Captures.Single();

    CaptureWhenSyntax ValueTransitionWhen => Capture.Appends.Single(_ => _.Event == "InvoicePaidFromSent").When!;
    [Fact] void should_parse_the_list_projection() => Slice("InvoiceList").Projections.Single().Blocks.OfType<RemoveWithSyntax>().Single().Event.ShouldEqual("InvoiceCancelled");
    [Fact] void should_parse_the_details_projection_join() => Slice("InvoiceDetails").Projections.Single().Blocks.OfType<JoinSyntax>().Single().On.ShouldEqual("customerId");
    [Fact] void should_parse_the_details_projection_children() => Slice("InvoiceDetails").Projections.Single().Blocks.OfType<ChildrenSyntax>().Single().Property.ShouldEqual("lineItems");
    [Fact] void should_parse_the_details_projection_every() => Slice("InvoiceDetails").Projections.Single().Blocks.OfType<EverySyntax>().Single().IncludeChildren.ShouldBeFalse();
    [Fact] void should_parse_the_details_projection_remove_via_join() => Slice("InvoiceDetails").Projections.Single().Blocks.OfType<RemoveViaJoinSyntax>().Single().Event.ShouldEqual("CustomerAccountClosed");
    [Fact] void should_parse_the_details_projection_nested() => Slice("InvoiceDetails").Projections.Single().Blocks.OfType<NestedSyntax>().Single().Property.ShouldEqual("shipping");
    [Fact] void should_parse_the_line_report_composite_key() => ((CompositeKeySyntax)Slice("InvoiceLineReport").Projections.Single().Blocks.OfType<FromSyntax>().Single().Key!).Type.ShouldEqual("InvoiceLineKey");
    [Fact] void should_parse_the_summary_counters() => Slice("InvoiceDashboard").Projections.Single().Blocks.OfType<FromSyntax>().First().Mappings.OfType<IncrementMappingSyntax>().Count().ShouldEqual(2);
    [Fact] void should_parse_the_dashboard_screen_template() => Slice("InvoiceDashboard").Screens.Single().Directives.OfType<ScreenTemplateReferenceSyntax>().Single().Slots.Count().ShouldEqual(4);
    [Fact] void should_parse_the_reactions() => Slice("NotifyCustomerOnInvoiceRegistered").Reactions.Single().Triggers.Single().File!.Path.ShouldEqual("Reactions/NotifyCustomerReaction.cs");
    [Fact] void should_parse_the_inline_reaction_code() => Slice("DetectOverdueInvoices").Reactions.Single().Triggers.First().Code.ShouldNotBeNull();
    [Fact] void should_parse_the_multiple_reaction_triggers() => Slice("DetectOverdueInvoices").Reactions.Single().Triggers.Select(_ => ((NamedTriggerSourceSyntax)_.Source).Name).ShouldContainOnly("InvoiceRegistered", "InvoiceSent");
    [Fact] void should_parse_the_constraints() => Slice("RegisterInvoice").Constraints.Count().ShouldEqual(2);
    [Fact] void should_parse_the_specifications() => Slice("RegisterInvoice").Specifications.Count().ShouldEqual(3);
    [Fact] void should_parse_the_given_of_the_first_specification() => FirstSpecification.Given.Single().EventType.ShouldEqual("CustomerRegistered");
    [Fact] void should_parse_the_when_of_the_first_specification() => FirstSpecification.When!.CommandType.ShouldEqual("RegisterInvoice");
    [Fact] void should_parse_the_then_of_the_first_specification() => FirstSpecification.ThenEvents.Single().EventType.ShouldEqual("InvoiceRegistered");
    [Fact] void should_parse_the_then_error_of_the_second_specification() => SecondSpecification.ThenErrors.Single().Name.ShouldEqual("An invoice must have at least one line");
    [Fact] void should_parse_no_given_on_the_second_specification() => SecondSpecification.Given.ShouldBeEmpty();
    [Fact] void should_parse_the_given_readmodel_of_the_status_specification() => StatusSpecification.GivenReadModels!.Single().Name.ShouldEqual("InvoiceListReadModel");
    [Fact] void should_parse_the_given_readmodel_properties() => StatusSpecification.GivenReadModels!.Single().Properties.Count().ShouldEqual(2);
    [Fact] void should_parse_the_then_readmodel_of_the_status_specification() => StatusSpecification.ThenReadModels!.Single().Name.ShouldEqual("InvoiceListReadModel");
    [Fact] void should_parse_the_then_readmodel_properties() => StatusSpecification.ThenReadModels!.Single().Properties.Single().Property.ShouldEqual("status");
    [Fact] void should_parse_the_unnamed_rejection() => ThirdSpecification.ThenErrors.Single().Name.ShouldBeNull();
    [Fact] void should_parse_every_composite_type() => _result.Value!.Types!.Select(_ => _.Name).ShouldContainOnly("InvoiceLine", "BillingContact", "InvoiceLineItem", "Shipment", "InvoiceLineKey");
    [Fact] void should_parse_the_composite_type_description() => InvoiceLineType.Description.ShouldEqual("A single billed line of an invoice");
    [Fact] void should_parse_the_composite_type_properties() => InvoiceLineType.Properties.Select(_ => _.Name).ShouldContainOnly("lineNumber", "productName", "quantity", "unitPrice", "discount");
    [Fact] void should_parse_the_optional_composite_type_property() => InvoiceLineType.Properties.Single(_ => _.Name == "discount").Type.IsOptional.ShouldBeTrue();
    [Fact] void should_parse_the_pii_reason() => Concept("PersonName").Attributes.Single().Reason!.Contains("lawful basis: contract performance", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_parse_a_reason_per_attribute() => Concept("BankAccount").Attributes.All(_ => _.Reason is not null).ShouldBeTrue();
    [Fact] void should_keep_the_attribute_without_a_reason_bare() => Concept("InvoiceId").Attributes.ShouldBeEmpty();
    [Fact] void should_mark_the_command_identifier() => RegisterCommand.Properties.Single(_ => _.IsIdentifier).Name.ShouldEqual("invoiceId");
    [Fact] void should_leave_other_command_properties_unmarked() => RegisterCommand.Properties.Count(_ => _.IsIdentifier).ShouldEqual(1);
    [Fact] void should_parse_the_query_description() => ListInvoicesQuery.Description.ShouldEqual("Every invoice the caller may see, narrowed by status and customer");
    [Fact] void should_parse_the_context_sourced_query_parameter() => ((ContextExpressionSyntax)ListInvoicesQuery.Filters.Single(_ => _.Name == "tenantId").Source!).Path.ShouldEqual("tenant");
    [Fact] void should_leave_caller_supplied_query_parameters_without_a_source() => ListInvoicesQuery.Filters.Single(_ => _.Name == "status").Source.ShouldBeNull();
    [Fact] void should_parse_the_sql_performer() => LineItemsQuery.Performer!.Code!.Language.ShouldEqual("sql");
    [Fact] void should_parse_the_file_performer() => Query("InvoiceDashboard", "GetInvoiceSummary").Performer!.File!.Path.ShouldEqual("Queries/InvoiceSummaryPerformer.cs");
    [Fact] void should_parse_the_csharp_performer() => Query("InvoiceDashboard", "GetOverdueInvoices").Performer!.Code!.Language.ShouldEqual("csharp");
    [Fact] void should_parse_the_reaction_description() => Reconciler.Description.ShouldEqual("Matches settled payments against outstanding invoices and closes them out");
    [Fact] void should_parse_a_trigger_with_no_body() => (Reconciler.Triggers.First() is { File: null, Code: null, Description: null }).ShouldBeTrue();
    [Fact] void should_parse_a_trigger_described_without_code() => Reconciler.Triggers.Last().Description.ShouldEqual("Re-checks whether a late payment has since arrived");
    [Fact] void should_parse_a_schedule_trigger() => ((ScheduleTriggerSourceSyntax)Chaser.Triggers.Single().Source).Time.ShouldEqual(new TimeOnly(8, 0));
    [Fact] void should_parse_an_interval_trigger() => ((IntervalTriggerSourceSyntax)DirectorySync.Triggers.First().Source).Unit.ShouldEqual(IntervalUnit.Minutes);
    [Fact] void should_parse_a_declared_trigger() => ((NamedTriggerSourceSyntax)DirectorySync.Triggers.Last().Source).Name.ShouldEqual("DirectoryChanged");
    [Fact] void should_parse_the_values_a_trigger_hands_the_reaction() => DirectorySync.Triggers.Last().Data.Select(_ => _.Name).ShouldContainOnly("entry", "changedAt");
    [Fact] void should_parse_the_trigger_declaration() => _result.Value!.Triggers!.Single().Data.Select(_ => _.Name).ShouldContainOnly("entry", "changedAt");
    [Fact] void should_parse_the_tenant_context_mapping() => ContextMapping("registeredFor").Path.ShouldEqual("tenant");
    [Fact] void should_parse_the_caused_by_context_mapping() => ContextMapping("registeredByOn").Path.ShouldEqual("causedBy.subject");
    [Fact] void should_parse_the_causation_context_mapping() => ((ContextExpressionSyntax)Slice("CancelInvoice").Commands.Single().Produces.First().Mappings.Single(_ => _.Property == "cancelledVia").Source).Path.ShouldEqual("causation.type");

    ConceptSyntax Concept(string name) => _result.Value!.Concepts.Single(_ => _.Name == name);

    TypeSyntax InvoiceLineType => _result.Value!.Types!.Single(_ => _.Name == "InvoiceLine");

    QuerySyntax ListInvoicesQuery => Query("InvoiceList", "ListInvoices");

    QuerySyntax LineItemsQuery => Query("InvoiceLineReport", "ListLineItems");

    ReactionSyntax Reconciler => Slice("ReconcilePayments").Reactions.Single();

    ReactionSyntax Chaser => Slice("ChaseOverdueInvoices").Reactions.Single();

    ReactionSyntax DirectorySync => Slice("SyncBillingDirectory").Reactions.Single();

    ContextExpressionSyntax ContextMapping(string property) =>
        (ContextExpressionSyntax)RegisterCommand.Produces.First().Mappings.Single(_ => _.Property == property).Source;

    QuerySyntax Query(string slice, string name) => Slice(slice).Queries.Single(_ => _.Name == name);

    IEnumerable<ValidationRuleSyntax> EmailConceptRules => _result.Value!.Concepts.Single(_ => _.Name == "EmailAddress")
        .Validations!.OfType<DeclarativeValidateSyntax>().Single().Rules;

    CommandSyntax RegisterCommand => Slice("RegisterInvoice").Commands.Single();

    EventSyntax RegisteredEvent => Slice("RegisterInvoice").Events.Single(_ => _.Name == "InvoiceRegistered");

    SpecificationSyntax FirstSpecification => Slice("RegisterInvoice").Specifications.First();

    SpecificationSyntax SecondSpecification => Slice("RegisterInvoice").Specifications.ElementAt(1);

    SpecificationSyntax ThirdSpecification => Slice("RegisterInvoice").Specifications.Last();

    SpecificationSyntax StatusSpecification => Slice("ChangeInvoiceStatus").Specifications.Single();

    SliceSyntax Slice(string name) => _result.Value!.Modules.Single().Features.SelectMany(_ => _.Slices).Single(_ => _.Name == name);
}
