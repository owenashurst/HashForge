using Microsoft.AspNetCore.Components.Server.Circuits;

namespace HashForge.Web.Services;

/// <summary>
/// Follows one visitor's connection. A page that has lost its browser is kept for a while so the visitor can
/// rejoin it at once, and this is what lets such a page stop working in the meantime: nobody is looking.
/// </summary>
public sealed class CircuitConnection : CircuitHandler, ICircuitConnection
{
    // Read by a page's refresh timer, which does not run on the connection's own thread.
    private volatile bool _connected = true;

    public event Action? Reconnected;

    public bool IsConnected => _connected;

    public override Task OnConnectionDownAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        _connected = false;
        return Task.CompletedTask;
    }

    public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        // The first connection of a new page is not a return: the page has only just read its figures.
        var wasAway = !_connected;
        _connected = true;
        if (wasAway)
        {
            Reconnected?.Invoke();
        }

        return Task.CompletedTask;
    }
}
