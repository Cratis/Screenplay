// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Syntax.Serialization.for_SyntaxJson;

public partial class when_freezing_legacy_source_syntax_bytes
{
    static readonly HashSet<string> _featureVectors =
    [
        "scenarios",
        "query-caller-by",
        "projection-update-only",
        "design-system",
        "property-choices",

        "command-reads",
        "condition-arithmetic",
        "query-row-filters",
        "query-computed-fields",
        "query-calendars",
        "interval-constraints",
        "read-message",
        "state-policies",
        "policy-inputs",
        "narrowed-queries",
        "caller-identity",
        "audit-identity",
        "abilities",
        "ability-invocations",
        "graph-queries",
        "graph-foreach",
        "graph-collects",
        "projection-parity",
        "projection-unmatched-joins",
        "reaction-batches",
        "identity",
        "application-context",
        "reaction-identity",
        "reaction-event-source",
        "producerless-event-source",
        "declaration-descriptions",
        "purposes",
        "event-subject",
        "authoring-metadata",
        "compliance",
        "duplicate-compliance",
        "named-rule-intent",
        "java-inline",
        "described-handler",
        "specification-examples",
        "persona-callers",
        "personas-canvas",
        "users",
        "storylines",
        "free-screens",
        "specification-tables",
        "guarded-actions",
        "guarded-interactions",
        "no-events",
        "declared-dependencies",
        "reaction-refusals-redelivery",
        "specification-streams",
        "public-events",
        "provide",
        "availability",
        "public-events-admission",
        "event-translations",
        "read-model-keys",
        "removal-key-parts",
        "enum-member-numbers",
        "generation",
        "generation-rule-bodies",
        "imperative-validation-files",
        "quoted-file-paths",
        "query-validation",
        "template-references",
        "toolbar-buttons",
        "domain-canvases",
        "feature-toolbars",
        "acme-admissions",
        "acme-second-admissions",
        "typed-capture-keys",
        "anonymous-policies",
        "crm-sample",
        "ticketing-sample",
        "inventory-sample",
        "hr-sample",
        "projects-sample",
        "administration-sample",
        "approvals-sample",
        "orders-sample",
        "catalog-sample",
        "vendors-sample",
        "invoicing-blueprint-sample",
        "customer-portal-sample",
        "contracts-sample",
        "work-orders-sample",
        "bookings-sample",
        "clock-operands",
        "clock-value-offsets",
        "clock-mapping",
        "query-text-search",
        "query-tones",
        "default-locale",
        "platform",
        "event-source-capture-keys",
        "then-invokes",
        "lifecycles",
        "extension-references",
        "extension-components",
        "navigation-screen-targets",
        "rehearsals",
        "protected-stream-reads",
        "roles",
        "groups",
        "identity-authorization",
    ];

