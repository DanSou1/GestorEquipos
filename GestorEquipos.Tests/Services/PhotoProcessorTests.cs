using Gestor_Equipos.Services.Implementations;
using SkiaSharp;
using Xunit;

namespace GestorEquipos.Tests.Services
{
    public class PhotoProcessorTests
    {
        private static byte[] CreateBitmapBytes(int width, int height, SKEncodedImageFormat format)
        {
            using var bitmap = new SKBitmap(width, height);
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.CornflowerBlue);
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(format, 90);
            return data.ToArray();
        }

        [Fact]
        public void Process_ValidJpeg_ReturnsJpegContentType()
        {
            var bytes = CreateBitmapBytes(100, 100, SKEncodedImageFormat.Jpeg);

            var (_, contentType) = PhotoProcessor.Process(bytes);

            Assert.Equal("image/jpeg", contentType);
        }

        [Fact]
        public void Process_ValidPng_ReturnsJpegContentType()
        {
            var bytes = CreateBitmapBytes(100, 100, SKEncodedImageFormat.Png);

            var (_, contentType) = PhotoProcessor.Process(bytes);

            Assert.Equal("image/jpeg", contentType);
        }

        [Fact]
        public void Process_LargeImage_ScalesDownToMaxDimensionPx()
        {
            var bytes = CreateBitmapBytes(PhotoProcessor.MaxDimensionPx + 500, 100, SKEncodedImageFormat.Jpeg);

            var (processedBytes, _) = PhotoProcessor.Process(bytes);

            using var resultBitmap = SKBitmap.Decode(processedBytes);
            Assert.NotNull(resultBitmap);
            Assert.True(resultBitmap!.Width <= PhotoProcessor.MaxDimensionPx);
            Assert.True(resultBitmap.Height <= PhotoProcessor.MaxDimensionPx);
        }

        [Fact]
        public void Process_SmallImage_DoesNotUpscale()
        {
            var bytes = CreateBitmapBytes(20, 15, SKEncodedImageFormat.Jpeg);

            var (processedBytes, _) = PhotoProcessor.Process(bytes);

            using var resultBitmap = SKBitmap.Decode(processedBytes);
            Assert.NotNull(resultBitmap);
            Assert.Equal(20, resultBitmap!.Width);
            Assert.Equal(15, resultBitmap.Height);
        }

        [Fact]
        public void Process_WithCustomMaxDimension_ScalesDownToThatValueInsteadOfDefault()
        {
            // CasoTIService pasa 200 en vez del default 1280 — el resto de módulos
            // (Desktop/Peripheral/...) no pasan nada y siguen usando 1280 sin cambios.
            var bytes = CreateBitmapBytes(1000, 500, SKEncodedImageFormat.Jpeg);

            var (processedBytes, _) = PhotoProcessor.Process(bytes, maxDimensionPx: 200);

            using var resultBitmap = SKBitmap.Decode(processedBytes);
            Assert.NotNull(resultBitmap);
            Assert.Equal(200, resultBitmap!.Width);
            Assert.Equal(100, resultBitmap.Height);
        }

        [Fact]
        public void Process_InvalidBytes_ThrowsInvalidOperationException()
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes("no soy una imagen");

            Assert.Throws<InvalidOperationException>(() => PhotoProcessor.Process(bytes));
        }
    }
}
