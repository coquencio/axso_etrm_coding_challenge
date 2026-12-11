using AxpoWorker.Models;
using AxpoWorker.Services;
using AxpoWorker.Utils;
using System.Text;

namespace AxpoWorker;

public sealed class Worker(
        ILogger<Worker> _logger,
        WorkerSettings _options,
        ReportService _reportService) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        ValidateOptions();

        var interval = TimeSpan.FromMinutes(_options.MinutesInterval);
        DateTimeOffset nextExecution = DateTime.UtcNow;

        _logger.LogInformation(
            "Worker started. FolderPath={FolderPath}, MinutesInterval={MinutesInterval}; first extract is immediate.",
            _options.FolderPath,
            _options.MinutesInterval);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                TimeSpan wait = nextExecution - DateTime.UtcNow;
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, stoppingToken);
                }

                stoppingToken.ThrowIfCancellationRequested();

                bool completed = await RunExtractSafelyAsync(nextExecution, stoppingToken);
                if (!completed)
                {
                    if (stoppingToken.IsCancellationRequested)
                    {
                        break;
                    }

                    _logger.LogWarning(
                        "Scheduled extract at {NextExecution:O} remains pending after retries. Retrying it in {RetryDelay} before processing later scheduled extracts.",
                        nextExecution,
                        interval);
                    await Task.Delay(interval, stoppingToken);
                    continue;
                }

                nextExecution = nextExecution.Add(interval);
                if (nextExecution <= DateTime.UtcNow)
                {
                    _logger.LogWarning(
                        "Scheduled extracts are overdue. The next pending execution is {NextExecution:O}; pending executions will run sequentially.",
                        nextExecution);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("Worker stopping gracefully; the active extract was cancelled if still in progress.");
        }
        finally
        {
            _logger.LogInformation("Worker stopped.");
        }
    }

    private void ValidateOptions()
    {
        if (string.IsNullOrWhiteSpace(_options.FolderPath))
            throw new InvalidOperationException("Configuration value 'FolderPath' is required and cannot be empty.");

        if (_options.MinutesInterval <= 0)
            throw new InvalidOperationException(
                $"Configuration value 'MinutesInterval' ({_options.MinutesInterval}) must be greater than zero.");
    }

    private async Task<bool> RunExtractSafelyAsync(
        DateTimeOffset scheduledExecution,
        CancellationToken stoppingToken)
    {
        const int maxRetries = 3;

        for (int attempt = 1; attempt <= maxRetries + 1; attempt++)
        {
            DateTime londonExtractTime = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/London"));
            DateTime tradeDate = londonExtractTime.Hour >= 23
                ? londonExtractTime.Date.AddDays(1)
                : londonExtractTime.Date;

            try
            {
                _logger.LogInformation(
                    "Starting scheduled extract {ScheduledExecution:O} (London time {LondonTime:yyyy-MM-dd HH:mm}) for trade date {TradeDate:yyyy-MM-dd} (attempt {Attempt}).",
                    scheduledExecution,
                    londonExtractTime,
                    tradeDate,
                    attempt);

                IReadOnlyList<HourlyPosition> positions = await _reportService
                    .GetReportAsync(tradeDate, stoppingToken);

                string csvContent = positions.ToCsv();
                string filePath = await SaveCsvAsync(
                    _options.FolderPath,
                    londonExtractTime,
                    csvContent,
                    stoppingToken);

                _logger.LogInformation("Extract completed successfully. File saved to {FilePath}.", filePath);
                return true;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return false;
            }
            catch (Exception ex) when (attempt <= maxRetries)
            {
                int delaySeconds = attempt * 5;
                _logger.LogWarning(
                    ex,
                    "Extract attempt {Attempt} failed. Retrying in {DelaySeconds}s...",
                    attempt,
                    delaySeconds);
                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Extract failed after {Attempts} attempts for scheduled execution {ScheduledExecution:O}. The execution remains pending.",
                    attempt,
                    scheduledExecution);
                return false;
            }
        }

        return false;
    }

    private static async Task<string> SaveCsvAsync(
        string folderPath,
        DateTime londonExtractTime,
        string csvContent,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(folderPath);

        string fileStem = $"PowerPosition_{londonExtractTime:yyyyMMdd_HHmm}";
        string tempPath = Path.Combine(folderPath, $".{fileStem}.{Guid.NewGuid():N}.tmp");

        try
        {
            await File.WriteAllTextAsync(tempPath, csvContent, Encoding.UTF8, cancellationToken);

            for (int collision = 0; ; collision++)
            {
                string suffix = collision == 0 ? string.Empty : $"_{collision:D2}";
                string finalPath = Path.Combine(folderPath, $"{fileStem}{suffix}.csv");

                try
                {
                    File.Move(tempPath, finalPath);
                    return finalPath;
                }
                catch (IOException) when (File.Exists(finalPath))
                {
                    // Preserve an existing extract rather than silently replacing it.
                }
            }
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }
}