    [Fact]
    void should_preserve_the_complete_legacy_native_bytes_without_normalizing_values()
    {
        var root = Root();
        var folder = Path.Combine(root, "Source", "Screenplay", "Compiler", "Conformance");
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "manifest.json")));
        var compiler = new ScreenplayCompiler();
        var initializing = Environment.GetEnvironmentVariable("SCREENPLAY_INITIALIZE_LEGACY_SYNTAX_BYTES") == "1";
        var count = 0;
        foreach (var document in manifest.RootElement.GetProperty("documents").EnumerateArray())
        {
            var name = document.GetProperty("name").GetString();
            var source = File.ReadAllText(Path.Combine(root, document.GetProperty("path").GetString()));
            if (name is "invoicing-sample" or "invoicing-editor-sample")
            {
                // The current sample vectors and the audit-identity vector cover this v85 example.
                // Keep the earlier fixture-free source projection for the frozen syntax check.
                source = source
                    .Replace("        given identity\n          subject \"clerk-1\"\n          name \"Ada Clerk\"\n", string.Empty, StringComparison.Ordinal)
                    .Replace("          registeredBy  = \"Ada Clerk\"\n", string.Empty, StringComparison.Ordinal)
                    .Replace("          registeredBy = \"Ada Clerk\"\n", string.Empty, StringComparison.Ordinal)
                    .Replace("          cancelledBy = \"Ada Clerk\"\n", string.Empty, StringComparison.Ordinal)
                    .Replace("registeredBy   = $context.identity.name", "registeredBy   = $context.identity.id", StringComparison.Ordinal)
                    .Replace("cancelledBy  = $context.identity.name", "cancelledBy  = $context.identity.id", StringComparison.Ordinal);

                // The stream id prefix (#1429) is covered by the current sample vectors.
                source = source.Replace("    prefix \"invoice:\"\n", string.Empty, StringComparison.Ordinal);

                // The living sample no longer names a source type or stream it does not declare (#1656); still parse and protect the names.
                source = source.Replace(
                    "          eventSource\n          events InvoiceRegistered, InvoiceCancelled\n",
                    "          eventSource\n          sourceType Invoice\n          streamType Invoicing\n          streamId Primary\n          events InvoiceRegistered, InvoiceCancelled\n",
                    StringComparison.Ordinal);

                // The caller-sourced profile has its own conformance vector.
                var profile = source.IndexOf("    slice StateView CustomerProfile\n", StringComparison.Ordinal);
                var next = source.IndexOf("    // Another view with no events behind it", profile, StringComparison.Ordinal);
                source = source.Remove(profile, next - profile);

                // So does the policy that decides who may open it, which only that slice uses.
                var ownsProfile = source.IndexOf("policy OwnsBillingProfile\n", StringComparison.Ordinal);
                source = source.Remove(ownsProfile, source.IndexOf("policy IsAuditor\n", ownsProfile, StringComparison.Ordinal) - ownsProfile);

                // The time of day reminder (#1596) is covered by the current sample vectors.
                var reminder = source.IndexOf("      specification RejectingAReminderBeforeTheWorkingDay\n", StringComparison.Ordinal);
                var afterReminder = source.IndexOf("    // No screen: the row's 'Remind' hook", reminder, StringComparison.Ordinal);
                source = source.Remove(reminder, afterReminder - reminder)
                    .Replace("        remindAt       Time\n", string.Empty, StringComparison.Ordinal)
                    .Replace("          remindAt >= \"08:00\"                message \"Reminders are sent from 08:00\"\n", string.Empty, StringComparison.Ordinal)
                    .Replace("          remindAt = remindAt\n", string.Empty, StringComparison.Ordinal)
                    .Replace("          remindAt = \"09:30\"\n", string.Empty, StringComparison.Ordinal)
                    .Replace("        remindAt Time optional\n", string.Empty, StringComparison.Ordinal);

                // The presence test on an overdue note (#1622) is covered by the current sample vectors.
                var noteSpecifications = source.IndexOf("      specification MarkingAnInvoiceOverdueWithANote\n", StringComparison.Ordinal);
                var afterNoteSpecifications = source.IndexOf("      specification RefusingToCancelThroughAStatusChange\n", noteSpecifications, StringComparison.Ordinal);
                source = source.Remove(noteSpecifications, afterNoteSpecifications - noteSpecifications)
                    .Replace("        produces when status == \"overdue\" and note != null\n          InvoiceOverdueNoteRecorded\n            for invoiceId\n            note = note\n\n", string.Empty, StringComparison.Ordinal)
                    .Replace("      event InvoiceOverdueNoteRecorded\n        note String\n\n", string.Empty, StringComparison.Ordinal);

                // The living balance handler is pinned in the v82 and current conformance vectors.
                source = source.Replace("from PaymentRecorded key invoiceId update only", "from PaymentRecorded key invoiceId", StringComparison.Ordinal);

                // Unmatched join-only events have their own conformance vector; the frozen SystemActivity predates them.
                source = source
                    .Replace("        lastInvoicePaidAt DateTime optional\n", string.Empty, StringComparison.Ordinal)
                    .Replace("          include unmatched joins\n", string.Empty, StringComparison.Ordinal)
                    .Replace("        join existingInvoiceActivity on sourceId\n          with InvoicePaid\n            lastInvoicePaidAt = paidAt\n", string.Empty, StringComparison.Ordinal);

                // The living sample no longer calls a host-language function for total; still parse and protect the legacy mapping.
                const string dueDateMapping = "          dueDate        = dueDate";
                source = source
                    .Replace(dueDateMapping, dueDateMapping + "\n          total          = lines.sum(l => l.quantity * l.unitPrice)", StringComparison.Ordinal)
                    .Replace("        total          Money optional", "        total          Money", StringComparison.Ordinal)
                    .Replace("require group \"FinanceTeam\" or claim \"department\"", "require claim \"department\"", StringComparison.Ordinal)
                    .Replace("claim \"groups\" = \"FinanceTeam\"", "claim \"department\" = \"Finance\"", StringComparison.Ordinal)
                    .Replace("            appliedByDepartment = $identity.department\n", string.Empty, StringComparison.Ordinal)
                    .Replace("          appliedByDepartment String optional\n", string.Empty, StringComparison.Ordinal)
                    .Replace("            appliedByDepartment = \"Finance\"\n", string.Empty, StringComparison.Ordinal);
            }
            if (name == "operations")
            {
                // The current vector asserts a reachable event. Keep the original legacy assertion frozen here.
                source = source.Replace("        then Registered\n          contact.recipient = \"Ada\"", "        then Compensated\n          operation = \"legacy assertion\"", StringComparison.Ordinal);
            }
            var parsed = compiler.Parse(source).Value;

            // New feature vectors have their own full conformance assertions, not a pre-feature baseline.
            // Route and refusal fixtures use Legacy mode so their own admission diagnostics are not masked by #285.
            if (_featureVectors.Contains(name) || parsed.SourceOptions != SourceOptions.Legacy || name.StartsWith("source-stream", StringComparison.Ordinal)) continue;

            // Main added route members with transport defaults. Project only those additive empty defaults
            // out of pre-route fixtures; numeric tokens and every previously modeled byte stay untouched.
            // Invoicing is a living sample. Its v7, policy-negation, examples, pre-input navigation and
            // guarded actions have full shared vectors; project only those additions out of frozen legacy bytes.
            var legacy = name switch
            {
                "invoicing-sample" or "invoicing-editor-sample" => WithoutSampleTagExpectations(WithoutSampleProjectionParity(WithoutSampleTextRules(WithoutSampleRoutesAndKeys(WithoutGuardedSampleAction(WithoutSampleAdditions(WithoutSampleExamples(WithoutSamplePlacement(parsed)))))))),
                "library-sample" => WithoutLibraryForms(given.legacy_library_action_subjects.Without(parsed)),
                _ => parsed
            };

            // Both living Invoicing samples converted their batch handler to result v2. Their v35/sample specs
            // protect the new body; this projection restores that one body from each frozen vector.
            if (name == "invoicing-sample" || name == "invoicing-editor-sample") legacy = WithLegacyBatchBody(legacy, folder, name);

            // Numbered members have a new conformance vector. Strip only the living samples' new pins
            // from the pre-numbering baseline; every old name, value and numeric token stays protected.
            if (name == "library-sample" || name == "invoicing-sample" || name == "invoicing-editor-sample")
            {
                legacy = legacy with { Concepts = legacy.Concepts.Select(concept => concept with { ValueNumbers = null }) };
            }

            // Library now declares atomic reaction batches (#771); that member has its own conformance vector.
            if (name == "library-sample") legacy = WithoutLibraryClock(legacy with { ReactionProductionMode = null });

            if (name == "invoicing-sample" || name == "invoicing-editor-sample")
            {
                // Newly demonstrated classifications have their own conformance vector. Preserve the
                // baseline for every existing concept, rather than rewriting protected historical bytes.
                // Agent exposure is pinned by the current sample vectors and agents specs, not the pre-feature baseline.
                legacy = legacy with { Agents = null, StateMachines = [], Workflows = [], Identity = null, ReactionProductionMode = null, CommandReadMode = null, Concepts = legacy.Concepts.Where(concept => concept.Name != "BillingApiKey" && concept.Name != "MedicalBillingNote" && concept.Name != "FraudConvictionNote") };
            }

            if (name == "invoicing" || name == "invoicing-sample" || name == "invoicing-editor-sample") legacy = WithoutSampleDependencies(legacy, name == "invoicing");
            if (name == "invoicing-sample" || name == "invoicing-editor-sample") legacy = WithoutSampleAvailability(WithoutSampleGraphs(legacy));
            if (name == "invoicing-sample" || name == "invoicing-editor-sample") legacy = WithoutSampleSystemConfiguration(legacy);
            if (name == "invoicing-sample" || name == "invoicing-editor-sample")
            {
                legacy = WithoutSampleReadMessages(RestoreLegacyPaymentRequirement(legacy));
                legacy = WithoutSampleProtectedPaymentRead(legacy);
            }

            if (name is "invoicing-sample" or "invoicing-editor-sample") legacy = WithoutSampleFixedRowFilters(legacy with { Context = null });
            if (name is "invoicing-sample" or "invoicing-editor-sample") legacy = WithoutSampleIntervals(legacy);
            if (name == "invoicing-sample" || name == "invoicing-editor-sample") legacy = WithoutSampleMembershipFilters(WithoutSampleScreenDataAdditions(legacy));

            // Screen visuals and slice placements have their own conformance vector; the frozen bytes predate them.
            if (name == "invoicing-sample" || name == "invoicing-editor-sample") legacy = WithoutVisualsAndPlacements(legacy);

            // Free screens, shapes and adoptions have their own conformance vector (free-screens); the frozen bytes predate them.
            if (name == "invoicing-sample" || name == "invoicing-editor-sample") legacy = WithoutFreeScreens(legacy);

            // Template categories (PLAY0720) have their own conformance vector; the frozen bytes predate them.
            legacy = WithoutTemplateCategories(legacy);

            // Slot roles and modifiers (Screenplay 6) are new members the living samples demonstrate; the frozen bytes predate them.
            // So do outlets: Screenplay 6 moved a slot's 'contributes <Point>' into an outlet, which has its own vectors.
            legacy = WithoutSlotRoles(legacy);

            // Report-only metadata has its own conformance vector. Keep existing event metadata
            // protected, and project only the newly supported owners out of pre-metadata bytes.
            var json = SyntaxJson.Serialize(WithoutNewAuthoringMetadata(legacy));
            var text = WithoutRuleIntent(json, json.GetRawText())
                .Replace(",\"runsAs\":null", string.Empty, StringComparison.Ordinal)
                .Replace(",\"eventSources\":[]", string.Empty, StringComparison.Ordinal)
                .Replace(",\"stream\":null", string.Empty, StringComparison.Ordinal)
                .Replace(",\"noStream\":null", string.Empty, StringComparison.Ordinal)
                .Replace(",\"streamCandidates\":[]", string.Empty, StringComparison.Ordinal)
                .Replace(",\"templates\":[]", string.Empty, StringComparison.Ordinal)
                .Replace(",\"parameters\":[],\"route\":null", string.Empty, StringComparison.Ordinal)
                .Replace(",\"columnMode\":\"Unspecified\",\"columns\":[]", string.Empty, StringComparison.Ordinal)
                .Replace(",\"generationMode\":\"Unspecified\",\"layout\":null", string.Empty, StringComparison.Ordinal)
                .Replace(",\"icons\":[]", string.Empty, StringComparison.Ordinal)
                .Replace(",\"category\":null", string.Empty, StringComparison.Ordinal)
                .Replace(",\"templateType\":null", string.Empty, StringComparison.Ordinal)
                .Replace(",\"exposes\":[]", string.Empty, StringComparison.Ordinal)
                .Replace(",\"recursiveSlots\":[]", string.Empty, StringComparison.Ordinal)
                .Replace(",\"sampleDataPacks\":[]", string.Empty, StringComparison.Ordinal)
                .Replace(",\"sampleData\":null", string.Empty, StringComparison.Ordinal)
                .Replace("\"appearance\":null,", string.Empty, StringComparison.Ordinal)
                .Replace("\"identity\":null,", string.Empty, StringComparison.Ordinal)
                .Replace(",\"newScreenTemplate\":null", string.Empty, StringComparison.Ordinal)
                .Replace("],\"root\":null,\"theme\"", "],\"theme\"", StringComparison.Ordinal)
                .Replace("],\"root\":null}", "]}", StringComparison.Ordinal);

            // Only the two living samples author the additive no-event assertion. Its own conformance
            // vector protects it; removing that member here keeps all pre-feature bytes frozen.
            if (name == "invoicing-sample" || name == "invoicing-editor-sample")
            {
                text = ExternalServiceSample().Replace(ExternalSinkSample().Replace(text, string.Empty), string.Empty);

                // The legacy capture reads its list the way it always did; response, paging and pages are additive settings with their own specs.
                text = text.Replace(",{\"kind\":\"CaptureSourceSettingSyntax\",\"name\":\"response\",\"value\":\"data.items\"}", string.Empty, StringComparison.Ordinal)
                    .Replace(",{\"kind\":\"CaptureSourceSettingSyntax\",\"name\":\"paging\",\"value\":\"token meta.cursor as after\"}", string.Empty, StringComparison.Ordinal)
                    .Replace(",{\"kind\":\"CaptureSourceSettingSyntax\",\"name\":\"pages\",\"value\":\"20\"}", string.Empty, StringComparison.Ordinal);
                text = text.Replace(",\"thenNoEvents\":true", string.Empty, StringComparison.Ordinal)
                    .Replace(",\"isSubject\":true", string.Empty, StringComparison.Ordinal)

                    // The named sink is additive realization metadata with its own conformance vector and specs.
                    .Replace(",\"sink\":\"Reporting\"", string.Empty, StringComparison.Ordinal)
                    .Replace(",\"sink\":\"Ledger\"", string.Empty, StringComparison.Ordinal)
                    .Replace("\"sinks\":[{\"kind\":\"SinkSyntax\",\"name\":\"Reporting\",\"stores\":\"ReadModels\"}],", string.Empty, StringComparison.Ordinal)

                    // The samples now spell the caller as $identity, which has its own parser and printer specs;
                    // project it back to the $context.identity node it means so the pre-root bytes stay frozen.
                    .Replace(/*lang=json,strict*/ "{\"kind\":\"IdentityExpressionSyntax\",\"path\":\"userName\"}", /*lang=json,strict*/ "{\"kind\":\"ContextExpressionSyntax\",\"path\":\"identity.userName\"}", StringComparison.Ordinal)

                    // The samples no longer pass a value to a dialog template (PLAY1276); project the argument back so the frozen bytes hold.
                    .Replace("{\"kind\":\"OpenDialogActionSyntax\",\"arguments\":[],\"dialogTemplate\":\"CommandDialog\"", "{\"kind\":\"OpenDialogActionSyntax\",\"arguments\":[{\"kind\":\"InteractionArgumentSyntax\",\"binding\":\"item.invoiceId\",\"name\":\"invoiceId\"}],\"dialogTemplate\":\"CommandDialog\"", StringComparison.Ordinal);
            }

            // The samples demonstrate clock value offsets (#1228), which have their own conformance vector; the frozen bytes predate them.
            text = text.Replace("{\"kind\":\"PropertySyntax\",\"isGenerated\":false,\"isIdentifier\":false,\"name\":\"minimumPaymentDays\",\"type\":{\"kind\":\"TypeRefSyntax\",\"isCollection\":false,\"isOptional\":false,\"name\":\"Int\"}},", string.Empty, StringComparison.Ordinal);
            text = text.Replace("{\"kind\":\"FormFieldSyntax\",\"composeUsing\":null,\"from\":null,\"label\":\"Minimum days to pay\",\"property\":\"minimumPaymentDays\"},", string.Empty, StringComparison.Ordinal);
            text = ClockOffsetSampleMapping().Replace(text, string.Empty)
                .Replace("\"givenClock\":{\"kind\":\"SpecificationClockSyntax\",\"instant\":\"2026-11-30T12:00:00Z\"}", "\"givenClock\":null", StringComparison.Ordinal);

            // The samples name their shell with root template; the frozen bytes predate it and carry the same name as the legacy layout.
            text = LayoutShell().Replace(text, "\"layout\":\"$2\",$1");

            var actual = Encoding.UTF8.GetBytes(text);
            var path = Path.Combine(folder, "LegacySyntax", document.GetProperty("name").GetString() + ".json");
            if (initializing && !File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, actual);
            }

            // The frozen bytes carry the slot member Screenplay 6 removed; project it out of them, not into the compiler.
            var expected = Encoding.UTF8.GetBytes(RemovedSlotContribution().Replace(File.ReadAllText(path), string.Empty));
            var difference = expected.Zip(actual).TakeWhile(pair => pair.First == pair.Second).Count();
            Assert.True(expected.SequenceEqual(actual), $"Legacy syntax bytes changed for '{name}' at byte {difference}. Expected: {Encoding.UTF8.GetString(expected.AsSpan(difference, Math.Min(200, expected.Length - difference)))}. Actual: {Encoding.UTF8.GetString(actual.AsSpan(difference, Math.Min(200, actual.Length - difference)))}.");
            count++;
        }

        count.ShouldEqual(18);
        Assert.False(initializing, "Review the new protected bytes and rerun without SCREENPLAY_INITIALIZE_LEGACY_SYNTAX_BYTES. Existing baselines are never overwritten.");
    }

    static ApplicationSyntax WithLegacyBatchBody(ApplicationSyntax application, string folder, string name)
    {
        using var frozen = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "LegacySyntax", name + ".json")));
        var module = frozen.RootElement.GetProperty("modules").EnumerateArray().Single(node => node.GetProperty("name").GetString() == "Invoicing");
        var feature = module.GetProperty("features").EnumerateArray().Single(node => node.GetProperty("name").GetString() == "InvoiceManagement");
        var slice = feature.GetProperty("slices").EnumerateArray().Single(node => node.GetProperty("name").GetString() == "ProcessInvoiceBatch");
        var command = slice.GetProperty("commands").EnumerateArray().Single(node => node.GetProperty("name").GetString() == "ProcessInvoiceBatch");
        var body = command.GetProperty("handler").GetProperty("code").GetProperty("code").GetString();
        return application with { Modules = application.Modules.Select(value => WithLegacyBatchBody(value, body)) };
    }

    static ModuleSyntax WithLegacyBatchBody(ModuleSyntax module, string body) => module.Name == "Invoicing" ? module with
    {
        Features = module.Features.Select(feature => WithLegacyBatchBody(feature, body))
    } : module;

    static FeatureSyntax WithLegacyBatchBody(FeatureSyntax feature, string body) => feature.Name == "InvoiceManagement" ? feature with
    {
        Slices = feature.Slices.Select(slice => WithLegacyBatchBody(slice, body))
    } : feature;

    static SliceSyntax WithLegacyBatchBody(SliceSyntax slice, string body) => slice.Name == "ProcessInvoiceBatch" ? slice with
    {
        Commands = slice.Commands.Select(command => WithLegacyBatchBody(command, body))
    } : slice;

    static CommandSyntax WithLegacyBatchBody(CommandSyntax command, string body) => command.Name == "ProcessInvoiceBatch" ? command with
    {
        Handler = command.Handler with { Code = command.Handler.Code with { Code = body }, PossibleEvents = null }
    } : command;

    // The external service the sample stores a read model in is additive realization metadata with its own specs.
    [GeneratedRegex("""\,\{"kind":"SinkSyntax","external":\{[^}]*\},"name":"Ledger","stores":"ReadModels"\}""", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ExternalSinkSample();

    [GeneratedRegex("""\"services\":\[\{"kind":"ServiceSyntax".*?"protocol":"Http"\}\],""", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ExternalServiceSample();

    [GeneratedRegex("""\{"kind":"PropertyMappingSyntax","property":"minimumPaymentDays","source":\{"kind":"LiteralExpressionSyntax","value":\d+\}\},?""", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ClockOffsetSampleMapping();

    [GeneratedRegex("\"layout\":null,(\"name\":\"[^\"]*\",\"packages\":\\[[^\\]]*\\],\"platforms\":\\[[^\\]]*\\]),\"root\":\\{\"kind\":\"RootTemplateSyntax\",\"blueprint\":null,\"name\":\"([^\"]*)\",\"options\":\\[\\],\"version\":null\\}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LayoutShell();

    static ApplicationSyntax WithoutTemplateCategories(ApplicationSyntax application) => application with
    {
        Layouts = application.Layouts?.Select(layout => layout with { Category = null }),
        Modules = application.Modules.Select(module => module with
        {
            ScreenTemplates = module.ScreenTemplates.Select(template => template with { Category = null }),
            DialogTemplates = module.DialogTemplates?.Select(template => template with { Category = null })
        })
    };

    [GeneratedRegex("\"contributes\":(?:null|\"\\w+\"),", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RemovedSlotContribution();

    static ApplicationSyntax WithoutSlotRoles(ApplicationSyntax application)
    {
        static IEnumerable<SlotSyntax> Plain(IEnumerable<SlotSyntax> slots) =>
            slots.Select(slot => slot with { Role = null, Routed = false, RoutedBy = null, Primary = false, Optional = false }).ToArray();

        return application with
        {
            Layouts = application.Layouts?.Select(layout => layout with { Slots = Plain(layout.Slots) }).ToArray(),
            Modules = application.Modules.Select(module => module with
            {
                ScreenTemplates = module.ScreenTemplates.Select(template => template with { Slots = Plain(template.Slots), Outlets = [] }).ToArray(),
                DialogTemplates = module.DialogTemplates?.Select(template => template with { Slots = Plain(template.Slots), Outlets = [] }).ToArray(),
                Contributions = module.Contributions?.Where(contribution => !contribution.Items.Any()).ToArray(),
                Features = module.Features.Select(WithoutOutlets).ToArray()
            }).ToArray()
        };
    }

    static FeatureSyntax WithoutOutlets(FeatureSyntax feature) => feature with
    {
        Outlets = [],
        Contributions = feature.Contributions?.Where(contribution => !contribution.Items.Any()).ToArray(),
        Features = feature.Features.Select(WithoutOutlets).ToArray(),
        Slices = feature.Slices.Select(slice => slice with { Screens = slice.Screens.Select(screen => screen with { Outlets = [] }).ToArray() }).ToArray()
    };

    static ApplicationSyntax WithoutNewAuthoringMetadata(ApplicationSyntax application) => application with
    {
        Onboarding = null,
        Platform = null,
        Purposes = [],
        StickyNotes = [],
        Seeds = application.Seeds?.Select(seed => seed with { Name = null, X = null, Y = null }),
        Personas = application.Personas?.Select(persona => persona with { Goals = [], X = null, Y = null, Width = null, Height = null }),
        Policies = application.Policies.Select(policy => policy with { Description = null }),
        Concepts = application.Concepts.Select(concept => concept with
        {
            Description = null,
            Generation = null,
            Attributes = concept.Attributes.Select(attribute => attribute with { Reason = LegacyReason(concept.Name, attribute.Name, attribute.Reason) })
        }),
        UiProfiles = application.UiProfiles?.Select(profile => profile with { Icons = [] }),
        Layouts = application.Layouts?.Select(layout => layout with { Outlets = [] }),
        Modules = application.Modules.Select(module => module with
        {
            Outlets = [],
            Documentation = null,
            Purposes = [],
            Forms = module.Forms?.Select(form => form with { Description = null }),
            Features = module.Features.Select(WithoutNewAuthoringMetadata)
        })
    };

    // Toolbar buttons have their own conformance vector; project them out of the pre-button bytes.
    static ScreenDirectiveSyntax WithoutToolbarButtons(ScreenDirectiveSyntax directive) => directive is ScreenToolbarSyntax toolbar ? toolbar with { Buttons = [] } : directive;

    // Restore only the living sample's moved processing prose; current conformance covers its new text.
    static string? LegacyReason(string concept, string marker, string? reason) => (concept, marker, reason) switch
    {
        ("PersonName", "pii", "The name identifies the person to contact about an invoice.") => "The name of the person to contact about an invoice. Needed to reach them about billing; lawful basis: contract performance. Lives under the customer's subject and is erasable with their key.",
        ("BankAccount", "pii", "A refund payout account identifies sole-proprietor customers.") => "Refund payout account. Remits money back to the customer; lawful basis: contract performance / legal obligation. Personal only for sole-proprietor customers.",
        ("EmailAddress", "pii", "The billing contact address identifies the customer's contact.") => "Billing contact address. Delivers invoices and payment reminders; lawful basis: contract performance. Under the customer's subject, erasable with their key.",
        _ => reason
    };

    static FeatureSyntax WithoutNewAuthoringMetadata(FeatureSyntax feature) => feature with
    {
        Documentation = null,
        Purposes = [],
        Features = feature.Features.Select(WithoutNewAuthoringMetadata),
        Slices = feature.Slices.Select(slice => slice with
        {
            Documentation = null,
            Purposes = [],
            Constraints = slice.Constraints.Select(constraint => constraint with { Description = null }),
            Projections = slice.Projections.Select(projection => projection with { Description = null }),
            Screens = slice.Screens.Select(screen => screen with { Description = null, Directives = screen.Directives.Select(WithoutToolbarButtons) }),
            Commands = slice.Commands.Select(command => command with { Documentation = null }),
            ReadModels = (slice.ReadModels ?? []).Select(readModel => readModel with { Documentation = null }),
            Reactions = slice.Reactions.Select(reaction => reaction with { Documentation = null, RunsAs = null }),
            Specifications = slice.Specifications.Select(specification => specification with { Description = null })
        })
    };

    // Dependency declarations are covered by the shared vectors. Restore the embedded fixture's
    // former single-feature layout here rather than rewriting its protected pre-dependency bytes.
    static ApplicationSyntax WithoutSampleDependencies(ApplicationSyntax application, bool embedded) => application with
    {
        Modules = application.Modules.Select(module => module with
        {
            Features = module.Features.Where(feature => !embedded || feature.Name != "Payments").Select(feature => feature with
            {
                DependsOn = [],
                Slices = embedded && feature.Name == "InvoiceManagement"
                    ? feature.Slices.Concat(module.Features.Single(candidate => candidate.Name == "Payments").Slices)
                    : feature.Slices
            })
        })
    };

    // Graphs have their own conformance vector. Drop the slices that declare them from the frozen pre-graph bytes.
    static ApplicationSyntax WithoutFreeScreens(ApplicationSyntax application) => application with
    {
        Shapes = [],
        Screens = [],
        Storylines = application.Storylines.Select(storyline => storyline with { Steps = storyline.Steps.Where(step => step.Target != "InvoiceOverview") }),
        SampleDataPacks = application.SampleDataPacks.Select(pack => pack with { Sets = pack.Sets.Where(set => set.Shape != "InvoiceSummary") }),
        Modules = application.Modules.Select(module => module with { Screens = [], Features = module.Features.Select(WithoutFreeScreens) })
    };

    static FeatureSyntax WithoutFreeScreens(FeatureSyntax feature) => feature with
    {
        Screens = [],
        Slices = feature.Slices.Select(slice => slice with { UsedScreens = [] }),
        Features = feature.Features.Select(WithoutFreeScreens)
    };

    static ApplicationSyntax WithoutVisualsAndPlacements(ApplicationSyntax application) => application with
    {
        Modules = application.Modules.Select(module => module with { Features = module.Features.Select(WithoutVisualsAndPlacements) })
    };

    static FeatureSyntax WithoutVisualsAndPlacements(FeatureSyntax feature) => feature with
    {
        Slices = feature.Slices.Select(slice => slice with { Placements = [], Screens = slice.Screens.Select(screen => screen with { Visuals = [] }) }),
        Features = feature.Features.Select(WithoutVisualsAndPlacements)
    };

    // A read's refusal message (#1211) has the read-message shared vector; the frozen bytes predate it.
    static ApplicationSyntax WithoutSampleReadMessages(ApplicationSyntax application) => application with
    {
        Modules = application.Modules.Select(module => module with { Features = module.Features.Select(WithoutReadMessages) })
    };

    static FeatureSyntax WithoutReadMessages(FeatureSyntax feature) => feature with
    {
        Slices = feature.Slices.Select(slice => slice with
        {
            Commands = slice.Commands.Select(command => command with { Reads = command.Reads?.Select(read => read with { Message = null }) })
        }),
        Features = feature.Features.Select(WithoutReadMessages)
    };

    // Reverse payment (#805) is covered by the current sample vectors; the frozen bytes predate it.
    static ApplicationSyntax WithoutSampleProtectedPaymentRead(ApplicationSyntax application) => application with
    {
        Modules = application.Modules.Select(module => module.Name == "Invoicing" ? module with
        {
            Features = module.Features.Select(feature => feature.Name == "Payments" ? feature with
            {
                Slices = feature.Slices.Select(slice => slice.Name == "RecordPayment" ? WithoutProtectedPaymentRead(slice) : slice)
            } : feature)
        } : module)
    };

    static SliceSyntax WithoutProtectedPaymentRead(SliceSyntax slice) => slice with
    {
        Commands = slice.Commands.Where(command => command.Name != "ReversePayment"),
        ReadModels = slice.ReadModels?.Where(model => model.Name != "RecordedPayment"),
        Projections = slice.Projections.Where(projection => projection.Name != "RecordedPayments"),
        Specifications = slice.Specifications.Where(specification => specification.Name != "ReversingARecordedPayment"),
        Screens = slice.Screens.Select(screen => screen.Name == "RecordPaymentScreen" ? screen with
        {
            Directives = screen.Directives.Select(directive => directive is ScreenTemplateReferenceSyntax template && template.Name == "CommandDialog" ? template with
            {
                Slots = template.Slots.Select(slot => slot.Name == "actions" ? slot with
                {
                    Directives = slot.Directives.Where(action => action is not ScreenActionSyntax commandAction || commandAction.Command != "ReversePayment")
                } : slot)
            } : directive)
        } : screen)
    };

    // These slices were added in v73; the ledger retains the sample before interval rules.
    static ApplicationSyntax WithoutSampleIntervals(ApplicationSyntax application) => application with
    {
        Modules = application.Modules.Select(module => module with { Features = module.Features.Select(WithoutIntervals) })
    };

    static FeatureSyntax WithoutIntervals(FeatureSyntax feature) => feature with
    {
        Slices = feature.Slices.Where(slice => !slice.Constraints.OfType<IntervalConstraintSyntax>().Any()),
        Features = feature.Features.Select(WithoutIntervals)
    };

    // This query was added in v71; the legacy sample did not expose it.
    static ApplicationSyntax WithoutSampleFixedRowFilters(ApplicationSyntax application) => application with
    {
        Modules = application.Modules.Select(module => module with { Features = module.Features.Select(WithoutFixedRowFilters) })
    };

    static FeatureSyntax WithoutFixedRowFilters(FeatureSyntax feature) => feature with
    {
        Slices = feature.Slices.Select(slice => slice with
        {
            Queries = slice.Queries.Where(query => !query.RowFilters.Any()),
            Specifications = slice.Specifications.Where(specification => specification.Name is not ("InvoiceBecomesOverdueAtLocalMidnight" or "ListOverdueInvoicesAtTheAccountantsMidnight" or "IncludeInvoicesAtTheDormancyCutoff"))
        }),
        Features = feature.Features.Select(WithoutFixedRowFilters)
    };

    // The condition-arithmetic vector protects the new requirement; restore its equivalent legacy comparison here.
    static ApplicationSyntax RestoreLegacyPaymentRequirement(ApplicationSyntax application) => application with
    {
        Modules = application.Modules.Select(module => module with { Features = module.Features.Select(RestoreLegacyPaymentRequirement) })
    };

    static FeatureSyntax RestoreLegacyPaymentRequirement(FeatureSyntax feature) => feature with
    {
        Slices = feature.Slices.Select(slice => slice with
        {
            Commands = slice.Commands.Select(command => command.Name == "RecordPayment" ? RestoreLegacyPaymentRequirement(command) : command)
        }),
        Features = feature.Features.Select(RestoreLegacyPaymentRequirement)
    };

    static CommandSyntax RestoreLegacyPaymentRequirement(CommandSyntax command) => command with
    {
        Validations = command.Validations.Select(validation => validation is DeclarativeValidateSyntax validate
            ? validate with
            {
                Requirements = validate.Requirements?.Select(requirement =>
                    requirement.Condition is ComparisonConditionSyntax { Left: "balance.outstanding - amount", LeftExpression: ArithmeticExpressionSyntax } comparison
                        ? requirement with { Condition = new ComparisonConditionSyntax("amount", ComparisonOperator.LessThanOrEqual, new PathExpressionSyntax("balance.outstanding", comparison.Location), comparison.Location) }
                        : requirement)
            }
            : validation)
    };

    static ApplicationSyntax WithoutSampleMembershipFilters(ApplicationSyntax application) => application with
    {
        Modules = application.Modules.Select(module => module with { Features = module.Features.Select(WithoutMembershipFilters) })
    };

    static FeatureSyntax WithoutMembershipFilters(FeatureSyntax feature) => feature with
    {
        Slices = feature.Slices.Select(slice => slice with
        {
            Queries = slice.Queries.Where(query => query.Name != "FindInvoicesByQuantity"),
            Specifications = slice.Specifications.Where(specification => specification.Name != "FindingAnInvoiceByLineQuantity")
        }),
        Features = feature.Features.Select(WithoutMembershipFilters)
    };

    // A screen title bound to its own item data (#1210) has parser, printer, binder and conformance specs; the frozen bytes predate it.
    static ApplicationSyntax WithoutSampleScreenDataAdditions(ApplicationSyntax application) => application with
    {
        Modules = application.Modules.Select(module => module with { Features = module.Features.Select(WithoutScreenDataAdditions) })
    };

    static FeatureSyntax WithoutScreenDataAdditions(FeatureSyntax feature) => feature with
    {
        Slices = feature.Slices.Select(slice => slice with
        {
            Screens = slice.Screens.Select(screen => screen with
            {
                Directives = screen.Directives.Where(directive => directive is not ScreenTitleSyntax { Binding: not null })
                    .Select(directive => directive is ScreenDataSyntax data ? data with { Filters = [] } : directive)
            })
        }),
        Features = feature.Features.Select(WithoutScreenDataAdditions)
    };

    // System settings, secrets and activation (#1254) have shared vectors; the mail system the sample gained with them is projected out.
    static ApplicationSyntax WithoutSampleSystemConfiguration(ApplicationSyntax application) => application with
    {
        Secrets = [],
        Systems = application.Systems.Where(system => system.Name != "Mailer")
    };

    // Audiences, availabilities, rehearsals, roles, groups, available gates and provided values have their own parser, printer, binder and conformance specs; the frozen bytes predate them.
    static ApplicationSyntax WithoutSampleAvailability(ApplicationSyntax application) => application with
    {
        Audiences = [],
        Availabilities = [],
        Rehearsals = [],
        Roles = [],
        Groups = [],
        Provides = [],
        Personas = application.Personas.Select(persona => persona with { Audiences = [] }),
        Modules = application.Modules.Select(module => module with
        {
            Available = [],
            Provides = [],
            Features = module.Features.Select(WithoutAvailableFeature)
        })
    };

    static FeatureSyntax WithoutAvailableFeature(FeatureSyntax feature) => feature with
    {
        Available = [],
        Provides = [],
        Slices = feature.Slices.Select(slice => slice with
        {
            Available = [],
            Provides = [],
            Queries = slice.Queries.Select(query => query with { Available = [] }),
            Screens = slice.Screens.Select(screen => screen with { Directives = screen.Directives.Select(WithoutElementGates) })
        }),
        Features = feature.Features.Select(WithoutAvailableFeature)
    };

    // Gates on screen actions and data have their own parser, printer, binder and conformance specs; the frozen bytes predate them.
    static ScreenDirectiveSyntax WithoutElementGates(ScreenDirectiveSyntax directive) => directive switch
    {
        ScreenDataSyntax data => data with { Available = [] },
        ScreenActionSyntax action => action with { Available = [] },
        _ => directive
    };

    static ApplicationSyntax WithoutSampleGraphs(ApplicationSyntax application) => application with
    {
        Modules = application.Modules.Select(module => module with { Features = module.Features.Select(WithoutGraphSlices) })
    };

    static FeatureSyntax WithoutGraphSlices(FeatureSyntax feature) => feature with
    {
        // The ability-invoking automation has its own parser, printer, binder and conformance specs; the frozen bytes predate it.
        Slices = feature.Slices.Where(slice => !slice.Graphs.Any() && !slice.GraphProjections.Any() && slice.Name != "CapturePaymentsWithGateway"),
        Features = feature.Features.Select(WithoutGraphSlices)
    };

    // Only the living Invoicing samples reach this projection. Dedicated text-rule specs protect
    // their new rules; every prior rule, requirement, message and severity stays frozen here.
    static ApplicationSyntax WithoutSampleTextRules(ApplicationSyntax application) => application with
    {
        Concepts = application.Concepts.Select(concept => concept with
        {
            // BankAccount's additive file-backed body is protected by current shared conformance.
            Validations = concept.Validations?.Where(validation => concept.Name != "BankAccount" || validation is not FileValidateSyntax { File.Path: "Validations/BankAccount.cs" }).SelectMany(WithoutNewTextRuleBlock)
        })
    };

    static IEnumerable<ValidateSyntax> WithoutNewTextRuleBlock(ValidateSyntax validation)
    {
        if (validation is not DeclarativeValidateSyntax block || !block.Rules.Any(rule => IsTextRule(rule.Rule))) return [validation];
        var retained = block.Rules.Where(rule => !IsTextRule(rule.Rule)).ToArray();

        return retained.Length == 0 && !(block.Requirements ?? []).Any()
            ? []
            : [block with { Rules = retained }];
    }

    static bool IsTextRule(ValidationRuleKind kind) => kind is
        ValidationRuleKind.Contains or ValidationRuleKind.NotContains or ValidationRuleKind.StartsWith or ValidationRuleKind.EndsWith;

    static ApplicationSyntax WithoutSampleExamples(ApplicationSyntax application)
    {
        var expanded = SpecificationExamples.Expand(application);
        expanded.Diagnostics.ShouldBeEmpty();

        return application with
        {
            Modules = application.Modules.Select(module => module with
            {
                Features = module.Features.Select(feature => feature with
                {
                    Slices = feature.Slices.Select(slice => slice.Name == "RegisterInvoice" ? slice with
                    {
                        Examples = [],
                        Specifications = slice.Specifications.Select(specification => specification.When?.CommandType == "AcmeInvoice" ? specification with
                        {
                            When = expanded.Specifications.Single(item => ReferenceEquals(item.Authored, specification)).Effective.When with
                            {
                                CommandType = "RegisterInvoice",
                                InlineProperty = null,
                                Values = expanded.Specifications.Single(item => ReferenceEquals(item.Authored, specification)).Effective.When.Values.OrderBy(value => slice.Commands.Single(command => command.Name == "RegisterInvoice").Properties.Select(property => property.Name).ToList().IndexOf(value.Property))
                            }
                        } : specification)
                    } : slice)
                })
            })
        };
    }

    // Current shared vectors cover these named additions. Restore only their pre-feature
    // counterparts in the living sample; every other serialized member remains protected.
    static ApplicationSyntax WithoutSampleRoutesAndKeys(ApplicationSyntax application) => application with
    {
        EventSources = application.EventSources.Where(source => source.Name != "Payment"),
        Modules = application.Modules.Select(module => module.Name == "Invoicing" ? module with
        {
            Features = module.Features.Select(WithoutSampleRoutesAndKeys)
        } : module)
    };

    static FeatureSyntax WithoutSampleRoutesAndKeys(FeatureSyntax feature) => feature with
    {
        Features = feature.Features.Select(WithoutSampleRoutesAndKeys),
        Slices = feature.Slices.Select(WithoutSampleRecoverySpecifications).Select(slice => slice.Name switch
        {
            "InvoiceList" => slice with
            {
                ReadModels = slice.ReadModels.Select(model => model.Name == "InvoiceListReadModel" ? model with
                {
                    Properties = model.Properties.Select(property => property.Name == "invoiceId" ? property with { IsKey = false } : property)
                } : model)
            },
            "TagInvoice" => slice with
            {
                Specifications = slice.Specifications.Select(specification => specification.Name == "TaggingAnInvoice" ? specification with
                {
                    ThenEvents = specification.ThenEvents.Select(@event => @event.EventType == "InvoiceTagged" ? @event with { NoStream = null } : @event)
                } : specification)
            },
            "RecordPayment" => slice with
            {
                ReadModels = slice.ReadModels.Where(model => model.Name is not ("InvoicePaymentMethodTotals" or "PaymentAuditReadModel")),
                Reducers = slice.Reducers.Where(reducer => reducer.Name != "PaymentAudit"),

                // Flat-key projection admission has current shared vectors; preserve the pre-feature sample.
                Projections = slice.Projections.Where(projection => projection.Name != "InvoicePaymentMethodTotals"),
                Queries = slice.Queries.Where(query => query.Name != "ListInvoicePaymentMethodTotals"),
                Commands = slice.Commands.Select(command => command.Name == "RecordPayment" ? command with
                {
                    Stream = null,
                    Reads = command.Reads.Where(read => read.ReadModel != "InvoicePaymentMethodTotals"),
                    Produces = command.Produces.Select(production => production.Event == "CashPaymentRecorded" ? production with { Stream = null } : production)
                } : command),
                Specifications = slice.Specifications.Where(specification => specification.Name is not ("AuditingACashPayment" or "KeepingPaymentMethodsSeparate"))
                    .Select(specification => specification.Name == "RecordingACardPayment" ? specification with
                    {
                        ThenEvents = specification.ThenEvents.Select(@event => @event.EventType == "PaymentRecorded" ? @event with { Stream = null } : @event)
                    } : specification)
            },
            "ReconcilePayments" => slice with
            {
                Events = slice.Events.Where(@event => @event.Name != "PaymentReconciliationRefused"),
                Reactions = slice.Reactions.Select(reaction => reaction.Name == "PaymentReconciler" ? reaction with
                {
                    From = null,
                    Triggers = reaction.Triggers.Select(trigger => trigger with
                    {
                        Invokes = trigger.Invokes?.Select(invocation => invocation with { OnRefused = [] })
                    })
                } : reaction)
            },
            _ => slice
        })
    };

    // Current shared vectors cover these v17/v18 assertions; keep the pre-feature source bytes frozen.
    static SliceSyntax WithoutSampleRecoverySpecifications(SliceSyntax slice) => slice.Name switch
    {
        "ReconcilePayments" => slice with
        {
            Specifications = slice.Specifications.Where(specification => specification.Name != "IgnoringAZeroValuePayment")
        },
        "ChaseOverdueInvoices" => slice with
        {
            Specifications = slice.Specifications.Where(specification => specification.Name != "RecoveringAnUndeliveredOverdueReminder")
        },
        "ExchangeRates" => slice with
        {
            Specifications = slice.Specifications.Where(specification => specification.Name != "RejectingAnIncompleteCurrencyCode")
        },
        _ => slice
    };

    // Screenplay 6 placement (Cratis/Screenplay#1178) - fits, pickers, slots that show a selection, the routed and docked slots of
    // the List template and the slice only a hook issues - has its own parser, printer and compiler specs; the frozen bytes predate it.
    // Set once and the children sort (decision 0150) have their own parser, printer, conformance and
    // evaluator specs; the frozen bytes predate them, so the invoice details slice is restored to its pre-feature shape.
    static ApplicationSyntax WithoutSampleProjectionParity(ApplicationSyntax application) => application with
    {
        Modules = application.Modules.Select(module => module with { Features = module.Features.Select(WithoutProjectionParity).ToArray() }).ToArray()
    };

    static FeatureSyntax WithoutProjectionParity(FeatureSyntax feature) => feature with
    {
        Features = feature.Features.Select(WithoutProjectionParity).ToArray(),
        Slices = feature.Slices.Select(slice => slice.Name != "InvoiceDetails" ? slice : slice with
        {
            ReadModels = slice.ReadModels.Select(readModel => readModel with
            {
                Properties = readModel.Properties.Where(property => property.Name != "firstSentAt").ToArray()
            }).ToArray(),
            Projections = slice.Projections.Select(projection => projection with
            {
                Blocks = projection.Blocks
                    .Select(block => block switch
                    {
                        Projections.FromSyntax handler => handler with { Mappings = handler.Mappings.Where(mapping => mapping is not Projections.SetOnceMappingSyntax).ToArray() },
                        Projections.ChildrenSyntax children => children with { Ordering = null },
                        _ => block
                    }).ToArray()
            }).ToArray(),
            Specifications = slice.Specifications.Select(specification => specification with
            {
                ThenReadModels = specification.ThenReadModels?.Select(readModel => readModel with
                {
                    Properties = readModel.Properties.Where(property => property.Property != "firstSentAt").ToArray()
                }).ToArray()
            }).ToArray()
        }).ToArray()
    };

    // Current shared vectors cover tag expectations; keep the pre-feature source bytes frozen.
    static ApplicationSyntax WithoutSampleTagExpectations(ApplicationSyntax application) => application with
    {
        Modules = application.Modules.Select(module => module with { Features = module.Features.Select(WithoutTagExpectations).ToArray() }).ToArray()
    };

    static FeatureSyntax WithoutTagExpectations(FeatureSyntax feature) => feature with
    {
        Features = feature.Features.Select(WithoutTagExpectations).ToArray(),
        Slices = feature.Slices.Select(slice => slice with
        {
            Events = slice.Events.Select(@event => @event.Name == "DeferredPaymentInvoiceRegistered" ? @event with { Tags = null } : @event).ToArray(),
            Commands = slice.Commands.Select(command => command with
            {
                Produces = command.Produces.Select(production => production.Event == "DeferredPaymentInvoiceRegistered" ? production with { Tags = null } : production).ToArray()
            }).ToArray(),
            Specifications = slice.Specifications.Select(specification => specification with
            {
                ThenEvents = specification.ThenEvents.Select(@event => @event with { Tags = [], NoTags = null }).ToArray()
            }).ToArray()
        }).ToArray()
    };

    static ApplicationSyntax WithoutSamplePlacement(ApplicationSyntax application) => application with
    {
        Modules = application.Modules.Select(module => module with
        {
            ScreenTemplates = module.ScreenTemplates.Select(template => template.Name == "List"
                ? template with { Slots = template.Slots.Where(slot => slot.Name is not ("detail" or "activity")).ToArray() }
                : template).ToArray(),
            Forms = module.Forms?.Select(form => form with { Fields = form.Fields.Select(field => field with { Choices = null }).ToArray() }).ToArray(),
            Features = module.Features.Select(WithoutPlacement).ToArray()
        }).ToArray()
    };

    static FeatureSyntax WithoutPlacement(FeatureSyntax feature) => feature with
    {
        Features = feature.Features.Select(WithoutPlacement).ToArray(),
        Slices = feature.Slices.Where(slice => slice.Name != "SendInvoiceReminder").Select(slice => slice with
        {
            Screens = slice.Screens.Select(screen => screen with
            {
                Fits = [],
                Directives = screen.Directives.Select(directive => directive is ScreenTemplateReferenceSyntax template
                    ? template with { Slots = template.Slots.Where(filled => !filled.Directives.Any() || filled.Directives.Any(inner => inner is not ScreenShowSyntax)).ToArray() }
                    : directive).ToArray()
            }).ToArray()
        }).ToArray()
    };

    static ApplicationSyntax WithoutSampleAdditions(ApplicationSyntax application) => application with
    {
        // Sample data has its own parser, printer and compiler specs; the frozen bytes predate it.
        SampleDataPacks = [],

        // Storylines have their own parser, printer, compiler and conformance specs; the frozen bytes predate them.
        Storylines = [],

        // Systems with abilities have their own parser, printer, binder and conformance specs; the frozen bytes predate them.
        Systems = [],

        // The root template, appearance and new screen default have their own parser, printer and compiler specs;
        // the frozen bytes predate them and spell the shell the legacy way, as a layout.
        UiProfiles = application.UiProfiles?.Select(profile => profile with { SampleData = null, Layout = profile.Layout ?? profile.Root?.Name, Root = null, Identity = null, Appearance = null, NewScreenTemplate = null }),
        Exposures = [],
        InstanceContributions = [],

        // The design system and the themes that implement it have their own parser, printer, compiler and conformance specs;
        // the frozen bytes predate them and carry themes that only declare the packages they are compatible with.
        DesignSystems = [],
        Themes = application.Themes?.Select(theme => theme with { Implements = null, Palette = [], Values = [], ModeValues = [] }),

        // Query validation has a current shared vector; preserve CurrencyCode's pre-rule baseline here.
        Concepts = application.Concepts.Where(concept => concept.Name is not ("InvoiceReceiptId" or "InvoiceRef" or "TicketNumber" or "TenantOrderId"))
            .Select(concept => concept.Name == "CurrencyCode" ? concept with { Validations = [] } : concept),

        // The anonymous policy, its persona and the public module have their own conformance vector (decision 0103).
        Policies = application.Policies.Where(policy => policy.Name is not ("IsPerson" or "Anyone")),
        Personas = application.Personas.Where(persona => persona.Name is not ("InvoiceDraftCreator" or "Visitor")).Select(persona => persona with { Policies = persona.Policies.Where(policy => policy != "IsPerson") }),
        Modules = application.Modules.Where(module => module.Name != "PublicVerification").Select(module => module with
        {
            Authorize = module.Authorize is { Requirement: PolicyReferenceSyntax reference } authorize && reference.Name == "IsPerson"
                ? authorize with { Requirement = reference with { Name = "IsAuthenticated" } }
                : module.Authorize,

            // Screen composition has its own round-trip and corpus specs; the frozen bytes predate it.
            ScreenTemplates = module.ScreenTemplates.Select(WithoutComposition),
            Contributions = module.Contributions?.Select(WithoutNavigationItem),

            // The samples-policy coverage spec protects TagInvoiceForm's newly restored item population.
            // The passive read model example (#1129) has its own conformance vector; keep it out of the frozen bytes.
            Forms = module.Forms?.Where(form => form.Name != "TagInvoiceForm" && form.Name != "ReserveInvoiceNumberForm").Select(form =>
                (form.Name == "RecordPaymentForm" ? form with { Populate = new FormPopulateFromItemSyntax(form.Location) } : form) with
                {
                    ColumnMode = FormColumnMode.Unspecified,
                    GenerationMode = FormGenerationMode.Unspecified,
                    Columns = [],
                    Layout = null
                }),
            Features = module.Features.Where(feature => feature.Name != "InvoiceReservations").Select(feature => feature.Name == "InvoiceManagement" ? feature with
            {
                // Shared vectors cover both new slices; retain every pre-feature sample byte here.
                Slices = feature.Slices.Where(slice => slice.Name != "StartInvoiceDraft" && slice.Name != "ApplyLateFee").Select(slice => slice.Name switch
                {
                    "CancelInvoice" => WithoutSampleRefundDeadline(slice),
                    "InvoiceList" => WithoutSampleSearchAndTone(slice),
                    "RegisterInvoice" => slice with
                    {
                        // The living sample's continuation response has a current shared syntax vector.
                        // Keep the pre-response sample bytes frozen rather than rewriting its baseline.
                        Commands = slice.Commands.Select(command => command.Name == "RegisterInvoice" ? command with
                        {
                            Response = null,

                            // Chronological date rules have current shared vectors. Omit only the new ledger
                            // rule from frozen bytes; retain the existing dueDate > today rule unchanged.
                            Validations = command.Validations.Select(validation => validation is DeclarativeValidateSyntax block ? block with
                            {
                                Rules = block.Rules.Where(rule => rule is not
                                {
                                    Property: "dueDate",
                                    Rule: ValidationRuleKind.GreaterThanOrEqual,
                                    Value: LiteralExpressionSyntax { Value: "2020-01-01" },
                                    Message: "Due date must not predate the invoicing ledger"
                                }),

                                // The shared vectors do not model command requirements. Omit only the new nil-customer requirement.
                                Requirements = block.Requirements?.Where(requirement => requirement.Message != "A customer is required" && requirement.Message != "The due date must allow the stated payment window")
                            } : validation)
                        } : command),
                        Specifications = slice.Specifications.Where(specification => specification.Name != "RejectingAServiceRegisteringAnInvoice")
                    },
                    _ => slice
                })
            } : feature).Select(WithoutPublicationSlice).Select(WithoutTranslationDirectionAndSplit).Select(feature => feature with
            {
                Contributions = feature.Contributions?.Select(WithoutNavigationItem),
                Slices = feature.Slices.Select(slice => slice with
                {
                    Screens = slice.Screens.Select(screen => screen with { Directives = WithoutSampleInputNavigation(RestoreCollectionsToolbar(WithoutSampleRowMenuActions(screen))), Contributions = [] })
                })
            })
        })
    };

    // Clock mappings have a current shared vector. Keep the sample's original refund event payload frozen.
    static SliceSyntax WithoutSampleRefundDeadline(SliceSyntax slice) => slice with
    {
        Commands = slice.Commands.Select(command => command.Name == "CancelInvoice" ? command with
        {
            Response = null,
            Produces = command.Produces.Select(production => production.Event == "InvoiceRefundRequested"
                ? production with { Mappings = production.Mappings.Where(mapping => mapping.Property != "refundDueBy") }
                : production)
        } : command),
        Events = slice.Events.Select(@event => @event.Name == "InvoiceRefundRequested"
            ? @event with { Properties = @event.Properties.Where(property => property.Name != "refundDueBy") }
            : @event),
        Specifications = slice.Specifications.Select(specification => specification.Name == "CancellingAnInvoiceWithARefund" ? specification with
        {
            ThenReturns = null,
            ThenEvents = specification.ThenEvents.Select(@event => @event.EventType == "InvoiceRefundRequested"
                ? @event with { Values = @event.Values.Where(value => value.Property != "refundDueBy") }
                : @event)
        } : specification)
    };

    // Search and tones have current shared vectors. Remove only the additions to the legacy invoice list.
    static SliceSyntax WithoutSampleSearchAndTone(SliceSyntax slice) => slice with
    {
        Queries = slice.Queries.Select(query => query.Name == "ListInvoices" ? query with
        {
            Filters = query.Filters.Where(filter => filter.Name != "search"),
            Tones = query.Tones.Where(tone => tone.Field != "dueState")
        } : query),
        Specifications = slice.Specifications.Where(specification => specification.Name is not (
            "ClassifyAnInvoiceOnItsDueDate" or "ReclassifyAnInvoiceAtLocalMidnight" or
            "FindInvoiceByNumber" or "ListInvoicesWithEmptySearch" or "ExcludeInvoicesThatDoNotMatch")),
        Screens = slice.Screens.Select(screen => screen.Name == "InvoiceList" ? screen with
        {
            Directives = screen.Directives.Select(directive => directive is ScreenTemplateReferenceSyntax { Name: "List" } template ? template with
            {
                Slots = template.Slots.Select(slot => slot.Name == "items" ? slot with
                {
                    Directives = slot.Directives.Select(item => item is ScreenTableSyntax { Target: "InvoiceListReadModel" } table ? table with
                    {
                        Search = table.Search is { Query: "ListInvoices", Parameter: "search" } ? null : table.Search,
                        Columns = table.Columns.Where(column => column.Property != "dueState")
                    } : item)
                } : slot)
            } : directive)
        } : screen)
    };

    static ContributionSyntax WithoutNavigationItem(ContributionSyntax contribution) =>
        contribution with { Id = null, Icon = null, Presentation = null, Group = null, Destination = null };

    static ScreenTemplateSyntax WithoutComposition(ScreenTemplateSyntax template) => template with
    {
        DisplayName = null,
        Description = null,
        RestrictsScopes = false,
        Scopes = [],
        Content = [],
        Arrangement = template.Arrangement is { Root: { } root } arrangement ? arrangement with { Root = WithoutComposition(root) } : template.Arrangement
    };

    static ArrangementNodeSyntax WithoutComposition(ArrangementNodeSyntax node) => node switch
    {
        ArrangementContainerSyntax container => container with { Columns = null, Rows = null, Grow = null, Span = null, Children = [.. container.Children.Select(WithoutComposition)] },
        ArrangementSlotSyntax { GrowFactor: not null } slot => slot with { Grow = false, GrowFactor = null },
        _ => node
    };

    // The outbound publication slice has its own v9 conformance vector; omit it, wherever it nests, from the frozen bytes.
    static FeatureSyntax WithoutPublicationSlice(FeatureSyntax feature) => feature with
    {
        Slices = feature.Slices.Where(slice => slice.Name != "InvoiceSentPublication"),
        Features = feature.Features.Select(WithoutPublicationSlice)
    };

    // Explicit translation direction and the capture/reaction split of LegacyInvoiceSync have their own
    // conformance vectors. Drop the direction and fold MarkInvoicePaidFromLegacyPayment back into the
    // single Translate slice the frozen bytes describe, wherever the slices nest.
    static FeatureSyntax WithoutTranslationDirectionAndSplit(FeatureSyntax feature)
    {
        const string legacySync = "LegacyInvoiceSync";
        const string paymentTranslation = "MarkInvoicePaidFromLegacyPayment";
        var translation = feature.Slices.FirstOrDefault(slice => slice.Name == paymentTranslation);
        var slices = feature.Slices.Where(slice => slice.Name != paymentTranslation).Select(slice => string.Equals(slice.Name, "PaymentProviderSync", StringComparison.Ordinal) || string.Equals(slice.Name, legacySync, StringComparison.Ordinal) ? slice with { Direction = null } : slice);
        if (translation is not null)
        {
            slices = slices.Select(slice => slice.Name == legacySync ? RestoreLegacyPaymentTranslation(slice, translation) : slice);
        }

        return feature with
        {
            Slices = slices,
            Features = feature.Features.Select(WithoutTranslationDirectionAndSplit)
        };
    }

    // The payment translation's expectation was once the last step of the capture specification, and the
    // translation spec once sat after it; the reaction sat after the capture.
    static SliceSyntax RestoreLegacyPaymentTranslation(SliceSyntax capture, SliceSyntax translation)
    {
        var translated = translation.Specifications.First(specification => specification.Name == "TranslatingALegacyPayment");
        return capture with
        {
            Reactions = capture.Reactions.Concat(translation.Reactions),
            Specifications = capture.Specifications.Select(specification => specification.Name == "SeeingAnInvoicePaidInTheLegacySystem"
                ? specification with
                {
                    ThenEvents = specification.ThenEvents.Concat(translated.ThenEvents.Select(then => then with { For = specification.ThenEvents.First().For }))
                }
                : specification).Append(translated)
        };
    }

    // Current shared vectors protect the pre-input click paths. Reconstruct only the historical
    // action-navigation directives and omit the new draft entry point for the frozen legacy sample.
    static IEnumerable<ScreenDirectiveSyntax> WithoutSampleInputNavigation(IEnumerable<ScreenDirectiveSyntax> directives) =>
        directives.Where(directive => directive is not ScreenSectionSyntax { Name: "startInvoiceDraftInput" or "recordDuePaymentInput" or "recordOverduePaymentInput" or "invoiceLineDetailInput" } and not ScreenToolbarSyntax and not ScreenComponentSyntax).Select(directive => directive switch
        {
            ScreenSectionSyntax section when LegacyInputCommand(section.Name) is { } command =>
                new ScreenActionSyntax(command, section.Name == "registerInvoiceDashboardInput" ? "$strings.invoices.actions.newInvoice" : null, new ScreenNavigateSyntax(command + "Screen", null, section.Location), section.Location),
            ScreenSectionSyntax section => section with { Directives = WithoutSampleInputNavigation(section.Directives) },
            ScreenTableSyntax { Target: "lineItems" } table => table with { RowClick = new ScreenNavigateSyntax("InvoiceLineDetail", "lineNumber", table.Location) },

            // The living sample now guards editing by draft status; retain the pre-feature plain
            // action list only in frozen bytes. Current vectors and native interaction specs cover it.
            ScreenTableSyntax table => table with
            {
                Behaviors = table.Behaviors.Select(behavior => behavior with
                {
                    Bindings = behavior.Bindings.Select(binding => binding.Alternatives.Any() ? binding with
                    {
                        Actions = binding.Alternatives.First().Actions,
                        Alternatives = [],
                        Otherwise = null
                    } : binding)
                })
            },
            ScreenTemplateReferenceSyntax template => template with
            {
                Slots = template.Slots.Select(slot => slot with { Directives = WithoutSampleInputNavigation(slot.Directives) })
            },
            _ => directive
        });

    // The living sample demonstrates row-menu hints in its current shared vectors. The protected
    // historical bytes predate these two root actions; keep every older directive unchanged.
    static ScreenSyntax WithoutSampleRowMenuActions(ScreenSyntax screen) => screen.Name == "InvoiceList"
        ? screen with { Directives = screen.Directives.Where(directive => directive is not ScreenActionSyntax { Command: "TagInvoice" or "ChangeInvoiceStatus" }) }
        : screen;

    // Payments now start from the due/overdue rows. Restore only the former toolbar for the
    // frozen baseline; the current vectors protect identity-carrying rows and query population.
    static IEnumerable<ScreenDirectiveSyntax> RestoreCollectionsToolbar(ScreenSyntax screen) => screen.Name == "CollectionsBoard"
        ? screen.Directives.Select(directive => directive is ScreenTemplateReferenceSyntax template ? template with
        {
            Slots = new[]
            {
                new ScreenSlotSyntax("toolbar", [new ScreenActionSyntax("RecordPayment", null, new ScreenNavigateSyntax("RecordPaymentScreen", null, template.Location), template.Location)], template.Location)
            }.Concat(template.Slots)
        } : directive)
        : screen.Directives;

    static string? LegacyInputCommand(string section) => section switch
    {
        "registerInvoiceInput" or "registerInvoiceDashboardInput" => "RegisterInvoice",
        "changeInvoiceStatusInput" => "ChangeInvoiceStatus",
        "recordPaymentInput" => "RecordPayment",
        "processInvoiceBatchInput" => "ProcessInvoiceBatch",
        "archiveOldInvoicesInput" => "ArchiveOldInvoices",
        "cancelInvoiceInput" => "CancelInvoice",
        "tagInvoiceInput" => "TagInvoice",
        "updateBillingContactInput" => "UpdateBillingContact",
        "requestPaymentPlanInput" => "RequestPaymentPlan",
        _ => null
    };

    // Library's discovered command forms are protected by its current shared vector.
    // Keep its pre-completeness bytes frozen without rewriting the historical baseline.
    static ApplicationSyntax WithoutLibraryForms(ApplicationSyntax application) => application with
    {
        Modules = application.Modules.Select(module => module with
        {
            Forms = module.Forms?.Where(form => form.Name is not ("AddBookInput" or "BorrowBookInput" or "ReturnBookInput"))
        })
    };

    // The clock fixtures have their own ESM v37 vectors.
    static ApplicationSyntax WithoutLibraryClock(ApplicationSyntax application) => application with
    {
        TimeZone = null,
        Modules = application.Modules.Select(module => module with
        {
            Features = module.Features.Select(feature => feature with
            {
                Slices = feature.Slices.Select(slice => slice.Name == "BorrowBook" ? slice with
                {
                    Specifications = slice.Specifications.Where(specification => specification.Name != "RefusingALoanDueAtMidnightInOslo")
                        .Select(specification => specification with { GivenClock = null, GivenTimeZone = null })
                } : slice)
            })
        })
    };

    static ApplicationSyntax WithoutGuardedSampleAction(ApplicationSyntax application) => application with
    {
        Modules = application.Modules.Select(module => module with
        {
            Features = module.Features.Select(feature => feature.Name == "InvoiceManagement" ? feature with
            {
                Slices = feature.Slices.Select(slice => slice.Name == "CancelInvoice" ? slice with
                {
                    Screens = slice.Screens.Select(screen => screen.Name == "CancelInvoiceScreen" ? screen with
                    {
                        Directives = RestorePlainSampleAction(screen.Directives.Where(directive => directive is not ScreenDataSyntax))
                    } : screen)
                } : slice)
            } : feature)
        })
    };

    static IEnumerable<ScreenDirectiveSyntax> RestorePlainSampleAction(IEnumerable<ScreenDirectiveSyntax> directives) => directives.Select(directive => directive switch
    {
        ScreenGuardedActionSyntax { Label: "$strings.invoices.actions.cancel" } guarded => new ScreenActionSyntax("CancelInvoice", guarded.Label, guarded.Navigate, guarded.Location),
        ScreenSectionSyntax section => section with { Directives = RestorePlainSampleAction(section.Directives) },
        ScreenTemplateReferenceSyntax template => template with
        {
            Slots = template.Slots.Select(slot => slot with { Directives = RestorePlainSampleAction(slot.Directives) })
        },
        _ => directive
    });

    // The additive rule wrapper is protected by the named-rule corpus. Project it out only for these
    // pre-intent baselines, using raw slices so every numeric token and preexisting member stays untouched.
    static string WithoutRuleIntent(JsonElement node, string text)
    {
        if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in node.EnumerateArray()) text = WithoutRuleIntent(child, text);
        }
        else if (node.ValueKind == JsonValueKind.Object)
        {
            if (node.TryGetProperty("kind", out var kind) && kind.GetString() == nameof(ValidationRuleSyntax) && node.TryGetProperty("implementation", out var implementation))
            {
                var raw = node.GetRawText();
                text = text.Replace(raw, raw.Replace(",\"implementation\":" + implementation.GetRawText(), string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
            }
            foreach (var member in node.EnumerateObject()) text = WithoutRuleIntent(member.Value, text);
        }

        return text;
    }

    static string Root([CallerFilePath] string path = "")
    {
        var directory = Directory.GetParent(path);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "Documentation"))) directory = directory.Parent;

        return directory.FullName;
    }
}
