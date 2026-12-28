// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Contracts;

static class ContractAdmission
{
    internal const string Slice = "module M\n  feature F\n    slice StateChange S\n";
    internal const string Event = "      event Recorded\n        value String\n";
    internal const string Command = "      command Record\n        value String\n        produces Recorded\n          value = value\n";
    internal const string ReadModel = "      readmodel View\n        value String\n";
    internal const string Graph = "      graph G\n        node N\n          value String key\n";
    internal const string GraphProjection = "      projection P => graph G\n        node N\n          from Recorded key value\n";
    internal const string KeyedQuery = "      query ByValue => View optional\n        by value String\n";
    internal const string Projection = "      projection View => View\n        from Recorded\n          value = value\n";
    internal const string PersonaCallerContext = "policy Member\n  require authenticated and role \"member\"\npersona Accountant\n  policy Member\n" + Slice + Event + "      command Record\n        value String\n        authorize Member\n        produces Recorded\n          value = value\n";

    internal const string CompositeReadModelKeys = """
        module M
          feature F
            slice StateView S
              event Recorded
                first String
                second String
              event Removed
                first String
                second String
              readmodel Row
                first String key
                second String key
              query Find => Row optional
                by
                  first String
                  second String
              projection Rows => Row
                from Recorded
                  key
                    first = first
                    second = second
                remove with Removed
                  key
                    first = first
                    second = second
        """;

    internal const string CommandDateComparisons = """
        module M
          feature F
            slice StateChange S
              command Record
                id String identifier
                start DateTime
                end DateTime
                day Date
                validate
                  require end >= start
                  end >= "2026-01-01T01:00:00+01:00"
                  day >= "2026-01-01"
                produces when day > "2026-01-01"
                  Recorded
                    for id
              event Recorded
        """;

    internal const string CommandUuidComparisons = """
        concept MemberId : Uuid
        module M
          feature F
            slice StateChange S
              command Record
                id String identifier
                requestedBy MemberId
                approvedBy MemberId
                raw Uuid
                validate
                  require approvedBy != requestedBy
                  require raw == "3f2504e0-4f89-41d3-9a0c-0305e82c3301"
                produces when requestedBy == raw
                  Recorded
                    for id
              event Recorded
        """;

    internal const string AcmeAdmissions = """
        concept Money : Decimal
          validate
            decimals <= 2
        concept OrderId : Uuid
        concept MovementId : Uuid
        module M
          feature F
            slice StateChange S
              event Recorded
                amount Money
                movementId MovementId
              command Record
                id String identifier
                orderId OrderId
                amount Money
                produces Recorded
                  for id
                  amount = amount
                  movementId = orderId
            slice StateView T
              readmodel Total
                id String key
                total Money optional
              query Find => Total optional
                by id String
              projection Build => Total
                from Recorded
                  add total by amount * 2
        """;

    internal const string AcmeSecondAdmissions = """
        concept ShipmentId : Uuid
        module M
          feature F
            slice StateChange S
              command Place
                orderId String identifier
                productId String
                produces Placed
                  for orderId
                  orderId = orderId
                produces Reserved
                  for productId
                  productId = productId
              event Placed
                orderId String
              event Reserved
                productId String
            slice Automation A
              event Confirmed
                orderId String
              event Created
                shipmentId ShipmentId
              command Create
                shipmentId ShipmentId generated identifier
                produces Created
                  for shipmentId
                  shipmentId = shipmentId
              reaction R
                when Confirmed
                  orderId
                  invokes Create
              specification Pinned
                given generated Create.shipmentId = "11111111-1111-4111-8111-111111111111"
                when append Confirmed
                  orderId = "o1"
                then Created
                  for "11111111-1111-4111-8111-111111111111"
                  shipmentId = "11111111-1111-4111-8111-111111111111"
        """;

