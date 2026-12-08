namespace HashForge.Mining.Notifications;

/// <summary>
/// The addresses a notification may be about, written as one list in a setting. An empty list means every
/// address, so the pool announces everything unless it is told to watch particular miners.
/// </summary>
public sealed class AddressFilter
{
    private static readonly char[] Separators = [',', ';', ' ', '\t', '\r', '\n'];

    private readonly HashSet<string> _addresses;

    private AddressFilter(IEnumerable<string> addresses) =>
        _addresses = new HashSet<string>(addresses, StringComparer.OrdinalIgnoreCase);

    /// <summary>Everything the pool sees, which is what an empty setting means.</summary>
    public bool IncludesEveryone => _addresses.Count == 0;

    public static AddressFilter Parse(string? setting) => new(Split(setting));

    /// <summary>The addresses written in a setting, separated by commas, semicolons or spaces.</summary>
    public static IReadOnlyList<string> Split(string? setting) =>
        setting?.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];

    public bool Includes(string address) => IncludesEveryone || _addresses.Contains(address);
}
