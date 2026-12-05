namespace HashForge.Web.Widgets;

/// <summary>
/// The figures for one umbrelOS home screen widget. umbrelOS fetches them from the container and draws the
/// widget itself, so each answer is in the shape umbrelOS dictates, not the one the JSON API uses.
/// </summary>
public interface IUmbrelWidget
{
    /// <summary>The widget's address, and its id in the Umbrel package.</summary>
    string Id { get; }

    Task<object> ReadAsync(CancellationToken cancellationToken);
}
