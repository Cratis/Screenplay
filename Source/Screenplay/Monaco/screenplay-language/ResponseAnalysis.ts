// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { ContinuationResponseField } from './ContinuationResponseField';
import { AnalysisCommand } from './AnalysisCommand';
import { AnalysisDiagnostic } from './AnalysisDiagnostic';
import { AnalysisSpecification } from './AnalysisSpecification';
import { OperationAnalysis } from './OperationAnalysis';

export interface ResponseAnalysis {
    // rowType names the read model of a query-sourced detail; its non-collection members are in identityRowMembers.
    // Slices can share a read model name, so each member lists the queries that return its own read model.
    readonly identityDetails?: readonly { readonly name: string; readonly type: string; readonly line: number; readonly rowType?: string; readonly query?: string }[];
    readonly identityRowMembers?: readonly { readonly rowType: string; readonly queries: readonly string[]; readonly name: string; readonly type: string; readonly isOptional: boolean }[];
    readonly calendarContext?: {
        readonly members: readonly string[];
        readonly reads: ReadonlyMap<number, string | null>;
    };
    readonly continuationResponses?: ReadonlyMap<number, readonly ContinuationResponseField[]>;
    readonly commands: ReadonlyMap<number, AnalysisCommand>;
    readonly specifications: ReadonlyMap<number, AnalysisSpecification>;
    readonly diagnostics: readonly AnalysisDiagnostic[];
    readonly operationProductionLines?: ReadonlySet<number>;
    readonly operations?: OperationAnalysis;
}
