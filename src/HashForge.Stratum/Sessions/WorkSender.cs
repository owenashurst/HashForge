using HashForge.Mining.Jobs;

namespace HashForge.Stratum.Sessions;

public sealed class WorkSender(IJobSource jobSource, TimeProvider timeProvider) : IWorkSender
{
    public async Task SendJobAsync(StratumSession session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Workers.MinerAddress is not { } address)
        {
            return;
        }

        // Checked on every job, not only after a share, so a miner too slow to submit anything still gets
        // its difficulty lowered.
        if (session.VarDiff.TryRetarget(timeProvider.GetUtcNow()) is not null)
        {
            await SendDifficultyChangeAsync(session, cancellationToken).ConfigureAwait(false);
            return;
        }

        var job = await jobSource.GetCurrentJobAsync(session.Pool, address, cancellationToken).ConfigureAwait(false);
        if (job is not null)
        {
            await session.Jobs.SendAsync(job, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task SendDifficultyChangeAsync(StratumSession session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Workers.MinerAddress is not { } address)
        {
            // Not mining yet: the difficulty goes out with the first job.
            return;
        }

        // The job the miner has cannot be sent again, so it gets one of its own. Like every job its coinbase
        // is unlike any other's, so nothing found on it can repeat a share already handed in.
        var job = await jobSource.CreateFreshJobAsync(session.Pool, address, cancellationToken).ConfigureAwait(false);
        if (job is not null)
        {
            await session.Jobs.SendAsync(job, cancellationToken).ConfigureAwait(false);
        }
    }
}
