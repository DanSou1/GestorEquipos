using GestorEquipos.Models.Catalogs;

namespace GestorEquipos.Tests.Services
{
    public class ProcessorCatalogTests
    {
        [Theory]
        [InlineData("Intel(R) Core(TM) i5-10400 CPU @ 2.90GHz", "Intel", "Core", "i5", "10ma Gen")]
        [InlineData("Intel(R) Core(TM) i7-1165G7 CPU @ 2.80GHz", "Intel", "Core", "i7", "11va Gen")]
        [InlineData("Intel(R) Core(TM) i7-1255U", "Intel", "Core", "i7", "12va Gen")]
        [InlineData("Intel(R) Core(TM) i7-8250U CPU @ 1.60GHz", "Intel", "Core", "i7", "8va Gen")]
        [InlineData("Intel(R) Core(TM) i7-4790 CPU @ 3.60GHz", "Intel", "Core", "i7", "4ta Gen")]
        [InlineData("Intel(R) Core(TM) i9-13900K", "Intel", "Core", "i9", "13va Gen")]
        [InlineData("Intel(R) Core(TM) i9-9900K CPU @ 3.60GHz", "Intel", "Core", "i9", "9na Gen")]
        public void TryMatchDetected_IntelCore_ResolvesExpectedCombination(
            string raw, string expectedBrand, string expectedFamily, string expectedSeries, string expectedGen)
        {
            var result = ProcessorCatalog.TryMatchDetected(raw, out var brand, out var family, out var series, out var gen);

            Assert.True(result);
            Assert.Equal(expectedBrand, brand);
            Assert.Equal(expectedFamily, family);
            Assert.Equal(expectedSeries, series);
            Assert.Equal(expectedGen, gen);
        }

        [Theory]
        [InlineData("Intel(R) Celeron(R) CPU N4020", "Celeron")]
        [InlineData("Intel(R) Pentium(R) Silver N5030", "Pentium")]
        [InlineData("Intel(R) Xeon(R) CPU E5-2680", "Xeon")]
        public void TryMatchDetected_IntelNoSubSeriesFamily_ResolvesWithNoSubSeriesMarker(string raw, string expectedFamily)
        {
            var result = ProcessorCatalog.TryMatchDetected(raw, out var brand, out var family, out var series, out var gen);

            Assert.True(result);
            Assert.Equal("Intel", brand);
            Assert.Equal(expectedFamily, family);
            Assert.Equal(ProcessorCatalog.NoSubSeriesValue, series);
            Assert.Equal(ProcessorCatalog.NoSubSeriesValue, gen);
        }

        [Theory]
        [InlineData("AMD Ryzen 5 3600 6-Core Processor", "AMD", "Ryzen", "Ryzen 5", "Serie 3000")]
        [InlineData("AMD Ryzen 7 5800X 8-Core Processor", "AMD", "Ryzen", "Ryzen 7", "Serie 5000")]
        [InlineData("AMD Ryzen 9 7950X", "AMD", "Ryzen", "Ryzen 9", "Serie 7000")]
        public void TryMatchDetected_AmdRyzen_ResolvesExpectedCombination(
            string raw, string expectedBrand, string expectedFamily, string expectedSeries, string expectedGen)
        {
            var result = ProcessorCatalog.TryMatchDetected(raw, out var brand, out var family, out var series, out var gen);

            Assert.True(result);
            Assert.Equal(expectedBrand, brand);
            Assert.Equal(expectedFamily, family);
            Assert.Equal(expectedSeries, series);
            Assert.Equal(expectedGen, gen);
        }

        [Fact]
        public void TryMatchDetected_AmdAthlon_ResolvesWithNoSubSeriesMarker()
        {
            var result = ProcessorCatalog.TryMatchDetected("AMD Athlon Silver 3050U", out var brand, out var family, out var series, out var gen);

            Assert.True(result);
            Assert.Equal("AMD", brand);
            Assert.Equal("Athlon", family);
            Assert.Equal(ProcessorCatalog.NoSubSeriesValue, series);
            Assert.Equal(ProcessorCatalog.NoSubSeriesValue, gen);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Apple M2")]
        [InlineData("Qualcomm Snapdragon 8cx")]
        [InlineData("Intel(R) Core(TM) i5 (sin modelo)")]
        public void TryMatchDetected_UnrecognizedCpu_ReturnsFalseAndLeavesOutputsEmpty(string? raw)
        {
            var result = ProcessorCatalog.TryMatchDetected(raw, out var brand, out var family, out var series, out var gen);

            Assert.False(result);
            Assert.Equal(string.Empty, brand);
            Assert.Equal(string.Empty, family);
            Assert.Equal(string.Empty, series);
            Assert.Equal(string.Empty, gen);
        }
    }
}
