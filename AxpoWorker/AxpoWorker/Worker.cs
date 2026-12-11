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
    private readonly TimeZoneInfo _londonTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");


    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        ValidateOptions();

        _logger.LogInformation(
            "Worker started. FolderPath={FolderPath}, MinutesInterval={MinutesInterval}", _options.FolderPath, _options.MinutesInterval);

        await RunExtractSafelyAsync(stoppingToken);

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(_options.MinutesInterval));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                _ = Task.Run(() => RunExtractSafelyAsync(stoppingToken), stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("Worker stopping gracefully.");
        }
        finally
        {
            await DrainInFlightTasksAsync();
            _extractLock.Dispose();
            _logger.LogInformation("Worker stopped cleanly.");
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

    private async Task RunExtractSafelyAsync(CancellationToken stoppingToken)
    {
        DateTime londonNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _londonTimeZone);

        DateTime tradeDate = londonNow.Hour >= 23
            ? londonNow.Date.AddDays(1) // trades start next day
            : londonNow.Date;

        const int maxRetries = 3;

        for (int attempt = 1; attempt <= maxRetries + 1; attempt++)
        {
            if (stoppingToken.IsCancellationRequested)
            {
                return;
            }

            try
            {
                _logger.LogInformation(
                    "Starting extract at London time {LondonTime:yyyy-MM-dd HH:mm} for trade date {TradeDate:yyyy-MM-dd} (attempt {Attempt}).", londonNow, tradeDate, attempt);

                IReadOnlyList<HourlyPosition> positions = await _reportService
                    .GetReportAsync(tradeDate, stoppingToken);

                string csvContent = positions.ToCsv();
                string filePath = await SaveCsvAsync(_options.FolderPath, londonNow, csvContent, stoppingToken);

                _logger.LogInformation("Extract completed successfully. File saved to {FilePath}.", filePath);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (attempt <= maxRetries)
            {
                int delaySeconds = attempt * 5;
                _logger.LogWarning(
                    ex,
                    "Extract attempt {Attempt} failed. Retrying in {DelaySeconds}s...",
                    attempt,
                    delaySeconds);

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Extract failed after {Attempts} attempts for London time {LondonTime:yyyy-MM-dd HH:mm}.",
                    attempt,
                    londonNow);
                return;
            }
        }
    }

    private static async Task<string> SaveCsvAsync(
        string folderPath,
        DateTime londonExtractTime,
        string csvContent,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(folderPath);

        string fileName = $"PowerPosition_{londonExtractTime:yyyyMMdd_HHmm}.csv";
        string finalPath = Path.Combine(folderPath, fileName);
        string tempPath = Path.Combine(folderPath, $".{fileName}.{Guid.NewGuid():N}.tmp");

        await File.WriteAllTextAsync(tempPath, csvContent, Encoding.UTF8, cancellationToken);

        File.Move(tempPath, finalPath, overwrite: true);
        return finalPath;
    }
}