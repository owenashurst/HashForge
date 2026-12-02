using System.Text.Json;
using HashForge.Domain;
using Microsoft.JSInterop;

namespace HashForge.Web.Services;

/// <summary>Keeps the saved addresses in the browser's local storage, one list per pool.</summary>
public sealed class SavedAddresses(IJSRuntime browser) : ISavedAddresses
{
    /// <summary>Enough for anyone's own addresses, and it keeps the list from growing without end.</summary>
    public const int MaxPerPool = 10;

    private const string KeyPrefix = "hashforge.saved-addresses.";

    public async Task<IReadOnlyList<string>> GetAsync(string pool)
    {
        ArgumentNullException.ThrowIfNull(pool);

        string? stored;
        try
        {
            stored = await browser.InvokeAsync<string?>("localStorage.getItem", Key(pool));
        }
        catch (Exception exception) when (IsBrowserUnavailable(exception))
        {
            return [];
        }

        return Parse(stored);
    }

    public async Task SaveAsync(string pool, string address)
    {
        ArgumentNullException.ThrowIfNull(pool);
        if (!AddressFormat.IsPlausible(address))
        {
            return;
        }

        var saved = await GetAsync(pool);
        if (saved.Contains(address, StringComparer.Ordinal))
        {
            return;
        }

        await StoreAsync(pool, [address, .. saved.Take(MaxPerPool - 1)]);
    }

    public async Task<IReadOnlyList<string>> RemoveAsync(string pool, string address)
    {
        ArgumentNullException.ThrowIfNull(pool);

        var remaining = (await GetAsync(pool)).Where(saved => !string.Equals(saved, address, StringComparison.Ordinal)).ToList();
        await StoreAsync(pool, remaining);
        return remaining;
    }

    // Pool names are matched without regard to case elsewhere, so a link typed in another case finds the same list.
    private static string Key(string pool) => KeyPrefix + pool.ToUpperInvariant();

    /// <summary>
    /// What is in the browser may have been edited by anyone or left by an older version, so it is read
    /// as untrusted: anything that is not a list of address-shaped text is dropped.
    /// </summary>
    private static List<string> Parse(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(stored);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            return [.. document.RootElement.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString())
                .Where(AddressFormat.IsPlausible)
                .Select(address => address!)
                .Distinct(StringComparer.Ordinal)
                .Take(MaxPerPool)];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private async Task StoreAsync(string pool, IReadOnlyList<string> addresses)
    {
        try
        {
            await browser.InvokeVoidAsync("localStorage.setItem", Key(pool), JsonSerializer.Serialize(addresses));
        }
        catch (Exception exception) when (IsBrowserUnavailable(exception))
        {
            // Remembering an address is a convenience; a browser that will not store it changes nothing else.
        }
    }

    /// <summary>
    /// The browser refuses storage in some private modes, may have gone away, or may not be reachable yet
    /// because the page is still being prepared on the server.
    /// </summary>
    private static bool IsBrowserUnavailable(Exception exception) =>
        exception is JSException or JSDisconnectedException or InvalidOperationException or OperationCanceledException;
}
