using System.Text;
using HashForge.Mining.Jobs;
using HashForge.Stratum.Protocol;

namespace HashForge.Stratum.Sessions;

/// <summary>
/// Sends one miner its jobs, in strict order, each under the difficulty the miner has just been told.
/// Several senders can race (a new block, a routine refresh, a difficulty change), so every decision is made
/// while holding the wire: what is remembered here is exactly what the miner was sent, in the order it was
/// sent.
/// </summary>
/// <remarks>
/// A difficulty is only ever sent together with a job. Miners differ in what they do with one that arrives
/// on its own: some apply it to the work in hand, others, as the protocol says, only to their next job, and
/// the pool cannot tell which. Sent with a job, it means the same to all of them: this job, this difficulty.
/// </remarks>
public sealed class JobDelivery(MinerChannel channel, VarDiffController varDiff)
{
    private const char LineEnd = '\n';

    private readonly Lock _gate = new();
    private readonly Dictionary<string, double> _difficultyByJob = new(StringComparer.OrdinalIgnoreCase);
    private long _lastSequence = -1;
    private string? _lastPreviousBlockHash;
    private double? _sentDifficulty;

    /// <summary>
    /// The difficulty a job was sent under on this connection, which is the one its shares are judged by
    /// whatever the miner's difficulty has since become. Null when the job was never sent here, or was for
    /// an earlier chain tip: work for such a job was not built for this connection and cannot be valid.
    /// </summary>
    public double? DifficultyFor(string jobId)
    {
        lock (_gate)
        {
            return _difficultyByJob.TryGetValue(jobId, out var difficulty) ? difficulty : null;
        }
    }

    /// <summary>Whether the miner has been sent any job on the chain tip it is working on.</summary>
    public bool HasWork
    {
        get
        {
            lock (_gate)
            {
                return _difficultyByJob.Count > 0;
            }
        }
    }

    public Task SendAsync(MiningJob job, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        return channel.SendEncodedAsync(() => Compose(job), cancellationToken);
    }

    /// <summary>Runs under the channel's write lock, so no other job can be sent between the check and the write.</summary>
    private ReadOnlyMemory<byte>? Compose(MiningJob job)
    {
        bool cleanJobs;
        double? newDifficulty;
        lock (_gate)
        {
            if (job.TemplateSequence < _lastSequence)
            {
                return null;
            }

            // The miner is told to drop its current work exactly when the chain tip it is building on has changed.
            cleanJobs = job.Template.PreviousBlockHash != _lastPreviousBlockHash;
            if (cleanJobs)
            {
                _difficultyByJob.Clear();
            }

            // A miner starts a job it is handed from the beginning, so one it already has is never sent again:
            // it would find, and hand in, the shares it has already been paid for.
            if (_difficultyByJob.ContainsKey(job.Id))
            {
                return null;
            }

            var difficulty = varDiff.Difficulty;
            newDifficulty = difficulty == _sentDifficulty ? null : difficulty;
            _sentDifficulty = difficulty;
            _difficultyByJob[job.Id] = difficulty;
            _lastSequence = job.TemplateSequence;
            _lastPreviousBlockHash = job.Template.PreviousBlockHash;
        }

        var notify = JobNotification.NotifyLine(job, cleanJobs);
        return newDifficulty is { } changed ? (byte[])[.. Encode(JobNotification.SetDifficulty(changed)), .. notify.Span] : notify;
    }

    private static byte[] Encode(string message) => Encoding.UTF8.GetBytes(message + LineEnd);
}
