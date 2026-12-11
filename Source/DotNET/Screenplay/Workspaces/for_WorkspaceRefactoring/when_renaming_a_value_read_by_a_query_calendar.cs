// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_a_value_read_by_a_query_calendar : given.a_refactoring_workspace
{
    WorkspaceAuthoringResult _renamed;

    void Establish() => Workspace = ScreenplayWorkspace.Create("Work",
        [Document("model", "application.play", """
            context
              readerZone time zone
            provide readerZone Task optional from query TaskByKey by $context.arguments.name

            module Work
              feature Tasks
                slice StateView Browse
                  readmodel Task
                    name String key
                    dueOn Date
                  query TaskByKey => Task optional
                    by name String
                  query Overdue => Task[]
                    calendar from $context.readerZone
                    filter dueOn < today
            """)],
        SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Work")));

    void Because() => _renamed = Workspace.ProposeRename(Rename<ProvideSyntax>("readerZone", "zone"));

    [Fact] void should_refuse_to_leave_the_calendar_read_under_the_old_name() => _renamed.Accepted.ShouldBeFalse();
}
