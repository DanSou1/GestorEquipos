using Gestor_Equipos.Services.Implementations;
using Xunit;

namespace GestorEquipos.Tests.Services
{
    public class EntityPhotoUploadHelperTests
    {
        [Fact]
        public async Task ProcessAsync_NoFiles_ReturnsAllNulls()
        {
            var storage = new FakeFileStorageService();

            var result = await EntityPhotoUploadHelper.ProcessAsync(storage, null, null, null);

            Assert.Null(result.FotoFileName);
            Assert.Null(result.FotoContentType);
            Assert.Null(result.FotoNovedadFileName);
            Assert.Null(result.FotoNovedadContentType);
            Assert.Null(result.NovedadDescripcion);
            Assert.Empty(storage.Saved);
        }

        [Fact]
        public async Task ProcessAsync_FotoOnly_SavesAndReturnsFileNameAndContentType()
        {
            var storage = new FakeFileStorageService();
            var foto = new FakeFormFile(TestHelpers.CreateTestJpegBytes());

            var result = await EntityPhotoUploadHelper.ProcessAsync(storage, foto, null, null);

            Assert.NotNull(result.FotoFileName);
            Assert.Equal("image/jpeg", result.FotoContentType);
            Assert.Null(result.FotoNovedadFileName);
            Assert.True(storage.Saved.ContainsKey(result.FotoFileName!));
        }

        [Fact]
        public async Task ProcessAsync_FotoNovedadConDescripcion_TrimsAndSavesDescripcion()
        {
            var storage = new FakeFileStorageService();
            var fotoNovedad = new FakeFormFile(TestHelpers.CreateTestJpegBytes());

            var result = await EntityPhotoUploadHelper.ProcessAsync(storage, null, fotoNovedad, "  Golpe en la carcasa  ");

            Assert.NotNull(result.FotoNovedadFileName);
            Assert.Equal("image/jpeg", result.FotoNovedadContentType);
            Assert.Equal("Golpe en la carcasa", result.NovedadDescripcion);
        }

        [Fact]
        public async Task ProcessAsync_DescripcionEnBlanco_NormalizaANull()
        {
            var storage = new FakeFileStorageService();

            var result = await EntityPhotoUploadHelper.ProcessAsync(storage, null, null, "   ");

            Assert.Null(result.NovedadDescripcion);
        }

        [Fact]
        public async Task ProcessAsync_FotoSobreLimiteDeTamano_LanzaInvalidOperationException()
        {
            var storage = new FakeFileStorageService();
            var fotoGigante = new FakeFormFile(new byte[PhotoProcessor.MaxUploadBytes + 1]);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => EntityPhotoUploadHelper.ProcessAsync(storage, fotoGigante, null, null));
            Assert.Empty(storage.Saved);
        }

        [Fact]
        public async Task ProcessAsync_BytesInvalidos_PropagaInvalidOperationExceptionDesdePhotoProcessor()
        {
            var storage = new FakeFileStorageService();
            var archivoInvalido = new FakeFormFile(System.Text.Encoding.UTF8.GetBytes("no soy una imagen"));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => EntityPhotoUploadHelper.ProcessAsync(storage, archivoInvalido, null, null));
        }
    }
}