    internal const string Lifecycles = """
        module M
          feature F
            slice StateChange S
              command Place
                orderId String identifier
                produces Placed
                  for orderId
                  orderId = orderId
              event Placed
                orderId String
              command Pay
                orderId String identifier
                produces Paid
                  for orderId
              event Paid
            slice StateView V
              readmodel Order
                orderId String key
                status String
              projection Build => Order
                no automap
                from Placed
                  status = "placed"
                from Paid
                  status = "paid"
        statemachine Lifecycle
          follows Order
          state Placed initial
            on Paid -> Done
          state Done final
        """;

    internal const string Workflows = Lifecycles + "\n" + """
        workflow Process
          for Order
          trigger on Placed
            -> Charge
          action Charge sends Pay
        """;

    internal const string AnonymousPolicies = """
        policy Anyone
          require anonymous
        module M
          feature F
            slice StateChange S
              command Register
                authorize Anyone
                id String identifier
                produces Registered
                  for id
                  id = id
              event Registered
                id String
              specification RegisteringNeedsNoCaller
                when Register
                  id = "r1"
                then Registered
                  id = "r1"
        """;

    internal const string ProtectedReads = """
        command reads protected
        module M
          feature F
            slice StateChange Write
              event Recorded
                value String
              event Removed
              command Update
                id String identifier
                reads View by id
                validate
                  require View.value != ""
                produces Recorded
                  for id
                  value = View.value
            slice StateView Lookup
              readmodel View
                id String key
                value String
              projection Build => View
                from Recorded
                  id = $eventSourceId
                  value = value
                remove with Removed
              query Get => View optional
                by id String
        """;

    internal const string PlatformBaseline = "policy Staff\n  require role \"Staff\"\nmodule M\n  authorize Staff\n  feature F\n    slice StateChange S\n" + Event + Command +
        "agents\n  tokens personal\n  command M.F.S.Record\n    scope write\n    description \"Record a value\"\n";

