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

            return GetAggregatedTrades(trades);
        }

        private IReadOnlyList<HourlyPosition> GetAggregatedTrades(IEnumerable<PowerTrade> trades)
        {
            ArgumentNullException.ThrowIfNull(trades);

            var volumeByPeriod = new Dictionary<int, double>(24);
            for (int period = 1; period <= 24; period++)
            {
                volumeByPeriod[period] = 0d;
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
                            "Ignoring out-of-range period {Period} with volume {Volume} for trade date {TradeDate:yyyy-MM-dd}.",
                            periodItem.Period,
                            periodItem.Volume,
                            trade.Date);
                        continue;
                    }

                    volumeByPeriod[periodItem.Period] += periodItem.Volume;
                }
            }

            var positions = new List<HourlyPosition>(volumeByPeriod.Count);

            foreach (var entry in volumeByPeriod.OrderBy(x => x.Key))
            {
                // Rule for period starting at 23
                int hour = (22 + entry.Key) % 24;
                string localTime = $"{hour:D2}:00";
                positions.Add(new HourlyPosition(localTime, entry.Value));
            }

            return positions;
        }
    }
}
