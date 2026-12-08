using HashForge.Mining.Notifications;

namespace HashForge.Mining.UnitTests.Notifications;

public sealed class AddressFilterTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  , ;")]
    public void GIVEN_Parse_WHEN_NothingIsListed_THEN_EveryAddressIsIncluded(string? setting)
    {
        var filter = AddressFilter.Parse(setting);

        Assert.True(filter.IncludesEveryone);
        Assert.True(filter.Includes("anything"));
    }

    [Fact]
    public void GIVEN_Parse_WHEN_AddressesAreListed_THEN_OnlyThoseAreIncluded()
    {
        var filter = AddressFilter.Parse("bc1qaaaaaaaaaaaaaaaa,bc1qbbbbbbbbbbbbbbbb");

        Assert.False(filter.IncludesEveryone);
        Assert.True(filter.Includes("bc1qaaaaaaaaaaaaaaaa"));
        Assert.True(filter.Includes("bc1qbbbbbbbbbbbbbbbb"));
        Assert.False(filter.Includes("bc1qcccccccccccccccc"));
    }

    [Fact]
    public void GIVEN_Parse_WHEN_SeparatorsAreMixedAndCaseDiffers_THEN_AddressesStillMatch()
    {
        var filter = AddressFilter.Parse(" bc1qaaaaaaaaaaaaaaaa;\nbc1qbbbbbbbbbbbbbbbb  bc1qcccccccccccccccc ,");

        Assert.True(filter.Includes("BC1QAAAAAAAAAAAAAAAA"));
        Assert.True(filter.Includes("bc1qbbbbbbbbbbbbbbbb"));
        Assert.True(filter.Includes("bc1qcccccccccccccccc"));
    }

    [Fact]
    public void GIVEN_Split_WHEN_SettingHasSeveralAddresses_THEN_ReturnsThemTrimmed()
    {
        Assert.Equal(["a", "b", "c"], AddressFilter.Split(" a , b;c ,, "));
    }
}
