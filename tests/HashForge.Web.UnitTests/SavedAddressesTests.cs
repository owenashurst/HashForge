using System.Text.Json;
using HashForge.Web.Services;
using Microsoft.JSInterop;

namespace HashForge.Web.UnitTests;

public sealed class SavedAddressesTests
{
    private const string Alice = "bc1qalicealicealicealice";
    private const string Bob = "bc1qbobbobbobbobbobbob";
    private const string SoloKey = "hashforge.saved-addresses.SOLO";

    private readonly BrowserStorageFake _browser = new();
    private readonly SavedAddresses _saved;

    public SavedAddressesTests() => _saved = new SavedAddresses(_browser);

    private void Store(string key, params string[] addresses) => _browser.Items[key] = JsonSerializer.Serialize(addresses);

    private string[] Stored(string key) => JsonSerializer.Deserialize<string[]>(_browser.Items[key])!;

    [Fact]
    public async Task GIVEN_GetAsync_WHEN_NothingIsStored_THEN_ReturnsNone()
    {
        Assert.Empty(await _saved.GetAsync("solo"));
    }

    [Fact]
    public async Task GIVEN_GetAsync_WHEN_AddressesAreStored_THEN_ReturnsThemInOrder()
    {
        Store(SoloKey, Alice, Bob);

        Assert.Equal([Alice, Bob], await _saved.GetAsync("solo"));
    }

    [Theory]
    [InlineData("solo")]
    [InlineData("SOLO")]
    [InlineData("Solo")]
    public async Task GIVEN_GetAsync_WHEN_PoolNameIsInAnotherCase_THEN_FindsTheSameList(string pool)
    {
        Store(SoloKey, Alice);

        Assert.Equal([Alice], await _saved.GetAsync(pool));
    }

    [Fact]
    public async Task GIVEN_GetAsync_WHEN_AnotherPoolHasAddresses_THEN_TheyAreNotReturned()
    {
        Store("hashforge.saved-addresses.PPLNS", Alice);

        Assert.Empty(await _saved.GetAsync("solo"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"address\":\"bc1qalicealicealicealice\"}")]
    [InlineData("\"bc1qalicealicealicealice\"")]
    [InlineData("null")]
    public async Task GIVEN_GetAsync_WHEN_WhatIsStoredIsNotAList_THEN_ReturnsNone(string stored)
    {
        _browser.Items[SoloKey] = stored;

        Assert.Empty(await _saved.GetAsync("solo"));
    }

    [Fact]
    public async Task GIVEN_GetAsync_WHEN_TheListHoldsThingsThatAreNotAddresses_THEN_OnlyAddressesAreReturned()
    {
        _browser.Items[SoloKey] = $"[\"<script>alert(1)</script>\", 42, null, \"{Alice}\", \"short\", [\"{Bob}\"], \"{Alice}\"]";

        Assert.Equal([Alice], await _saved.GetAsync("solo"));
    }

    [Fact]
    public async Task GIVEN_GetAsync_WHEN_MoreAreStoredThanAllowed_THEN_ReturnsOnlyTheLimit()
    {
        Store(SoloKey, [.. Enumerable.Range(0, SavedAddresses.MaxPerPool + 5).Select(i => $"bc1qaddressnumber{i:000}")]);

        Assert.Equal(SavedAddresses.MaxPerPool, (await _saved.GetAsync("solo")).Count);
    }

    [Fact]
    public async Task GIVEN_GetAsync_WHEN_TheBrowserCannotBeReached_THEN_ReturnsNone()
    {
        foreach (var failure in new Exception[]
        {
            new JSException("storage is disabled"),
            new JSDisconnectedException("the browser has gone"),
            new InvalidOperationException("the page is still being prepared"),
            new TaskCanceledException(),
        })
        {
            _browser.Failure = failure;

            Assert.Empty(await _saved.GetAsync("solo"));
        }
    }

    [Fact]
    public async Task GIVEN_GetAsync_WHEN_TheFailureIsNotTheBrowsers_THEN_ItIsNotHidden()
    {
        _browser.Failure = new NotSupportedException();

        await Assert.ThrowsAsync<NotSupportedException>(() => _saved.GetAsync("solo"));
    }

    [Fact]
    public async Task GIVEN_SaveAsync_WHEN_AddressIsNew_THEN_ItIsPutFirst()
    {
        Store(SoloKey, Alice);

        await _saved.SaveAsync("solo", Bob);

        Assert.Equal([Bob, Alice], Stored(SoloKey));
    }

    [Fact]
    public async Task GIVEN_SaveAsync_WHEN_AddressIsAlreadySaved_THEN_TheListIsLeftAsItWas()
    {
        Store(SoloKey, Alice, Bob);

        await _saved.SaveAsync("solo", Bob);

        Assert.Equal([Alice, Bob], Stored(SoloKey));
    }

    [Fact]
    public async Task GIVEN_SaveAsync_WHEN_TheListIsFull_THEN_TheOldestIsDropped()
    {
        var full = Enumerable.Range(0, SavedAddresses.MaxPerPool).Select(i => $"bc1qaddressnumber{i:000}").ToArray();
        Store(SoloKey, full);

        await _saved.SaveAsync("solo", Alice);

        var stored = Stored(SoloKey);
        Assert.Equal(SavedAddresses.MaxPerPool, stored.Length);
        Assert.Equal(Alice, stored[0]);
        Assert.DoesNotContain(full[^1], stored);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not an address")]
    [InlineData("<script>alert(1)</script>")]
    public async Task GIVEN_SaveAsync_WHEN_TextIsNotShapedLikeAnAddress_THEN_NothingIsStored(string address)
    {
        await _saved.SaveAsync("solo", address);

        Assert.Empty(_browser.Items);
    }

    [Fact]
    public async Task GIVEN_SaveAsync_WHEN_TheBrowserRefusesStorage_THEN_NothingIsThrown()
    {
        _browser.Failure = new JSException("storage is disabled");

        await _saved.SaveAsync("solo", Alice);

        Assert.Empty(_browser.Items);
    }

    [Fact]
    public async Task GIVEN_RemoveAsync_WHEN_AddressIsSaved_THEN_ItIsRemovedAndTheRestReturned()
    {
        Store(SoloKey, Alice, Bob);

        var remaining = await _saved.RemoveAsync("solo", Alice);

        Assert.Equal([Bob], remaining);
        Assert.Equal([Bob], Stored(SoloKey));
    }

    [Fact]
    public async Task GIVEN_RemoveAsync_WHEN_AddressIsNotSaved_THEN_TheListIsUnchanged()
    {
        Store(SoloKey, Alice);

        Assert.Equal([Alice], await _saved.RemoveAsync("solo", Bob));
        Assert.Equal([Alice], Stored(SoloKey));
    }

    [Fact]
    public async Task GIVEN_RemoveAsync_WHEN_AnotherPoolHasTheSameAddress_THEN_ThatPoolKeepsIt()
    {
        Store(SoloKey, Alice);
        Store("hashforge.saved-addresses.PPLNS", Alice);

        await _saved.RemoveAsync("solo", Alice);

        Assert.Equal([Alice], Stored("hashforge.saved-addresses.PPLNS"));
    }
}
