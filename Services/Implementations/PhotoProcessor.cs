using SkiaSharp;

namespace Gestor_Equipos.Services.Implementations
{
    // Procesamiento puro (sin DB/IO) de una foto adjunta a cualquier entidad del sistema
    // (CasoTI, Desktop, Peripheral, Asignation, PeripheralAssignment): decodifica con SkiaSharp
    // (misma librería ya usada por MaintenancePdfService para rasterizar firmas, no se agrega
    // dependencia nueva), redimensiona sin upscale y siempre re-codifica a JPEG — un solo
    // content-type real simplifica el servido posterior.
    public static class PhotoProcessor
    {
        public const int MaxDimensionPx = 1280;
        public const int JpegQuality = 80;
        public const long MaxUploadBytes = 8 * 1024 * 1024;
        public const string OutputContentType = "image/jpeg";

        public static (byte[] Bytes, string ContentType) Process(byte[] original)
        {
            // SKBitmap.Decode no siempre devuelve null para datos inválidos — para bytes que no
            // forman ningún códec reconocible lanza ArgumentNullException desde dentro de Skia.
            SKBitmap? decoded;
            try
            {
                decoded = SKBitmap.Decode(original);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                throw new InvalidOperationException("El archivo adjunto no es una imagen válida.", ex);
            }

            if (decoded is null)
            {
                throw new InvalidOperationException("El archivo adjunto no es una imagen válida.");
            }

            using var bitmap = decoded;
            var (targetWidth, targetHeight) = ComputeTargetSize(bitmap.Width, bitmap.Height);

            // bitmap.Resize devuelve un objeto nuevo — solo se dispone aparte cuando
            // efectivamente se creó uno, para no hacer doble-dispose del mismo bitmap original.
            SKBitmap? resizedBitmap = null;
            try
            {
                var bitmapToEncode = bitmap;
                if (targetWidth != bitmap.Width || targetHeight != bitmap.Height)
                {
                    resizedBitmap = bitmap.Resize(new SKImageInfo(targetWidth, targetHeight), SKFilterQuality.Medium)
                        ?? throw new InvalidOperationException("No se pudo procesar la imagen adjunta.");
                    bitmapToEncode = resizedBitmap;
                }

                using var image = SKImage.FromBitmap(bitmapToEncode);
                using var data = image.Encode(SKEncodedImageFormat.Jpeg, JpegQuality);
                return (data.ToArray(), OutputContentType);
            }
            finally
            {
                resizedBitmap?.Dispose();
            }
        }

        private static (int Width, int Height) ComputeTargetSize(int width, int height)
        {
            if (width <= MaxDimensionPx && height <= MaxDimensionPx)
            {
                return (width, height);
            }

            var scale = width >= height
                ? (double)MaxDimensionPx / width
                : (double)MaxDimensionPx / height;

            return (Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
        }
    }
}
