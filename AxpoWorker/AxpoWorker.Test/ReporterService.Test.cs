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

        private readonly ReportService _SUT;

        public ReportServiceTest()
        {
            _SUT = new ReportService(_mockTradeGateway.Object, _mockLogger.Object);
        }
        #region private helper
        private static PowerTrade CreatePowerTrade(DateTime date, params (int period, double volume)[] overrides)
        {
            var trade = PowerTrade.Create(date, 24);

            foreach (var (period, volume) in overrides)
            {
                trade.Periods[period - 1].SetVolume(volume);
            }

            return trade;
        }

        #endregion

        #region Tests
        [Theory]
        [InlineData(100d, 150d, 250d)]
        [InlineData(50d, 75d, 125d)]
        public async Task GetReport_WhenMultipleTradesExist_AggregatesVolumesPerHourStartingAt2300(double firstPeriodVolumeTrade1, double firstPeriodVolumeTrade2, double expectedVolumePeriod1)
        {
            // Arrange
            var date = new DateTime(2014, 12, 20);
            var trade1 = CreatePowerTrade(date, (1, firstPeriodVolumeTrade1), (2, 50d));
            var trade2 = CreatePowerTrade(date, (1, firstPeriodVolumeTrade2), (2, 50d));

            _mockTradeGateway
                .Setup(g => g.GetTradesAsync(date))
                .ReturnsAsync([trade1, trade2]);

            // Act
            var result = await _SUT.GetReportAsync(date);

            // Assert
            Assert.Equal(24, result.Count);
            Assert.Equal("23:00", result[0].LocalTime);
            Assert.Equal(expectedVolumePeriod1, result[0].Volume);
        }

        [Fact]
        public async Task GetReport_MapsPeriod1To2300AndPeriod2To0000AndPeriod24To2200()
        {
            // Arrange
            var date = new DateTime(2014, 12, 20);
            var trade1 = CreatePowerTrade(date, (1, 100d), (2, 50d));
            var trade2 = CreatePowerTrade(date, (1, 200d), (2, 50d));

            _mockTradeGateway
                .Setup(g => g.GetTradesAsync(date))
                .ReturnsAsync([trade1, trade2]);

            // Act
            var result = await _SUT.GetReportAsync(date);

            // Assert
            Assert.Equal("23:00", result[0].LocalTime);
            Assert.Equal("00:00", result[1].LocalTime);
            Assert.Equal("22:00", result[23].LocalTime);
        }

        [Fact]
        public async Task GetReport_WhenNoTradesReturned_Returns24HoursWithZeroVolume()
        {
            // Arrange
            var date = new DateTime(2014, 12, 20);

            _mockTradeGateway
                .Setup(g => g.GetTradesAsync(date))
                .ReturnsAsync([]);

            // Act
            var result = await _SUT.GetReportAsync(date);

            // Assert
            Assert.Equal(24, result.Count);
            Assert.True(result.All(r => r.Volume == 0));
        }

        [Fact]
        public async Task GetReport_WhenTradesCancelOutToZero_PreservesZeroVolumeEntry()
        {
            // Arrange
            var date = new DateTime(2014, 12, 20);
            var trade1 = CreatePowerTrade(date, (1, 100d), (2, 50d));
            var trade2 = CreatePowerTrade(date, (1, -100d), (2, -50d));

            _mockTradeGateway
                .Setup(g => g.GetTradesAsync(date))
                .ReturnsAsync([trade1, trade2]);

            // Act
            var result = await _SUT.GetReportAsync(date);

            // Assert
            Assert.Equal(24, result.Count);
            Assert.Equal("23:00", result[0].LocalTime);
            Assert.Equal(0, result[0].Volume);
        }

        [Fact]
        public async Task GetReport_RequestsTradesForTheSpecifiedDate()
        {
            // Arrange
            var date = new DateTime(2025, 5, 17);

            _mockTradeGateway
                .Setup(g => g.GetTradesAsync(date))
                .ReturnsAsync([]);

            // Act
            await _SUT.GetReportAsync(date);

            // Assert
            _mockTradeGateway.Verify(
                g => g.GetTradesAsync(date),
                Times.Once);
        }
        #endregion
    }
}
