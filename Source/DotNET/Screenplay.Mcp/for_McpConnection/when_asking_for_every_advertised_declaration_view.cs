// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpConnection;

public class when_asking_for_every_advertised_declaration_view : given.a_connection
{
    static readonly (string Address, string Kind)[] _declarations =
    [
        ("M", "Module"), ("M.F", "Feature"), ("M.F.S", "Slice"), ("M.F.S.C", "Command"), ("M.F.S.E", "Event"),
        ("M.F.S.X", "Specification"), ("M.F.S.Input", "Example"), ("Person", "Persona"),
    ];

    (string Declaration, string View)[] _refused = [];
    int _views;

    void Establish() => File.WriteAllText(Path.Combine(RootPath, "application.play"), """
        policy Member
          require role "A"
        persona Person
          policy Member
        module M
          feature F
            slice StateChange S
              command C
                authorize Member
                produces E
              event E
              example Input : C
              specification X
                given caller as Person
                when Input
                then E
        """);

    void Because()
    {
        Initialize();
        var refused = new List<(string, string)>();
        foreach (var (address, kind) in _declarations)
        {
            var summary = Details(address, kind, "summary");
            foreach (var view in summary.GetProperty("availableViews").EnumerateArray().Select(value => value.GetString()!))
            {
                _views++;
                var response = Call("declaration-details", new { address, kind, view });
                if (response.TryGetProperty("error", out _) || (response.GetProperty("result").TryGetProperty("isError", out var error) && error.GetBoolean())) refused.Add(($"{kind} {address}", view));
            }
        }
        _refused = [.. refused];
    }

    JsonElement Details(string address, string kind, string view) =>
        Call("declaration-details", new { address, kind, view }).GetProperty("result").GetProperty("structuredContent").GetProperty("details");

    [Fact] void should_ask_for_more_than_the_common_views() => _views.ShouldBeGreaterThan(_declarations.Length * 3);
    [Fact] void should_accept_every_view_a_declaration_advertises() => _refused.ShouldBeEmpty();
}
