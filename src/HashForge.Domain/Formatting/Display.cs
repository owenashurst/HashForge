using System.Globalization;

namespace HashForge.Domain.Formatting;

/// <summary>Turns raw numbers into text people can read at a glance.</summary>
public static class Display
{
    public const string None = "–";
    public const long SatoshisPerBitcoin = 100_000_000;

    private const double UnitStep = 1000;
    private const int ShortPrefixLength = 10;
    private const int ShortSuffixLength = 6;

    // Below this a rate would be rounded to "0%", which would hide rejections that did happen.
    private const double SmallestShownPercent = 0.005;
    private const string BelowSmallestPercent = "<0.01%";

    // A chance below this reads better as "1 in 250" than as a percentage full of zeros.
    private const double SmallestPercentChance = 0.01;
    private const double NearCertainChance = 0.9995;
    private const string NearCertain = ">99.9%";

    private const double SecondsPerMinute = 60;
    private const double SecondsPerHour = 3600;
    private const double SecondsPerDay = 86_400;
    private const double SecondsPerYear = 365.25 * SecondsPerDay;

    // Each unit is used until the next one up would read as at least two.
    private const double UnitChangeover = 2;
    private const double Million = 1e6;
    private const double Billion = 1e9;
    private const double Trillion = 1e12;
    private const double FourFigures = 10_000;

    private static readonly string[] HashrateUnits = ["H/s", "kH/s", "MH/s", "GH/s", "TH/s", "PH/s", "EH/s", "ZH/s"];
    private static readonly string[] DifficultyUnits = ["", "K", "M", "G", "T", "P", "E", "Z"];
    private static readonly string[] ByteUnits = ["B", "kB", "MB", "GB", "TB"];
    private static readonly string[] CountUnits = ["", "K", "M", "B", "T"];

    public static string Hashrate(double hashesPerSecond) => Scale(hashesPerSecond, HashrateUnits);

    public static string Difficulty(double difficulty) => Scale(difficulty, DifficultyUnits);

    public static string Bytes(long bytes) => Scale(bytes, ByteUnits);

    /// <summary><see cref="Hashrate"/> to three figures, for a space only a few characters wide: "105 TH/s".</summary>
    public static string ShortHashrate(double hashesPerSecond) => Hashrate(ToThreeFigures(hashesPerSecond));

    /// <summary><see cref="Difficulty"/> to three figures, for a space only a few characters wide: "396 M".</summary>
    public static string ShortDifficulty(double difficulty) => Difficulty(ToThreeFigures(difficulty));

    public static string Percent(double percent) => percent.ToString("0.##", CultureInfo.InvariantCulture) + "%";

    public static string Count(long value) => value.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>The share of handed-in work that was rejected, e.g. "0.12%"; a dash before the first share.</summary>
    public static string RejectRate(long accepted, long rejected) =>
        Domain.RejectRate.Percent(accepted, rejected) switch
        {
            null => None,
            > 0 and < SmallestShownPercent => BelowSmallestPercent,
            { } percent => Percent(percent),
        };

    public static string Bitcoin(long satoshis) =>
        ((decimal)satoshis / SatoshisPerBitcoin).ToString("0.00000000", CultureInfo.InvariantCulture) + " BTC";

    /// <summary>
    /// A chance from 0 to 1 as people say it: "12.5%" when it is likely enough for a percentage to mean
    /// something, "1 in 60,600" when it is not. A dash when the chance is unknown.
    /// </summary>
    public static string Chance(double? probability) => probability switch
    {
        null or double.NaN => None,
        <= 0 => "0%",
        >= NearCertainChance => NearCertain,
        >= SmallestPercentChance => Percent(probability.Value * 100),
        _ => $"1 in {Rounded(1 / probability.Value)}",
    };

    /// <summary>
    /// <see cref="Chance"/> for a space only a few characters wide: "12.5%", "1 in 2,320", "1 in 69.6K",
    /// "1 in 15.1M".
    /// </summary>
    public static string ShortChance(double? probability)
    {
        if (probability is not (> 0 and < SmallestPercentChance))
        {
            return Chance(probability);
        }

        var odds = 1 / probability.Value;
        if (odds < FourFigures || !double.IsFinite(odds))
        {
            return Chance(probability);
        }

        // Rounded before the unit is chosen, so that 999,999 reads "1M" and not "1,000K".
        var rounded = ToThreeFigures(odds);
        var unit = (int)Math.Floor(Math.Log10(rounded) + 1e-9) / 3;
        return unit < CountUnits.Length
            ? $"1 in {ThreeFigures(rounded / Math.Pow(UnitStep, unit))}{CountUnits[unit]}"
            : $"1 in >999{CountUnits[^1]}";
    }

