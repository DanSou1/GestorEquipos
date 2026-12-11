using GestorEquipos.Models.Catalogs;

namespace GestorEquipos.Tests.Services
{
    public class ManufacturerNameCatalogTests
    {
        [Theory]
        [InlineData("Dell Inc.", "Dell")]
        [InlineData("DELL", "Dell")]
        [InlineData("LENOVO", "Lenovo")]
        [InlineData("Hewlett-Packard", "HP")]
        [InlineData("HP Inc.", "HP")]
        [InlineData("ASUSTeK COMPUTER INC.", "Asus")]
        [InlineData("Acer", "Acer")]
        [InlineData("Micro-Star International Co., Ltd.", "MSI")]
        [InlineData("Gigabyte Technology Co., Ltd.", "Gigabyte")]
        [InlineData("Samsung Electronics Co., Ltd", "Samsung")]
        [InlineData("TOSHIBA", "Toshiba")]
        [InlineData("Apple Inc.", "Apple")]
        [InlineData("Microsoft Corporation", "Microsoft")]
        public void Normalize_KnownManufacturer_ReturnsCleanCanonicalName(string raw, string expected)
        {
            Assert.Equal(expected, ManufacturerNameCatalog.Normalize(raw));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("To be filled by O.E.M.")]
        [InlineData("System manufacturer")]
        [InlineData("Default string")]
        [InlineData("VMware, Inc.")]
        [InlineData("innotek GmbH")]
        [InlineData("Framework Computer Inc.")]
        [InlineData("System76")]
        public void Normalize_PlaceholderOrUnrecognized_ReturnsNull(string? raw)
        {
            Assert.Null(ManufacturerNameCatalog.Normalize(raw));
        }

        [Theory]
        [InlineData("System Product Name")]
        [InlineData("To Be Filled By O.E.M.")]
        [InlineData("Not Applicable")]
        [InlineData("")]
        [InlineData(null)]
        public void IsPlaceholder_PlaceholderMarkers_ReturnsTrue(string? raw)
        {
            Assert.True(ManufacturerNameCatalog.IsPlaceholder(raw));
        }

        [Fact]
        public void IsPlaceholder_RealModelName_ReturnsFalse()
        {
            Assert.False(ManufacturerNameCatalog.IsPlaceholder("OptiPlex 7090"));
        }
    }
}
