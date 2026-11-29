namespace HashForge.Mining.Jobs;

/// <summary>A job's unique id and the sequence number of the template it is built from.</summary>
public sealed record JobIdentity(string Id, long TemplateSequence)
{
    /// <summary>
    /// Written into the job's coinbase so that no two jobs have the same one. Shares are told apart by
    /// their block header hash and remembered job by job; some miners search by changing the block time
    /// and never the extranonce, so two jobs with the same coinbase would have them hand in the very same
    /// work twice. Templates between blocks can be identical, so the template alone does not prevent that.
    /// </summary>
    public uint CoinbaseVariant { get; init; }
}
