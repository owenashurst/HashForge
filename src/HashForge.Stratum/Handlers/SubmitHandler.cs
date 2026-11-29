using HashForge.Domain;
using HashForge.Mining.Shares;
using HashForge.Stratum.Protocol;
using HashForge.Stratum.Sessions;
using Microsoft.Extensions.Logging;

namespace HashForge.Stratum.Handlers;

/// <summary>mining.submit: checks a share and retargets the connection's difficulty when needed.</summary>
public sealed partial class SubmitHandler(
    IShareProcessor shareProcessor,
    IWorkSender workSender,
    TimeProvider timeProvider,
    ILogger<SubmitHandler> logger) : IStratumMethodHandler
{
    private const int UsernameIndex = 0;
    private const int JobIdIndex = 1;
    private const int Extranonce2Index = 2;
    private const int TimeIndex = 3;
    private const int NonceIndex = 4;
    private const int VersionBitsIndex = 5;

    public string Method => "mining.submit";

    public async Task<StratumReply> HandleAsync(StratumSession session, StratumRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(request);

        if (request.GetString(UsernameIndex) is not { } username || session.Workers.Find(username) is not { } worker)
        {
            return StratumReply.Fail(StratumError.Unauthorized);
        }

        var jobId = request.GetString(JobIdIndex) ?? string.Empty;

        // A share is judged by the difficulty its own job went out under, not by whatever the miner's
        // difficulty has since become. A job never sent here has none; it is turned away as stale.
        var jobDifficulty = session.Jobs.DifficultyFor(jobId);
        var submission = new ShareSubmission(
            session.Pool.Name,
            worker,
            jobId,
            session.Extranonce1,
            request.GetString(Extranonce2Index) ?? string.Empty,
            request.GetString(TimeIndex) ?? string.Empty,
            request.GetString(NonceIndex) ?? string.Empty,
            request.GetString(VersionBitsIndex),
            session.VersionMask,
            jobDifficulty ?? session.VarDiff.Difficulty)
        {
            JobWasSent = jobDifficulty is not null,
        };

        var result = await shareProcessor.ProcessAsync(submission, cancellationToken).ConfigureAwait(false);
        session.Shares.Count(result.IsAccepted);
        if (!result.IsAccepted)
        {
            LogRejection(username, submission, result, session.VarDiff.Difficulty);
            return StratumReply.Fail(ToError(result.Outcome));
        }

        // Late shares from a job sent under an earlier difficulty are good, but say nothing about how fast
        // shares arrive at the present one, so they are left out of the count that sets the difficulty.
        if (jobDifficulty != session.VarDiff.Difficulty)
        {
            return StratumReply.Ok();
        }

        session.VarDiff.RecordShare();
        return session.VarDiff.TryRetarget(timeProvider.GetUtcNow()) is null
            ? StratumReply.Ok()
            : StratumReply.Ok(followUp: ct => workSender.SendDifficultyChangeAsync(session, ct));
    }

    /// <summary>Every rejection is logged with what was needed to accept it, so it can be explained afterwards.</summary>
    private void LogRejection(string username, ShareSubmission submission, ShareResult result, double currentDifficulty)
    {
        if (!logger.IsEnabled(LogLevel.Information))
        {
            return;
        }

        var worker = LogText.Clean(username);
        var jobId = LogText.Clean(submission.JobId);
        LogShareRejected(
            result.Outcome,
            worker,
            submission.PoolName,
            jobId,
            submission.JobWasSent,
            result.ActualDifficulty,
            submission.Difficulty,
            currentDifficulty);
    }

    private static StratumError ToError(ShareOutcome outcome) => outcome switch
    {
        ShareOutcome.StaleJob => StratumError.JobNotFound,
        ShareOutcome.Duplicate => StratumError.DuplicateShare,
        ShareOutcome.LowDifficulty => StratumError.LowDifficulty,
        _ => StratumError.Malformed,
    };

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Share rejected as {Outcome} from {Worker} on pool {Pool}: job {JobId} (sent on this connection: {JobWasSent}), "
            + "share difficulty {ShareDifficulty}, the job's difficulty {JobDifficulty}, the miner's now {CurrentDifficulty}")]
    private partial void LogShareRejected(
        ShareOutcome outcome,
        string worker,
        string pool,
        string jobId,
        bool jobWasSent,
        double shareDifficulty,
        double jobDifficulty,
        double currentDifficulty);
}
