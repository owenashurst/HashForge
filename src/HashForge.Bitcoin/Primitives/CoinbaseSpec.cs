namespace HashForge.Bitcoin.Primitives;

/// <summary>Everything needed to build a coinbase transaction.</summary>
/// <param name="WitnessCommitmentScript">The node's default witness commitment script, when the block has one.</param>
/// <param name="Variant">
/// A number written into the coinbase so that it differs from another built from the same template and
/// payouts. Zero writes nothing.
/// </param>
public sealed record CoinbaseSpec(
    int Height,
    byte[] Tag,
    int ExtranonceSize,
    IReadOnlyList<TransactionOutput> Outputs,
    byte[]? WitnessCommitmentScript,
    uint Variant = 0);
