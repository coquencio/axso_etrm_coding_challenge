using AxpoWorker.Models;
using AxpoWorker.Utils;

namespace AxpoWorker.Test
{
    public class ExtensionMethodTest
    {
        [Fact]
        public void ToCsv_WhenPositionsEmpty_ReturnsHeaderOnly()
        {
            // Arrange
            var positions = Array.Empty<HourlyPosition>();
            var expected = $"Local Time,Volume{Environment.NewLine}";

            // Act
            var csv = positions.ToCsv();

            // Assert
            Assert.Equal(expected, csv);
        }

        [Theory]
        [InlineData("23:00", 150d, "150")]
        [InlineData("00:00", 0d, "0")]
        [InlineData("10:00", -20d, "-20")]
        [InlineData("14:00", 123.45d, "123.45")]
        public void ToCsv_FormatsSinglePositionWithInvariantCulture(
            string localTime,
            double volume,
            string expectedVolumeText)
        {
            // Arrange
            var positions = new[]
            {
                new HourlyPosition(localTime, volume, 1)
            };
            var expected = $"Local Time,Volume{Environment.NewLine}{localTime},{expectedVolumeText}{Environment.NewLine}";

            // Act
            var csv = positions.ToCsv();

            // Assert
            Assert.Equal(expected, csv);
        }

        [Fact]
        public void ToCsv_WhenMultiplePositionsExist_WritesAllRowsInOrder()
        {
            // Arrange
            var positions = new[]
            {
                new HourlyPosition("23:00", 150d, 1),
                new HourlyPosition("10:00", 80d, 2),
                new HourlyPosition("22:00", -20.5d, 3)
            };
            var expected = string.Join(
                Environment.NewLine,
                "Local Time,Volume",
                "23:00,150",
                "10:00,80",
                "22:00,-20.5") + Environment.NewLine;

            // Act
            var csv = positions.ToCsv();

            // Assert
            Assert.Equal(expected, csv);
        }
    }
}
