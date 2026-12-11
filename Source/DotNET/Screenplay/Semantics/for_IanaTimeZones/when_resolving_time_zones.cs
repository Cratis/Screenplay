// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_IanaTimeZones;

public class when_resolving_time_zones : Specification
{
    [Theory]
    [InlineData("Europe/Oslo", true)]
    [InlineData("UTC", true)]
    [InlineData("America/St_Johns", true)]
    [InlineData("US/Eastern", true)]
    [InlineData("america/st_johns", false)]
    [InlineData("europe/oslo", false)]
    [InlineData("Utc", false)]
    [InlineData(" Europe/Oslo", false)]
    [InlineData("Mars/Olympus", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void should_report_whether_the_id_is_a_known_iana_zone(string? id, bool expected) => IanaTimeZones.IsKnown(id).ShouldEqual(expected);

    [Theory]
    [InlineData("europe/oslo")]
    [InlineData("EUROPE/OSLO")]
    public void should_not_evaluate_a_wrong_case_id_even_when_the_host_would_resolve_it(string id) => IanaTimeZones.TryFind(id, out _).ShouldBeFalse();

    [Fact]
    void should_record_the_tzdata_release_of_the_registry() => IanaTimeZoneRegistry.Version.ShouldNotBeEmpty();

    [Fact]
    void should_never_replace_an_unknown_zone_by_utc()
    {
        IanaTimeZones.TryFind("Mars/Olympus", out _).ShouldBeFalse();
    }
}
