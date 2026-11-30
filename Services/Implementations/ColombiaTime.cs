namespace Gestor_Equipos.Services.Implementations
{
    // Colombia no observa horario de verano — offset fijo UTC-5 todo el año. Se usa un offset
    // fijo en vez de TimeZoneInfo.FindSystemTimeZoneById para no depender de que el SO/contenedor
    // (Windows en desarrollo, Linux en Docker) resuelva igual el identificador de zona horaria.
    public static class ColombiaTime
    {
        private static readonly TimeSpan Offset = TimeSpan.FromHours(-5);

        public static DateTime ToUtc(DateTime colombiaLocalTime) =>
            DateTime.SpecifyKind(colombiaLocalTime - Offset, DateTimeKind.Utc);

        public static DateTime FromUtc(DateTime utc) =>
            DateTime.SpecifyKind(utc + Offset, DateTimeKind.Unspecified);
    }
}
