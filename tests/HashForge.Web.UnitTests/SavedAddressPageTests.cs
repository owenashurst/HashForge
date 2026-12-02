using Bunit;
using HashForge.Mining.Statistics;
using HashForge.Web.Components.Pages;

namespace HashForge.Web.UnitTests;

public sealed class SavedAddressPageTests : WebTestContext
{
    private const string Alice = "bc1qalicealicealicealice";
    private const string Bob = "bc1qbobbobbobbobbobbob";

    public SavedAddressPageTests() => Overview.FindPool("pplns").Returns(PoolSnapshot());

    private void MinerExists(string address) =>
        Statistics.GetMiner("pplns", address).Returns(new MinerSnapshot(address, Stats(), [new WorkerSnapshot("rig1", Stats())]));

    [Fact]
    public void GIVEN_Pool_WHEN_NoAddressIsSaved_THEN_NoListIsShown()
    {
        var pool = Render<Pool>(p => p.Add(x => x.Name, "pplns"));

        Assert.Empty(pool.FindAll(".saved"));
        Assert.Contains("saved in this browser", pool.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void GIVEN_Pool_WHEN_AddressesAreSaved_THEN_EachLinksToItsMinerPage()
    {
        Saved.GetAsync("pplns").Returns([Alice, Bob]);

        var pool = Render<Pool>(p => p.Add(x => x.Name, "pplns"));

        var links = pool.FindAll(".saved-list a");
        Assert.Equal(2, links.Count);
        Assert.Equal($"pool/pplns/miner/{Alice}", links[0].GetAttribute("href"));
        Assert.Equal(Alice, links[0].TextContent.Trim());
        Assert.Equal(Alice, links[0].GetAttribute("title"));
        Assert.Equal($"pool/pplns/miner/{Bob}", links[1].GetAttribute("href"));
    }

    [Fact]
    public void GIVEN_Pool_WHEN_AnAddressIsShown_THEN_ItsLastCharactersAreKeptApartSoTheyAreNeverCutOff()
    {
        Saved.GetAsync("pplns").Returns([Alice]);

        var pool = Render<Pool>(p => p.Add(x => x.Name, "pplns"));

        Assert.Equal(Alice[..^6], pool.Find(".saved-start").TextContent);
        Assert.Equal(Alice[^6..], pool.Find(".saved-end").TextContent);
    }

    [Fact]
    public void GIVEN_Pool_WHEN_RemoveIsPressed_THEN_TheAddressIsRemovedAndLeavesTheList()
    {
        Saved.GetAsync("pplns").Returns([Alice, Bob]);
        Saved.RemoveAsync("pplns", Alice).Returns([Bob]);
        var pool = Render<Pool>(p => p.Add(x => x.Name, "pplns"));

        pool.Find($"button[aria-label='Remove {Alice}']").Click();

        Saved.Received(1).RemoveAsync("pplns", Alice);
        Assert.Equal(Bob, Assert.Single(pool.FindAll(".saved-list a")).GetAttribute("title"));
    }

    [Fact]
    public void GIVEN_Pool_WHEN_TheLastAddressIsRemoved_THEN_TheListGoes()
    {
        Saved.GetAsync("pplns").Returns([Alice]);
        Saved.RemoveAsync("pplns", Alice).Returns([]);
        var pool = Render<Pool>(p => p.Add(x => x.Name, "pplns"));

        pool.Find(".saved-list button").Click();

        Assert.Empty(pool.FindAll(".saved"));
    }

    [Fact]
    public void GIVEN_Pool_WHEN_ItRefreshes_THEN_TheBrowserIsNotAskedAgain()
    {
        Saved.GetAsync("pplns").Returns([Alice]);
        var pool = Render<Pool>(p => p.Add(x => x.Name, "pplns"));

        Time.Advance(TimeSpan.FromSeconds(WebOptions.RefreshSeconds * 3));
        pool.WaitForState(() => true);

        Saved.Received(1).GetAsync("pplns");
        Assert.Single(pool.FindAll(".saved-list a"));
    }

    [Fact]
    public void GIVEN_Miner_WHEN_TheAddressMinesHere_THEN_ItIsSavedOnce()
    {
        MinerExists(Alice);

        var miner = Render<Miner>(p => p.Add(x => x.PoolName, "pplns").Add(x => x.Address, Alice));
        Time.Advance(TimeSpan.FromSeconds(WebOptions.RefreshSeconds * 3));
        miner.WaitForState(() => true);

        Saved.Received(1).SaveAsync("pplns", Alice);
    }

    [Fact]
    public void GIVEN_Miner_WHEN_TheAddressHasNoShares_THEN_ItIsNotSaved()
    {
        Render<Miner>(p => p.Add(x => x.PoolName, "pplns").Add(x => x.Address, Alice));

        Saved.DidNotReceiveWithAnyArgs().SaveAsync(default!, default!);
    }

    [Fact]
    public void GIVEN_Miner_WHEN_TheAddressIsNotValid_THEN_ItIsNotSaved()
    {
        Render<Miner>(p => p.Add(x => x.PoolName, "pplns").Add(x => x.Address, "<script>"));

        Saved.DidNotReceiveWithAnyArgs().SaveAsync(default!, default!);
    }

    [Fact]
    public void GIVEN_Miner_WHEN_ThePageMovesToAnotherAddress_THEN_ThatOneIsSavedToo()
    {
        MinerExists(Alice);
        MinerExists(Bob);
        var miner = Render<Miner>(p => p.Add(x => x.PoolName, "pplns").Add(x => x.Address, Alice));

        miner.Render(p => p.Add(x => x.Address, Bob));

        Saved.Received(1).SaveAsync("pplns", Alice);
        Saved.Received(1).SaveAsync("pplns", Bob);
    }
}
