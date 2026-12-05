namespace HashForge.Web.Widgets;

public sealed class UmbrelWidgetOptions
{
    public const string SectionName = "UmbrelWidgets";

    /// <summary>
    /// Serves the figures umbrelOS draws as home screen widgets. Off unless the Umbrel package switches it
    /// on: they name every worker, which the public pages of a pool run elsewhere do not.
    /// </summary>
    public bool Enabled { get; set; }
}
