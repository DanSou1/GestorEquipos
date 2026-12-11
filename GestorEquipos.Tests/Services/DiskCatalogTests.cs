using GestorEquipos.Models.Catalogs;

namespace GestorEquipos.Tests.Services
{
    public class DiskCatalogTests
    {
        [Fact]
        public void TryMatchDetected_ReportedBinaryGb_MatchesNominalCapacity()
        {
            // El agente reporta GiB binarios; un disco "500GB" nominal reporta ~466 GiB reales
            // (500 * 10^9 / 1024^3) — DiskCatalog debe convertir antes de comparar, no comparar
            // el nominal directo contra lo reportado.
            var result = DiskCatalog.TryMatchDetected(466, "HDD", null, out var type, out var capacity);

            Assert.True(result);
            Assert.Equal("HDD", type);
            Assert.Equal("500GB", capacity);
        }

        [Fact]
        public void TryMatchDetected_CapacityWithinBinaryDecimalTolerance_MatchesNominalValue()
        {
            // Un disco "512GB" nominal suele reportar ~476GB reales (binario vs decimal).
            var result = DiskCatalog.TryMatchDetected(476, null, null, out _, out var capacity);

            Assert.True(result);
            Assert.Equal("512GB", capacity);
        }

        [Fact]
        public void TryMatchDetected_CapacityFarOutsideTolerance_LeavesCapacityEmpty()
        {
            var result = DiskCatalog.TryMatchDetected(50, null, null, out var type, out var capacity);

            Assert.False(result);
            Assert.Equal(string.Empty, type);
            Assert.Equal(string.Empty, capacity);
        }

        [Theory]
        [InlineData("HDD", null, "HDD")]
        [InlineData("SSD", "NVMe", "SSD M.2 (NVMe)")]
        [InlineData("SSD", "SATA", "SSD (SATA)")]
        public void TryMatchDetected_MediaAndBusType_ResolvesExpectedDiskType(string mediaType, string? busType, string expectedType)
        {
            var result = DiskCatalog.TryMatchDetected(500, mediaType, busType, out var type, out _);

            Assert.True(result);
            Assert.Equal(expectedType, type);
        }

        [Theory]
        [InlineData("Unspecified", null)]
        [InlineData("SSD", "RAID")]
        [InlineData(null, null)]
        public void TryMatchDetected_AmbiguousMediaType_LeavesTypeEmptyButStillResolvesCapacity(string? mediaType, string? busType)
        {
            var result = DiskCatalog.TryMatchDetected(466, mediaType, busType, out var type, out var capacity);

            Assert.True(result);
            Assert.Equal(string.Empty, type);
            Assert.Equal("500GB", capacity);
        }

        [Fact]
        public void TryMatchDetected_NoCapacityAndNoRecognizableType_ReturnsFalse()
        {
            var result = DiskCatalog.TryMatchDetected(null, "Unspecified", null, out var type, out var capacity);

            Assert.False(result);
            Assert.Equal(string.Empty, type);
            Assert.Equal(string.Empty, capacity);
        }

        [Fact]
        public void TryMatchDetected_TeraByteCapacity_Matches()
        {
            var result = DiskCatalog.TryMatchDetected(1024, "SSD", "NVMe", out var type, out var capacity);

            Assert.True(result);
            Assert.Equal("1TB", capacity);
            Assert.Equal("SSD M.2 (NVMe)", type);
        }
    }
}
