using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SubtitleQuickEdit.Configuration;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;
using SubtitleQuickEdit.Core.Storage;

namespace Jellyfin.Plugin.SubtitleQuickEdit.Services;

/// <summary>
/// The "Remove old subtitle backups" scheduled task (Dashboard, Scheduled Tasks). It runs once a day and does nothing
/// unless "Remove old backups automatically" is on in the plugin settings.
/// </summary>
public sealed class BackupCleanupTask : IScheduledTask
{
    private readonly ILogger<BackupCleanupTask> logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="BackupCleanupTask"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    public BackupCleanupTask(ILogger<BackupCleanupTask> logger)
    {
        this.logger = logger;
    }

    /// <inheritdoc />
    public string Name => "Remove old subtitle backups";

    /// <inheritdoc />
    public string Key => "SubtitleQuickEditBackupCleanup";

    /// <inheritdoc />
    public string Description => "Removes Subtitle Editor backups older than the age set in the plugin settings. Does nothing while \"Remove old backups automatically\" is off.";

    /// <inheritdoc />
    public string Category => "Subtitle Editor";

    /// <inheritdoc />
    public Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        Plugin? plugin = Plugin.Instance;
        PluginConfiguration config = plugin?.Configuration ?? new PluginConfiguration();
        if (plugin is null || !config.BackupAutoDelete)
        {
            progress.Report(100);
            return Task.CompletedTask;
        }

        int days = Math.Max(1, config.BackupMaxAgeDays);
        var store = new BackupStore(plugin.BackupFolder, config.BackupMode, config.BackupKeepLastSaves);
        BackupCleanupResult result = store.RemoveOlderThan(TimeSpan.FromDays(days), config.BackupAutoDeleteOriginals);
        if (result.Removed > 0 || result.Failed > 0)
        {
            logger.LogInformation(
                "Subtitle Editor removed {Count} backups older than {Days} days ({Bytes} bytes); {Failed} could not be removed.",
                result.Removed,
                days,
                result.Bytes,
                result.Failed);
        }

        progress.Report(100);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        yield return new TaskTriggerInfo { Type = TaskTriggerInfoType.DailyTrigger, TimeOfDayTicks = TimeSpan.FromHours(4).Ticks };
    }
}