    // Sources describe observable grammar forms, never expected admission, diagnostic or version facts.
    // Every published condition is a binding result for one of these sources, not a prose promise.
    internal static readonly Probe[] Probes =
    [
        new("agents", "agents\n  tokens personal\n", [Slice + Event + Command + "agents\n  tokens personal\n  command M.F.S.Record\n    scope write\n    description \"Record a value\"\n"], Baseline: string.Empty, VariantBaselines: [Slice + Event + Command]),
        new("platform", "platform standard\n" + PlatformBaseline, Baseline: PlatformBaseline),
        new("authentication", "authentication\n  provider GitHub\n"),
        new("onboarding", "authentication\n  provider GitHub\nonboarding\n  signup open creates tenant\n", Baseline: "authentication\n  provider GitHub\n"),
        new(
            "identity",
            "identity\n  department String from claim \"department\"\n",
            ["identity\n  department String from claim \"department\"\n" + Slice + Event + Command.Replace("value = value", "value = $identity.department", StringComparison.Ordinal)],
            Baseline: string.Empty,
            VariantBaselines: [Slice + Event + Command]),
        new("behavior", "behavior B\n  parameter command\n"),
        new("concept", "concept Value : String\n", ["concept Id : Uuid\n  generate uuidv7\n", "concept Code : String\n  generate nanoid\n", "concept InviteCode : String\n  generate nanoid\n  validate\n    matches \"^[A-Za-z0-9_-]{21}$\"\n", "concept Preview : String\n  generate pattern \"ORD-#{7}\"\n", "concept Ticket : Int\n  generate random 1..9\n", "concept Ref : String\n  validate checksum luhn\n", "concept Ref : String\n  validate\n    contains \"A\"\n    not contains \"B\"\n    starts with \"A\"\n    ends with \"A\"\n", "concept Ref : String\n  generate rule Make\n    ```csharp\n    return value;\n    ```\n", "concept Reserved : String\n  generate sequence\n", "concept Status : Enum\n  draft = 1\n  issued = 4\n", "concept Status : Enum\n  draft = 0\n  issued = 1\n", "concept Value : String\n  description \"Value intent\"\n", "concept Value : String pii\n  pii reason \"Personal data\"\n", "concept Value : String pii\n  pii special health\n  pii criminal\n", "concept Value : String secret\n  secret scope namespace\n", "concept Value : String pii secret\n", "concept Value : String\n  validate csharp\n    ```csharp\n    return true;\n    ```\n"]),
        new("direction", Slice.Replace("StateChange", "Translate", StringComparison.Ordinal) + "      direction inbound\n"),
        new("domain", "domain Example\n"),
        new("eventsource", "concept Id : Uuid\neventsource Record\n  identifier Id\n"),
        new("exposure", "layout Shell\n  content\nexposure for Shell\n  property header.title\n", Baseline: "layout Shell\n  content\n"),
        new("example", Slice + Event + Command + "      example Input : Record\n        value = \"test\"\n      specification Example\n        when Input\n        then Recorded\n          value = \"test\"\n"),
        new("instance", "module M\n  screen template Shell\n    body\nexposure for Shell\n  property header.title\ninstance Shell\n  set header.title = \"Home\"\n", Baseline: "module M\n  screen template Shell\n    body\nexposure for Shell\n  property header.title\n"),
        new("import", "import \"imported.play\"\n", ["import Example\n"], Imported: "concept Value : String\n"),
        new("layout", "layout Shell\n  content\n"),
        new("module", Slice),
        new("numbers", "numbers exact\n"),
        new("default", "default locale nb\n", Baseline: string.Empty),
        new("context", "context\n  businessTimeZone time zone\n"),
        new("time", "time zone \"Europe/Oslo\"\n", ["time zone configurable default \"Europe/Oslo\"\n"]),
        new("audience", "audience Plus\n", Baseline: string.Empty),
        new("availability", "audience Plus\navailability Sold\n  for Plus\n", Baseline: "audience Plus\n"),
        new("available", "audience Plus\nmodule M\n  available for Plus\n", Baseline: "audience Plus\nmodule M\n"),
        new("rehearsal", "audience Plus\nrehearsal Staging\n  grants Plus\n", ["audience Plus\npolicy Allowed\n  require authenticated\nrehearsal Staging\n  available for Plus\n  authorize Allowed\n  overrides narrow for Plus\n    authorize Allowed\n"], Baseline: "audience Plus\n", VariantBaselines: ["audience Plus\npolicy Allowed\n  require authenticated\n"]),
        new("negated audience", "audience Plus\naudience Incident\nmodule M\n  available for Plus and not Incident\n", Baseline: "audience Plus\naudience Incident\nmodule M\n  available for Plus\n"),
        new("element gate", "audience Plus\n" + Slice + Event + Command + "      screen Input\n        action Record\n          available for Plus\n", Baseline: "audience Plus\n" + Slice + Event + Command + "      screen Input\n        action Record\n"),
        new("role", "role Maintainer\n  carries Member\nrole Member\n", ["role Operator\n  description \"Keeps the service running\"\n  carries cratis-identity:access-administrator\n  operator only\n"], Baseline: string.Empty, VariantBaselines: [string.Empty]),
        new("group", "group Finance\n  description \"Works in finance\"\n", ["policy Staff\n  require group \"partner:Finance\"\n"], Baseline: string.Empty, VariantBaselines: [string.Empty]),
        new("persona", "persona Person\n"),
        new("user", "persona Person\nuser ada \"Ada\" as Person\n", Baseline: "persona Person\n"),
        new("storyline", "module M\nstoryline Journey \"A journey\"\n  module M \"Start here\"\n", Baseline: "module M\n"),
        new("shape", "shape Invoice\n  number String\n", Baseline: string.Empty),
        new("sink", "sink Reporting for readmodels\n" + Slice + Event + ReadModel.Replace("      readmodel View\n", "      readmodel View\n        sink Reporting\n", StringComparison.Ordinal) + Projection + KeyedQuery, Baseline: Slice + Event + ReadModel + Projection + KeyedQuery),
        new("service", "service Ledger http\n  allow writes\n  operation Put upsert PUT /rows/{key}\n  operation Get read GET /rows/{key}\nsink Reporting for readmodels\n  external Ledger\n    upsert Put\n    read Get\n    replay none\n" + Slice + Event + ReadModel.Replace("      readmodel View\n", "      readmodel View\n        sink Reporting\n", StringComparison.Ordinal) + Projection + KeyedQuery, Baseline: Slice + Event + ReadModel + Projection + KeyedQuery),
        new("policy", "policy Allowed\n  require authenticated\n", ["policy Allowed\n  description \"Policy intent\"\n  require authenticated\n", "policy Allowed\n  require not authenticated\n", "policy Allowed\n  require anonymous\n", "policy Allowed\n  ```csharp\n  return true;\n  ```\n"]),
        new("public", Slice + "      public event Recorded\n        value String\n"),
        new("provide", "provide region String from host\n", [Slice.Replace("module M\n", "module M\n  provide region String from host\n", StringComparison.Ordinal)], Baseline: string.Empty),
        new("purpose", "purpose Billing\n  basis contract\n" + Slice.Replace("module M\n", "module M\n  purpose Billing\n", StringComparison.Ordinal), Baseline: Slice),
        new("shows", Slice + Event + "    slice StateView V\n      shows event Recorded\n", Baseline: Slice + Event),
        new("seed", Slice + Event + "seed\n  for \"test\"\n    Recorded\n      value = \"test\"\n"),
        new("sticky", "persona Person\nsticky note on personas\n  description \"A note\"\n  position 10 20\n", Baseline: "persona Person\n"),
        new("system", "system External\n"),
        new("secret", "secret Key\nsystem External\n  setting key from secret Key\n", Baseline: "system External\n"),
        new("extension", "system External\n  extension \"ghcr.io/cratis/extension\" version 1\n", Baseline: "system External\n"),
        new("setting", "system External\n  setting retries = 3\n", Baseline: "system External\n"),
        new("activation", "system External\n  activation on demand idle after 10 minutes\n", Baseline: "system External\n"),
        new("statemachine", Lifecycles),
        new("workflow", Workflows),
        new("template", "layout Shell\n  content\ntemplate Shell\n", Baseline: "layout Shell\n  content\n"),
        new("theme", "theme Theme\n  compatible with Cratis.Components\n"),
        new("design", "design system Design\n  modes light\n  default theme Theme\n  tokens\n    color\n      surface\ntheme Theme\n  implements Design\n  light\n    color.surface = \"#FFFFFF\"\n"),
        new("sample", Slice + ReadModel + "sample data Demo\n  shape View\n    row\n      value = \"test\"\n"),
        new("trigger", "trigger Changed\n  value String\n"),
        new("type", "type Value\n  value String\n"),
        new("ui", "layout Shell\n  content\nui profile Web\n  target platform web\n  layout Shell\n"),
        new("feature", Slice),
        new("scenario", Slice + Event + Command + "    scenario Journey\n      step Start\n        when Record\n          value = \"test\"\n        then Recorded\n          value = \"test\"\n"),
        new("step", Slice + Event + Command + "    scenario Journey\n      step Start\n        when Record\n          value = \"test\"\n        then Recorded\n          value = \"test\"\n"),
        new("slice", Slice, [Slice.Replace("StateChange", "StateView", StringComparison.Ordinal), Slice.Replace("StateChange", "Automation", StringComparison.Ordinal), Slice.Replace("StateChange", "Translate", StringComparison.Ordinal)]),
        new(
            "capture",
            Slice.Replace("StateChange", "Translate", StringComparison.Ordinal) + Event + "      capture Source\n        key id\n        append Recorded\n          value = $.value\n",
            ["import Outside.Arrived from \"store\"\n" + Slice.Replace("StateChange", "Translate", StringComparison.Ordinal) + "      direction inbound\n" + Event + "      capture Source\n        source events\n          from Arrived\n        key id\n        append Recorded\n          value = $.value\n"]),
        new(
            "command",
            Slice + Event + Command,
            [
                "command reads protected\n",
                ProtectedReads,
                Slice + Event + Command.Replace("value String", "value String\n        validate\n          value rule BeUnique", StringComparison.Ordinal),
                Slice + Event + Command + "        handler\n          implementation\n            hint \"Choose the payload\"\n",
                Slice + Event + "      command Record\n        id String identifier\n        handler\n          may produce\n            Recorded for id\n          implementation\n",
                Slice + "      command Record\n        value String\n        returns value\n        handler\n          implementation\n",
                Slice + Event + Command.Replace("produces Recorded\n          value = value", "produces when value == \"test\"\n          Recorded\n            value = value", StringComparison.Ordinal) + "        handler\n          implementation\n",
                Slice + Event + Command.Replace("value String", "value String\n        id Uuid identifier", StringComparison.Ordinal).Replace("value = value", "for id\n          value = value", StringComparison.Ordinal),
                "concept Id : Uuid\n" + Slice + "      command Record\n        id Id generated\n",
                "concept Id : Uuid\n" + Slice + "      command Record\n        id Id\n        returns id\n",
                "eventsource Account\n  identifier String\n  stream Archive\n" + Slice + "      command Record\n        id String identifier\n        produces event Recorded\n          stream Account.Archive\n",
                "system Outside\n" + Slice + "      operation External\n        uses Outside\n        execute\n          implementation\n            hint \"External work\"\n      command Run\n        produces External\n",
                CommandDateComparisons,
                CommandDateComparisons.Replace("end >= start", "end >= today", StringComparison.Ordinal),
                CommandUuidComparisons,
                CommandUuidComparisons.Replace("approvedBy != requestedBy", "approvedBy < requestedBy", StringComparison.Ordinal),
                CommandUuidComparisons.Replace("approvedBy != requestedBy", "approvedBy != raw", StringComparison.Ordinal),
                AcmeAdmissions,
                AcmeSecondAdmissions
            ]),
        new("constraint", Slice + Event + "      constraint Unique\n        unique value on Recorded\n", [Slice + Event + "      constraint Unique\n        description \"Constraint intent\"\n        unique value on Recorded\n"]),
        new(
            "event",
            Slice + Event,
            [
                Slice + "      event Recorded generation 1\n        value String\n      event Recorded generation 2\n        value String\n",
                Slice + "      event Recorded generation 1\n        value String\n      event Recorded generation 2\n        value String\n" + Command + "      specification Historical\n        given Recorded\n          value = \"previous\"\n        when Record\n          value = \"test\"\n        then Recorded\n          value = \"test\"\n"
            ]),
        new("operation", "system Outside\n" + Slice + "      operation External\n        uses Outside\n        execute\n          implementation\n            hint \"External work\"\n"),
        new(
            "projection",
            Slice + Event + ReadModel + Projection + KeyedQuery,
            [
                Slice + Event + ReadModel + Projection.Replace("      projection View => View\n", "      projection View => View\n        description \"Projection intent\"\n", StringComparison.Ordinal) + KeyedQuery,
                CompositeReadModelKeys,
                Slice + Event + ReadModel + Projection.Replace("from Recorded", "from Recorded key value update only", StringComparison.Ordinal) + KeyedQuery,
                Slice + Event + ReadModel + Projection.Replace("value = value", "value = `Recorded: ${value}`", StringComparison.Ordinal) + KeyedQuery
            ]),
        new(
            "query",
            Slice + Event + ReadModel + Projection + KeyedQuery,
            [
                Slice + ReadModel + KeyedQuery.Replace("by value String", "by value String from $identity.userName", StringComparison.Ordinal) +
                    "      specification MyValue\n        given caller\n          authenticated\n          userName \"alice\"\n        then query ByValue\n",
                CompositeReadModelKeys,
                Slice + ReadModel + "      query All => View[]\n",
                Slice + "      readmodel FilteredView\n        itemId String\n        status String\n        category String optional\n      query Filtered => FilteredView[]\n        filter status String\n        filter category String optional\n"
            ]),
        new("reaction", Slice.Replace("StateChange", "Automation", StringComparison.Ordinal) + Event + "      reaction FollowUp\n        when Recorded\n          value\n          produces FollowedUp\n            value = value\n      event FollowedUp\n        value String\n", ["reaction batches atomic\n" + Slice.Replace("StateChange", "Automation", StringComparison.Ordinal) + Event + "      reaction FollowUp\n        when Recorded\n          produces Recorded\n            value = \"test\"\n", "eventsource Account\n  identifier String\n  stream Archive\n" + Slice.Replace("StateChange", "Automation", StringComparison.Ordinal) + Event + "      reaction FollowUp\n        from Account.Archive\n        when Recorded\n",
                Slice.Replace("StateChange", "Automation", StringComparison.Ordinal) + Event + "      command C\n      event Refused\n        reason String\n      reaction FollowUp\n        when Recorded\n          invokes C\n            on refused\n              produces Refused\n                reason = $refusal.reason\n"]),
        new("runs", Slice.Replace("StateChange", "Automation", StringComparison.Ordinal) + Event + "      command C\n      reaction FollowUp\n        runs as system\n        when Recorded\n          invokes C\n"),
        new("graph", Slice + Event + Graph, [Slice + Event + Graph + GraphProjection]),
        new("readmodel", Slice + Event + ReadModel + Projection + KeyedQuery, [Slice + ReadModel, CompositeReadModelKeys]),
        new("reducer", Slice + Event + ReadModel + KeyedQuery + "      reducer View => View\n        on Recorded\n          ```csharp\n          return context.State;\n          ```\n", [Slice + Event + ReadModel + "      reducer View => View\n        on Recorded\n"]),
        new(
            "matching query filter",
            Slice + "      readmodel Book\n        bookId String key\n        title String\n      query SearchBooks => Book[]\n        filter search String optional matching title contains search\n",
            Baseline: Slice + "      readmodel Book\n        bookId String key\n        title String\n      query SearchBooks => Book[]\n"),
        new(
            "clock mapping source",
            Slice + "      command Borrow\n        id String identifier\n        produces Borrowed\n          for id\n          dueBy = today + 14 days\n      event Borrowed\n        dueBy Date\n"),
        new(
            "query tone",
            Slice + "      readmodel Book\n        dueBy Date\n      query List => Book[]\n        tone dueState\n          danger \"Overdue\" when dueBy < today\n"),
        new("screen", Slice + "      screen Screen\n", [Slice + "      screen Screen\n        description \"Screen intent\"\n"]),
        new(
            "specification",
            Slice + Event + Command + "      specification Records\n        when Record\n          value = \"test\"\n        then Recorded\n          value = \"test\"\n",
            [
                PersonaCallerContext + "      specification RecordsAsPersona\n        given caller as Accountant\n        when Record\n          value = \"test\"\n        then Recorded\n          value = \"test\"\n",
                Slice + Event + Command + "      specification RecordsCases\n        parameter value String\n        case One value = \"one\"\n        case Two value = \"two\"\n        when Record value = case.value\n        then Recorded value = case.value\n",
                Slice + Event + "      specification NothingFollows\n        when append Recorded\n          value = \"test\"\n        then no events\n",
                Slice.Replace("StateChange", "Automation", StringComparison.Ordinal) + Event + "      reaction Observer\n        when Recorded\n      specification Recovery\n        given Recorded\n          value = \"test\"\n        when redelivered Recorded to Observer\n        then no events\n",
                "concept Value : String\n  validate\n    min 2\n" + Slice + ReadModel.Replace("value String", "value Value", StringComparison.Ordinal) + KeyedQuery.Replace("value String", "value Value", StringComparison.Ordinal) + "      specification InvalidQuery\n        when query ByValue\n          value = \"A\"\n        then error\n",
                "concept Value : String\n  validate\n    min 2 message \"Value is too short\"\n" + Slice + ReadModel.Replace("value String", "value Value", StringComparison.Ordinal) + KeyedQuery.Replace("value String", "value Value", StringComparison.Ordinal) + "      specification InvalidQuery\n        then query ByValue\n          arguments\n            value = \"A\"\n        then error \"Value is too short\"\n"
            ],
            VariantBaselines: [PersonaCallerContext, null]),
        new("dialog", "module M\n  dialog template Dialog\n    body\n    actions\n"),
        new("form", Slice + Event + Command + "  form Input for Record\n    field value\n", [Slice + Event + Command + "  form Input for Record\n    description \"Form intent\"\n    field value\n"]),
        new("contribute", "layout Shell\n  navigation\n  content\n  outlet Navigation of navigation in navigation\nmodule M\n  contribute to Navigation\n    navigate to Screen\n  feature F\n    slice StateView S\n      screen Screen\n"),
        new("toolbar", Slice + "      screen Screen\n        toolbar actions\n          button record title \"Record\" slice S\n"),
        new("outlet", "module M\n  screen template Page\n    category Test\n    header\n    outlet actions of actions in header\n  feature F\n    outlet actions extends\n      button record title \"Record\" slice S\n        confirm \"Record it?\"\n    slice StateChange S\n" + Event + Command + "      screen Input\n        fits dialog, drawer\n        action Record\n"),
        new("navigation", "layout Shell\n  content\n  outlet sidebar of navigation\n    default home title \"Home\" target M\nmodule M\n  outlet sidebar extends\n    item reports title \"Reports\" target M.F\n  feature F\n    slice StateView S\n      screen Screen\n"),
    ];

