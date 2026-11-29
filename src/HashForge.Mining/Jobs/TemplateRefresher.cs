using HashForge.Bitcoin.Rpc;
using HashForge.Domain.Formatting;
using Microsoft.Extensions.Logging;

namespace HashForge.Mining.Jobs;

/// <summary>
/// Fetches block templates from the node and publishes them. Requests can come from several places at once
/// (a pushed block announcement, the poller, a block the pool just found); they are handled one at a time so
/// templates are always published in the order the node produced them.
/// </summary>
public sealed partial class TemplateRefresher(
    IBlockTemplateSource templateSource,
    ITemplateSink sink,
    INodeReadiness readiness,
    TimeProvider timeProvider,
    ILogger<TemplateRefresher> logger) : ITemplateRefresher, IDisposable
{
    /// <summary>Bitcoin Core's RPC_CLIENT_NOT_CONNECTED error code.</summary>
    private const int NodeNotConnected = -9;

    /// <summary>Bitcoin Core's RPC_CLIENT_IN_INITIAL_DOWNLOAD error code.</summary>
    private const int NodeInInitialDownload = -10;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile TemplateStatus _status = new(null, DateTimeOffset.MinValue);

    public TemplateStatus Status => _status;

    public void Dispose() => _gate.Dispose();

    public async Task RefreshAsync(RefreshTrigger trigger, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await FetchAndPublishAsync(trigger, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task FetchAndPublishAsync(RefreshTrigger trigger, CancellationToken cancellationToken)
    {
        BlockTemplate template;
        try
        {
            template = await templateSource.GetBlockTemplateAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (BitcoinRpcException exception) when (exception.Code is NodeNotConnected or NodeInInitialDownload)
        {
            readiness.ReportNotReady(exception.Message);
            return;
        }

        readiness.ReportReady();
        var isNewBlock = template.PreviousBlockHash != _status.Tip;

        _status = new TemplateStatus(template.PreviousBlockHash, timeProvider.GetUtcNow())
        {
            RewardSatoshis = template.CoinbaseValue,
            Difficulty = template.Difficulty(),
        };
        sink.Publish(template);

        // Written after publishing, so each line means the work has gone out to the miners.
        LogWorkSent(template, isNewBlock, trigger);
    }

    private void LogWorkSent(BlockTemplate template, bool isNewBlock, RefreshTrigger trigger)
    {
        if (!logger.IsEnabled(LogLevel.Information))
        {
            return;
        }

        var reward = Display.Bitcoin(template.CoinbaseValue);
        var reason = Describe(trigger);
        if (isNewBlock)
        {
            LogNewBlock(template.Height, template.PreviousBlockHash, template.Transactions.Count, reward, reason);
        }
        else
        {
            LogRefreshedWork(template.Height, template.Transactions.Count, reward, reason);
        }
    }

    private static string Describe(RefreshTrigger trigger) => trigger switch
    {
        RefreshTrigger.BlockAnnounced => "the node announced a block over ZeroMQ",
        RefreshTrigger.ChainTipMoved => "polling found a new chain tip",
        RefreshTrigger.BlockFound => "the pool found a block",
        _ => "routine refresh",
    };

    [LoggerMessage(Level = LogLevel.Information, Message = "Now mining block {Height} on top of {PreviousBlockHash}; new work sent to miners with {Transactions} transactions and a {Reward} reward ({Trigger})")]
    private partial void LogNewBlock(int height, string previousBlockHash, int transactions, string reward, string trigger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Refreshed work for block {Height} sent to miners with {Transactions} transactions and a {Reward} reward ({Trigger})")]
    private partial void LogRefreshedWork(int height, int transactions, string reward, string trigger);
}