// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Contracts;
using Cratis.Screenplay.Tool.Mcp;

namespace Cratis.Screenplay.Tool;

static class ToolCommands
{
    internal static readonly IReadOnlyDictionary<CliCommand, Func<string[], TextWriter, TextWriter, int>> Dispatch = new Dictionary<CliCommand, Func<string[], TextWriter, TextWriter, int>>
    {
        [CliCommandCatalog.Check] = (args, output, error) => ModelCheck.Run(args, output, error, !Console.IsOutputRedirected && Environment.GetEnvironmentVariable("NO_COLOR") is null),
        [CliCommandCatalog.Init] = (args, output, error) => InitCommand.Run(args[1..], output, error),
        [CliCommandCatalog.Test] = (args, output, error) => ModelTest.Run(args[1..], output, error),
        [CliCommandCatalog.Mcp] = (args, _, _) => McpCommand.Run(args),
        [CliCommandCatalog.Contract] = (args, output, error) => ContractCommand.Run(args[1..], output, error),
        [CliCommandCatalog.Report] = (args, output, error) => ProcessingReportCommand.Run(args[1..], output, error),
        [CliCommandCatalog.EnvironmentKeys] = (args, output, error) => EnvironmentCommand.Run(args[1..], output, error),
        [CliCommandCatalog.Restore] = (args, output, error) => RestoreCommand.Run(args[1..], output, error),
        [CliCommandCatalog.Migrate] = (args, output, error) => MigrateCommand.Run(args[1..], output, error),
        [CliCommandCatalog.FormatSource] = (args, output, error) => FormatCommand.Run(args[1..], output, error),
        [CliCommandCatalog.BaselineAdmit] = BaselineCommand.Run,
        [CliCommandCatalog.BaselineCheck] = BaselineCommand.Run,
        [CliCommandCatalog.Export] = (args, output, error) => ExportCommand.Run(args[1..], output, error),
        [CliCommandCatalog.Diff] = (args, output, error) => DiffCommand.Run(args[1..], output, error),
        [CliCommandCatalog.Rename] = (args, output, error) => RenameCommand.Run(args[1..], output, error),
        [CliCommandCatalog.Lineage] = (args, output, error) => LineageCommand.Run(args[1..], output, error),
        [CliCommandCatalog.Help] = (args, output, error) => ModelCheck.Run(args, output, error, !Console.IsOutputRedirected && Environment.GetEnvironmentVariable("NO_COLOR") is null),
        [CliCommandCatalog.Version] = (args, output, error) => ModelCheck.Run(args, output, error, !Console.IsOutputRedirected && Environment.GetEnvironmentVariable("NO_COLOR") is null)
    };

    internal static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (CommandLineInformation.TryPrint(args, output)) return 0;
        if (args.FirstOrDefault() == "baseline") return BaselineCommand.Run(args, output, error);
        RestoreCommand.UseModelRoot(args);

        return Dispatch[CliCommandCatalog.Resolve(args)](args, output, error);
    }
}