    internal static JsonArray Create(IEnumerable<string> keywords, JsonArray versions)
    {
        var result = new JsonArray();
        foreach (var keyword in keywords.Order(StringComparer.Ordinal))
        {
            var probe = Probes.SingleOrDefault(probe => probe.Keyword == keyword) ?? throw new InvalidScreenplayContract($"Construct '{keyword}' lacks an admission probe.");
            var sources = new[] { probe.Source }.Concat(probe.Variants ?? []).ToArray();
            var bound = sources.Select((source, index) => Observe($"{keyword}[{index}]", source, index == 0 ? probe.Imported : null, index == 0 ? probe.Baseline : probe.VariantBaselines?.ElementAtOrDefault(index - 1))).ToArray();
            var cases = new JsonArray();
            for (var index = 0; index < sources.Length; index++)
            {
                cases.Add(new JsonObject
                {
                    ["source"] = sources[index],
                    ["minimumSemanticVersion"] = bound[index].Minimum?.ToString(),
                    ["diagnostic"] = bound[index].Diagnostic?.Code,
                    ["diagnostics"] = new JsonArray([.. bound[index].Diagnostics.Select(diagnostic => (JsonNode?)new JsonObject { ["code"] = diagnostic.Code, ["severity"] = diagnostic.Severity.ToString().ToLowerInvariant() })]),
                    ["admission"] = new JsonArray([.. versions.Select(support => (JsonNode?)Entry(bound[index], support!))])
                });
            }
            var admission = new JsonArray();
            foreach (var support in versions)
            {
                var entry = Entry(bound[0], support!);
                if (entry["status"]!.GetValue<string>() == "admitted" && bound.Skip(1).Any(observation => !Supports(observation, support!)))
                {
                    entry["status"] = "conditional";

                    // These indexes identify the exact bound sources that impose the condition.
                    var refused = bound.Select((observation, index) => (observation, index)).Where(pair => !Supports(pair.observation, support!)).ToArray();
                    entry["condition"] = new JsonArray([.. refused.Select(pair => (JsonNode?)JsonValue.Create(pair.index))]);
                    entry["diagnostic"] = refused.Select(pair => pair.observation.Diagnostic?.Code).FirstOrDefault(code => code is not null);
                }
                admission.Add(entry);
            }
            result.Add(new JsonObject { ["name"] = keyword, ["parseStatus"] = "accepted", ["probes"] = cases, ["admission"] = admission });
        }

        return result;
    }

