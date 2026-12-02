using Microsoft.JSInterop;

namespace HashForge.Web.UnitTests;

/// <summary>A browser's local storage, as far as the server can reach it: text kept under a key.</summary>
internal sealed class BrowserStorageFake : IJSRuntime
{
    public Dictionary<string, string> Items { get; } = [];

    /// <summary>Set to make every call fail the way a browser that refuses storage, or has gone away, does.</summary>
    public Exception? Failure { get; set; }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        if (Failure is not null)
        {
            return ValueTask.FromException<TValue>(Failure);
        }

        var key = (string)args![0]!;
        switch (identifier)
        {
            case "localStorage.getItem":
                return ValueTask.FromResult((TValue)(object?)Items.GetValueOrDefault(key)!);
            case "localStorage.setItem":
                Items[key] = (string)args[1]!;
                return ValueTask.FromResult(default(TValue)!);
            default:
                throw new NotSupportedException(identifier);
        }
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
        InvokeAsync<TValue>(identifier, args);
}
