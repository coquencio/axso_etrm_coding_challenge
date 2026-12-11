using Axpo;
using AxpoWorker.Models;

namespace AxpoWorker.Services
{
    public sealed class ReportService(IPowerTradeGateway _tradeGateway, ILogger<ReportService> _logger)
    {
        public async Task<IReadOnlyList<HourlyPosition>> GetReportAsync(
            DateTime date,
            CancellationToken cancellationToken = default)
        {
            var trades = await _tradeGateway
                .GetTradesAsync(date.Date, cancellationToken);

            return GetAggregatedTrades(trades, date.Date);
        }

        private IReadOnlyList<HourlyPosition> GetAggregatedTrades(IEnumerable<PowerTrade> trades, DateTime tradeDate)
        {
            ArgumentNullException.ThrowIfNull(trades);

            DateTime localStart = DateTime.SpecifyKind(
                tradeDate.AddDays(-1).Date.AddHours(23),
                DateTimeKind.Unspecified);
            DateTime localEnd = DateTime.SpecifyKind(
                tradeDate.Date.AddHours(23),
                DateTimeKind.Unspecified);
            DateTime startUtc = TimeZoneInfo.ConvertTimeToUtc(localStart, TimeZoneInfo.FindSystemTimeZoneById("Europe/London"));
            DateTime endUtc = TimeZoneInfo.ConvertTimeToUtc(localEnd, TimeZoneInfo.FindSystemTimeZoneById("Europe/London"));
            TimeSpan duration = endUtc - startUtc;

            if (duration.Ticks % TimeSpan.TicksPerHour != 0)
            {
                throw new InvalidOperationException(
                    $"Trading day {tradeDate:yyyy-MM-dd} has a non-hourly UTC duration of {duration}.");
            }

            int periodCount = checked((int)duration.TotalHours);
            var volumeByPeriod = new Dictionary<int, double>(periodCount);
            for (int period = 1; period <= periodCount; period++)
            {
                volumeByPeriod.Add(period, 0d);
            }

            foreach (var trade in trades)
            {
                if (trade.Periods is null)
                {
                    continue;
                }

                foreach (var periodItem in trade.Periods)
                {
                    if (!volumeByPeriod.ContainsKey(periodItem.Period))
                    {
                        _logger.LogWarning(
                            "Ignoring out-of-range period {Period} with volume {Volume} for trade date {TradeDate:yyyy-MM-dd}; expected periods 1 through {PeriodCount}.",
                            periodItem.Period,
                            periodItem.Volume,
                            tradeDate,
                            periodCount);
                        continue;
                    }

                    volumeByPeriod[periodItem.Period] += periodItem.Volume;
                }
            }

            var positions = new List<HourlyPosition>(periodCount);
            foreach (var entry in volumeByPeriod.OrderBy(x => x.Key))
            {
                DateTime periodStartUtc = startUtc.AddHours(entry.Key - 1);
                DateTime localPeriodStart = TimeZoneInfo.ConvertTimeFromUtc(periodStartUtc,TimeZoneInfo.FindSystemTimeZoneById("Europe/London"));
                positions.Add(new HourlyPosition(
                    $"{localPeriodStart:HH:mm}",
                    entry.Value, entry.Key));
            }

            return positions;
        }
    }
}