    internal static Observation Observe(string probe, string source, string? imported = null, string? baseline = null)
    {
        var compilation = Bind(source, imported);
        EnsureValidProbe(probe, compilation);
        var baselineCompilation = baseline is null ? null : Bind(baseline);
        if (baselineCompilation is not null) EnsureValidProbe($"{probe} baseline", baselineCompilation);
        var diagnostics = compilation.Diagnostics.Where(diagnostic => baselineCompilation?.Diagnostics.Contains(diagnostic) != true).ToArray();
        var diagnostic = diagnostics.FirstOrDefault(IsDisposition);
        var metadataOnly = baselineCompilation is not null && compilation.Value?.Model.Revision == baselineCompilation.Value?.Model.Revision;

        return new(compilation.Value?.Model.SemanticVersion, diagnostic, metadataOnly, diagnostics);
    }

    internal static bool Supports(Observation observation, JsonNode support) => !observation.MetadataOnly && observation.Diagnostic is null && observation.Minimum is { } minimum && support["supportedPairs"]!.AsArray().Any(pair => SemanticVersion.Parse(pair!["semanticVersion"]!.GetValue<string>()).IsAtLeast(minimum));

    internal static CompilationResult<SemanticCompilation> Bind(string source, string? imported = null)
    {
        // A probe is about the keyword, not about a lock on the machine that generates the contract: an unresolved extension reference is a warning here.
        Extensions.ExtensionContractResolver.Current = new(new(Path.Combine(Path.GetTempPath(), "screenplay-contract-probe")), Extensions.ExtensionResolutionMode.Editor, Extensions.ExtensionLock.Empty);
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Contract"));
        var documents = new List<WorkspaceDocument>
        {
            WorkspaceDocument.Create("contract", PortablePlayPath.Parse("contract.play"), Encoding.UTF8.GetBytes(source))
        };
        if (imported is not null) documents.Add(WorkspaceDocument.Create("imported", PortablePlayPath.Parse("imported.play"), Encoding.UTF8.GetBytes(imported)));

        // Workspace compilation runs the same merged-source validators and timeline analysis as real models.
        return ScreenplayWorkspace.Create("Contract", [.. documents], catalog).Compilation;
    }

