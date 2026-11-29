namespace HashForge.Mining.Jobs;

/// <summary>What asked for a fresh block template. It is written to the log beside the work it led to.</summary>
public enum RefreshTrigger
{
    /// <summary>The periodic refresh between blocks, which picks up new transactions.</summary>
    Routine,

    /// <summary>The node pushed a block announcement over ZeroMQ.</summary>
    BlockAnnounced,

    /// <summary>The poller found that the node's chain tip had moved.</summary>
    ChainTipMoved,

    /// <summary>The pool itself found a block.</summary>
    BlockFound,
}