    /// <summary>A length of time in the largest unit that suits it, e.g. "3.5 days" or "165 years"; a dash when unknown.</summary>
    public static string Duration(double? seconds) => seconds switch
    {
        null or double.NaN or < 0 => None,
        < 1 => "under a second",
        < UnitChangeover * SecondsPerMinute => $"{Rounded(seconds.Value)} seconds",
        < UnitChangeover * SecondsPerHour => $"{Rounded(seconds.Value / SecondsPerMinute)} minutes",
        < UnitChangeover * SecondsPerDay => $"{Rounded(seconds.Value / SecondsPerHour)} hours",
        < UnitChangeover * SecondsPerYear => $"{Rounded(seconds.Value / SecondsPerDay)} days",
        _ => $"{Rounded(seconds.Value / SecondsPerYear)} years",
    };

    /// <summary>How long ago something happened, e.g. "5m ago".</summary>
    public static string Age(DateTimeOffset? timestamp, DateTimeOffset now)
    {
        if (timestamp is not { } then)
        {
            return "never";
        }

        var elapsed = now - then;
        return elapsed switch
        {
            _ when elapsed < TimeSpan.FromMinutes(1) => $"{Math.Max((int)elapsed.TotalSeconds, 0)}s ago",
            _ when elapsed < TimeSpan.FromHours(1) => $"{(int)elapsed.TotalMinutes}m ago",
            _ when elapsed < TimeSpan.FromDays(1) => $"{(int)elapsed.TotalHours}h ago",
            _ => $"{(int)elapsed.TotalDays}d ago",
        };
    }

    /// <summary>Shortens a long address or hash to its start and end.</summary>
    public static string Shorten(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length <= ShortPrefixLength + ShortSuffixLength + 1)
        {
            return value;
        }

        // Cut between whole characters: a worker's name can end the value, and an accented letter or an
        // emoji is stored as several parts that must stay together to be shown.
        var characters = new StringInfo(value);
        var count = characters.LengthInTextElements;
        return count <= ShortPrefixLength + ShortSuffixLength + 1
            ? value
            : $"{characters.SubstringByTextElements(0, ShortPrefixLength)}…{characters.SubstringByTextElements(count - ShortSuffixLength)}";
    }

    /// <summary>A number to about three figures, with the very large ones in words: "4.2", "165", "60,600", "8.7 million".</summary>
    private static string Rounded(double value)
    {
        if (!double.IsFinite(value))
        {
            return "countless";
        }

        return value switch
        {
            >= Trillion => "over a trillion",
            >= Billion => $"{ThreeFigures(value / Billion)} billion",
            >= Million => $"{ThreeFigures(value / Million)} million",
            _ => ThreeFigures(value),
        };
    }

    private static string ThreeFigures(double value)
    {
        if (value <= 0)
        {
            return "0";
        }

        var rounded = ToThreeFigures(value);
        return rounded.ToString(rounded < 100 ? "0.##" : "N0", CultureInfo.InvariantCulture);
    }

    private static double ToThreeFigures(double value)
    {
        if (!double.IsFinite(value) || value <= 0)
        {
            return value;
        }

        const int Figures = 3;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)) - (Figures - 1));
        return Math.Round(value / magnitude) * magnitude;
    }

    private static string Scale(double value, string[] units)
    {
        if (!double.IsFinite(value) || value <= 0)
        {
            return $"0 {units[0]}".TrimEnd();
        }

        var unit = Math.Min((int)Math.Floor(Math.Log(value, UnitStep)), units.Length - 1);
        unit = Math.Max(unit, 0);
        var scaled = value / Math.Pow(UnitStep, unit);
        return $"{scaled.ToString("0.##", CultureInfo.InvariantCulture)} {units[unit]}".TrimEnd();
    }
}
