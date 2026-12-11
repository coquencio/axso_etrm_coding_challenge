using Axpo;
using AxpoWorker.Services;
using Microsoft.Extensions.Logging;
using Moq;

namespace AxpoWorker.Test
{
    public class ReportServiceTest
    {
        private readonly Mock<IPowerTradeGateway> _mockTradeGateway = new();
        private readonly Mock<ILogger<ReportService>> _mockLogger = new();
        private readonly ReportService _sut;

        public ReportServiceTest()
        {
            _sut = new ReportService(_mockTradeGateway.Object, _mockLogger.Object);
        }

        private static PowerTrade CreatePowerTrade(
            DateTime date,
            int periodCount,
            params (int period, double volume)[] overrides)
        {
            var trade = PowerTrade.Create(date, periodCount);
            foreach (var (period, volume) in overrides)
            {
                trade.Periods[period - 1].SetVolume(volume);
            }

            return trade;
        }

        [Fact]
        public async Task GetReport_AggregatesNormalTradingDayAndKeepsPeriodIdentity()
        {
            var date = new DateTime(2025, 1, 15);
            var firstTrade = CreatePowerTrade(date, 24, (1, 100d), (24, 10d));
            var secondTrade = CreatePowerTrade(date, 24, (1, 50d));
            _mockTradeGateway
                .Setup(g => g.GetTradesAsync(date, It.IsAny<CancellationToken>()))
                .ReturnsAsync([firstTrade, secondTrade]);

            var result = await _sut.GetReportAsync(date);

            Assert.Equal(24, result.Count);
            Assert.Equal(Enumerable.Range(1, 24), result.Select(position => position.Period));
            Assert.Equal("23:00", result[0].LocalTime);
            Assert.Equal("00:00", result[1].LocalTime);
            Assert.Equal("22:00", result[23].LocalTime);
            Assert.Equal(150d, result[0].Volume);
            Assert.Equal(10d, result[23].Volume);
        }

        [Fact]
        public async Task GetReport_OnSpringDstDayReturns23PeriodsAndSkipsMissingLocalHour()
        {
            var date = new DateTime(2025, 3, 30);
            var trade = CreatePowerTrade(date, 23, (3, 100d), (4, 200d));
            _mockTradeGateway
                .Setup(g => g.GetTradesAsync(date, It.IsAny<CancellationToken>()))
                .ReturnsAsync([trade]);

            var result = await _sut.GetReportAsync(date);

            Assert.Equal(23, result.Count);
            Assert.Equal(Enumerable.Range(1, 23), result.Select(position => position.Period));
            Assert.Equal(new[] { "23:00", "00:00", "02:00", "03:00" },
                result.Take(4).Select(position => position.LocalTime));
            Assert.DoesNotContain(result, position => position.LocalTime == "01:00");
            Assert.Equal(100d, result[2].Volume);
            Assert.Equal(200d, result[3].Volume);
            Assert.Equal("22:00", result[^1].LocalTime);
        }

        [Fact]
        public async Task GetReport_OnAutumnDstDayKeepsBothDistinctOneOclockPeriods()
        {
            var date = new DateTime(2025, 10, 26);
            var trade = CreatePowerTrade(date, 25, (3, 100d), (4, 200d));
            _mockTradeGateway
                .Setup(g => g.GetTradesAsync(date, It.IsAny<CancellationToken>()))
                .ReturnsAsync([trade]);

            var result = await _sut.GetReportAsync(date);

            Assert.Equal(25, result.Count);
            Assert.Equal(Enumerable.Range(1, 25), result.Select(position => position.Period));
            var repeatedHour = result.Where(position => position.LocalTime == "01:00").ToArray();
            Assert.Equal(2, repeatedHour.Length);
            Assert.Equal(new[] { 3, 4 }, repeatedHour.Select(position => position.Period));
            Assert.Equal(new[] { 100d, 200d }, repeatedHour.Select(position => position.Volume));
            Assert.Equal("23:00", result[0].LocalTime);
            Assert.Equal("22:00", result[^1].LocalTime);
        }

        [Theory]
        [InlineData(2025, 1, 15, 24)]
        [InlineData(2025, 3, 30, 23)]
        [InlineData(2025, 10, 26, 25)]
        public async Task GetReport_WithNoTradesReturnsAllExpectedPeriods(
            int year,
            int month,
            int day,
            int expectedPeriodCount)
        {
            var date = new DateTime(year, month, day);
            _mockTradeGateway
                .Setup(g => g.GetTradesAsync(date, It.IsAny<CancellationToken>()))
                .ReturnsAsync([]);

            var result = await _sut.GetReportAsync(date);

            Assert.Equal(expectedPeriodCount, result.Count);
            Assert.All(result, position => Assert.Equal(0d, position.Volume));
            Assert.Equal(Enumerable.Range(1, expectedPeriodCount), result.Select(position => position.Period));
            Assert.Equal("23:00", result[0].LocalTime);
            Assert.Equal("22:00", result[^1].LocalTime);
        }

        [Fact]
        public async Task GetReport_RequestsTradesForTheSpecifiedTradingDate()
        {
            var date = new DateTime(2025, 5, 17);
            _mockTradeGateway
                .Setup(g => g.GetTradesAsync(date, It.IsAny<CancellationToken>()))
                .ReturnsAsync([]);

            await _sut.GetReportAsync(date);

            _mockTradeGateway.Verify(
                g => g.GetTradesAsync(date, It.IsAny<CancellationToken>()),
                Times.Once);
        }
    }
}
