using HashForge.Domain;

namespace HashForge.Mining.Shares;

/// <summary>A share exactly as a miner submitted it, plus what the pool knows about that miner's session.</summary>
/// <param name="VersionMask">The version-rolling mask negotiated with the miner (zero when not negotiated).</param>
/// <param name="EarlierDifficulties">
/// The difficulties in force shortly before the current one, newest first. Work issued under them may
/// still be on its way, so it is honoured at the difficulty it was mined for.
/// </param>
public sealed record ShareSubmission(
    string PoolName,
    WorkerIdentity Worker,
    string JobId,
    byte[] Extranonce1,
    string Extranonce2Hex,
    string TimeHex,
    string NonceHex,
    string? VersionBitsHex,
    uint VersionMask,
    double Difficulty,
    IReadOnlyList<double> EarlierDifficulties)
{
    /// <summary>
    /// False when the job was never sent on the miner's current connection, such as work carried over a
    /// reconnect. That work was built with another extranonce, so it can only ever be stale.
    /// </summary>
    public bool JobWasSent { get; init; } = true;
}
