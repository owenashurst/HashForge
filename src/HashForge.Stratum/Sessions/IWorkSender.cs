namespace HashForge.Stratum.Sessions;

/// <summary>
/// Sends miners their work. A miner's difficulty is never sent on its own: it goes out with a job, and that
/// job's shares are judged by it.
/// </summary>
public interface IWorkSender
{
    /// <summary>
    /// Sends the miner the job it should be working on, unless it already has it. Jobs are delivered in
    /// order; an out-of-date one is dropped.
    /// </summary>
    Task SendJobAsync(StratumSession session, CancellationToken cancellationToken);

    /// <summary>
    /// Delivers a changed difficulty at once, with a new job of the miner's own on the current template.
    /// Many miners take no notice of a difficulty until their next job, so waiting for the next template
    /// would leave the miner at the old difficulty while the pool counted its shares against the new one.
    /// </summary>
    Task SendDifficultyChangeAsync(StratumSession session, CancellationToken cancellationToken);
}
