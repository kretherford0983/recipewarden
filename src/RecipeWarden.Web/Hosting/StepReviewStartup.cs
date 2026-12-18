using RecipeWarden.Infrastructure.Recipes;

namespace RecipeWarden.Web.Hosting;

/// <summary>
/// BR-141, ADR 0066 (#73): runs the one-time step review on the first start after the upgrade. Later starts find it
/// recorded and do nothing. A failure is logged and tried again on the next start; it never stops the host.
/// </summary>
internal sealed partial class StepReviewStartup(IServiceScopeFactory scopes, ILogger<StepReviewStartup> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => RunAsync(stoppingToken);

    internal async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var review = scope.ServiceProvider.GetRequiredService<StepReviewService>();
            if (await review.RunOnceAsync(cancellationToken).ConfigureAwait(false))
            {
                var listed = await review.CountAsync(cancellationToken).ConfigureAwait(false);
                LogRan(logger, listed);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "One-time step review: {Count} recipe(s) listed for an Admin to check")]
    private static partial void LogRan(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "One-time step review failed; it will run again on the next start")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
