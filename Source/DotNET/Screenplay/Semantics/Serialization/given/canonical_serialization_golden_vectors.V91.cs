// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.given;

public static partial class canonical_serialization_golden_vectors
{
    const string QueryComputedFieldsSource = """
        module Work
          feature Tasks
            slice StateView Browse
              readmodel TaskView
                name String key
                openedOn Date
                dueOn Date
                closedOn Date optional
                updatedAt DateTime
                opensAt Time
                holidays Date[]
              readmodel OtherTask
                name String key
                dueOn Date
              query ListTasks => observable TaskView[]
                tone dueState
                  danger "Overdue" when dueOn < today
                  otherwise success "Not due"
                compute daysLate = days from dueOn to today
                compute plannedDays = days from openedOn to dueOn
                compute elapsedDays = days from openedOn to closedOn
              query GetTask => TaskView optional
                by name String
                compute daysUntilDue = days from today to dueOn
        """;

    /// <summary>Gets the canonical bytes of the v91 golden.</summary>
    public static byte[] EsmV91Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v91.json");

    /// <summary>Creates the v91 model with computed fields on a collection and a keyed optional query.</summary>
    public static ExecutableSemanticModel CreateSemanticModelV91() => query_filter_source.Compile(QueryComputedFieldsSource).Model;

    /// <summary>Creates the same queries without their computed result fields.</summary>
    public static ExecutableSemanticModel CreateSemanticModelWithoutQueryComputedFields() => query_filter_source.Compile(
        string.Join('\n', QueryComputedFieldsSource.Split('\n').Where(line => !line.TrimStart().StartsWith("compute ", StringComparison.Ordinal)))).Model;
}
#endif
