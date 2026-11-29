namespace HashForge.Web.Services;

/// <summary>Whether the visitor's browser is connected to the page it is showing, as the server sees it.</summary>
public interface ICircuitConnection
{
    /// <summary>False while the browser is away: a phone that put the page in the background, or a dropped network.</summary>
    bool IsConnected { get; }

    /// <summary>Raised when the browser comes back after being away.</summary>
    event Action? Reconnected;
}