    static bool IsDisposition(Diagnostic diagnostic) => diagnostic.Code == DiagnosticCodes.UnsupportedSemanticSyntax || diagnostic.Code == DiagnosticCodes.CommandHandlerRequiresAttachment || diagnostic.Code == DiagnosticCodes.DeferredSemanticSyntax || diagnostic.Code == DiagnosticCodes.ReportOnlySemanticSyntax || diagnostic.Code == DiagnosticCodes.ReservedSequenceGeneration || diagnostic.Code == DiagnosticCodes.DescribedCommandWithoutProductions || diagnostic.Code == DiagnosticCodes.DescribedCommandCardinalityNotAdmitted;

    static void EnsureValidProbe(string probe, CompilationResult<SemanticCompilation> compilation)
    {
        var errors = compilation.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && !IsDisposition(diagnostic)).ToArray();
        if (errors.Length > 0)
        {
            throw new InvalidScreenplayContract($"Admission probe '{probe}' has unexpected source errors: {string.Join("; ", errors.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}"))}");
        }
        if (compilation.Value is null && !compilation.Diagnostics.Any(IsDisposition))
        {
            throw new InvalidScreenplayContract($"Admission probe '{probe}' did not bind and has no admission disposition.");
        }
    }

    static JsonObject Entry(Observation observation, JsonNode support) => new()
    {
        ["esmVersion"] = support["schemaVersion"]!.DeepClone(),
        ["status"] = Supports(observation, support) ? "admitted" : "refused",
        ["diagnostic"] = observation.Diagnostic?.Code,
        ["issue"] = ContractSources.Matches(observation.Diagnostic?.Message ?? string.Empty, @"\(#(\d+)\)").Select(number => $"https://github.com/Cratis/Screenplay/issues/{number}").FirstOrDefault()
    };

    internal sealed record Probe(string Keyword, string Source, string[]? Variants = null, string? Baseline = null, string? Imported = null, string?[]? VariantBaselines = null);
    internal sealed record Observation(SemanticVersion? Minimum, Diagnostic? Diagnostic, bool MetadataOnly, Diagnostic[] Diagnostics);
}
