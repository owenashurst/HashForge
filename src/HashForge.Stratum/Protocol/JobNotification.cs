using System.Globalization;
using HashForge.Bitcoin.Primitives;
using HashForge.Mining.Jobs;

using System.Runtime.CompilerServices;

namespace HashForge.Stratum.Protocol;

/// <summary>Formats the work-related notifications of the Stratum protocol.</summary>
public static class JobNotification
{
    public const string NotifyMethod = "mining.notify";
    public const string SetDifficultyMethod = "mining.set_difficulty";

    private const string UInt32HexFormat = "x8";

    private static readonly ConditionalWeakTable<MiningJob, EncodedNotification> Encoded = [];

    public static string Notify(MiningJob job, bool cleanJobs)
    {
        ArgumentNullException.ThrowIfNull(job);
        return Notify(job, cleanJobs, job.Template.CurrentTime, job.Id);
    }

    /// <summary>
    /// The notification for a job being sent again: under another job number and with a block time other
    /// than the template's, so the miner takes it as work it has not seen.
    /// </summary>
    public static string Notify(MiningJob job, bool cleanJobs, uint time, string jobId)
    {
        ArgumentNullException.ThrowIfNull(job);
        return StratumMessages.Notification(
            NotifyMethod,
            jobId,
            HashHex.ToStratumPreviousHash(job.Template.PreviousBlockHash),
            Convert.ToHexStringLower(job.Coinbase.Prefix),
            Convert.ToHexStringLower(job.Coinbase.Suffix),
            job.MerkleBranch.Select(Convert.ToHexStringLower).ToArray(),
            job.Template.Version.ToString(UInt32HexFormat, CultureInfo.InvariantCulture),
            job.Template.Bits,
            time.ToString(UInt32HexFormat, CultureInfo.InvariantCulture),
            cleanJobs);
    }

    /// <summary>
    /// The same notification as an encoded line, built once per job and reused for every miner it is sent to.
    /// The cache holds on to nothing: an entry goes when its job does.
    /// </summary>
    public static ReadOnlyMemory<byte> NotifyLine(MiningJob job, bool cleanJobs)
    {
        ArgumentNullException.ThrowIfNull(job);
        return Encoded.GetValue(job, static j => new EncodedNotification(j)).Line(cleanJobs);
    }

    /// <summary>
    /// A line for one miner only, carrying its own job number and block time. It is not kept: a job is sent
    /// again to a miner only when that miner's difficulty changes, which is rare next to ordinary job sends.
    /// </summary>
    public static ReadOnlyMemory<byte> NotifyLine(MiningJob job, bool cleanJobs, uint time, string jobId) =>
        EncodedNotification.Encode(Notify(job, cleanJobs, time, jobId));

    public static string SetDifficulty(double difficulty) => StratumMessages.Notification(SetDifficultyMethod, difficulty);
}
