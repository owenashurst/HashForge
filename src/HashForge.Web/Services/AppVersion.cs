using System.Reflection;

namespace HashForge.Web.Services;

/// <summary>Reads the release number the build stamped on this program.</summary>
public sealed class AppVersion : IAppVersion
{
    private const string Unknown = "0.0.0";
    private const char BuildDetailSeparator = '+';

    public AppVersion()
        : this(typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion)
    {
    }

    internal AppVersion(string? stamped) => Current = ReleaseNumber(stamped);

    public string Current { get; }

    // A build made inside a git checkout adds "+<commit>" to the number. Callers compare this with the
    // version a store lists, so they are given the number alone.
    private static string ReleaseNumber(string? stamped)
    {
        var number = stamped?.Split(BuildDetailSeparator)[0].Trim();
        return string.IsNullOrEmpty(number) ? Unknown : number;
    }
}
