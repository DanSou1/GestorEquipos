namespace Gestor_Equipos.Services.Implementations
{
    // Calculadora de minutos hábiles para el SLA de Casos TI: horario propio (distinto del que usa
    // AppointmentScheduleRules para agendar citas) de 8:00-17:00 con almuerzo de 12:30-13:30,
    // lunes a viernes, excluyendo festivos colombianos (ColombianHolidayCalendar). Cualquier
    // tiempo fuera de esa ventana (de noche, fin de semana, festivo) no suma minutos — así un caso
    // abierto un viernes a las 6pm "empieza a contar" recién el lunes 8am, sin necesidad de un
    // paso explícito de "adelantar" la fecha de inicio: la intersección día por día ya lo resuelve.
    public static class CasoTIBusinessHoursCalculator
    {
        public static readonly TimeOnly WorkDayStart = new(8, 0);
        public static readonly TimeOnly WorkDayEnd = new(17, 0);
        public static readonly TimeOnly LunchStart = new(12, 30);
        public static readonly TimeOnly LunchEnd = new(13, 30);

        // Colombia no observa horario de verano: offset fijo de -5 horas respecto a UTC todo el
        // año. Más confiable que TimeZoneInfo.FindSystemTimeZoneById("America/Bogota"), que
        // depende de que el contenedor tenga tzdata instalado.
        private static readonly TimeSpan BogotaOffset = TimeSpan.FromHours(-5);

        public static double BusinessMinutesBetween(DateTime startUtc, DateTime endUtc)
        {
            if (endUtc <= startUtc)
            {
                return 0;
            }

            var start = startUtc.Add(BogotaOffset);
            var end = endUtc.Add(BogotaOffset);

            double totalMinutes = 0;
            var day = DateOnly.FromDateTime(start);
            var lastDay = DateOnly.FromDateTime(end);

            while (day <= lastDay)
            {
                totalMinutes += MinutesOnDay(day, start, end);
                day = day.AddDays(1);
            }

            return totalMinutes;
        }

        private static double MinutesOnDay(DateOnly day, DateTime rangeStart, DateTime rangeEnd)
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || ColombianHolidayCalendar.IsHoliday(day))
            {
                return 0;
            }

            return OverlapMinutes(day, WorkDayStart, LunchStart, rangeStart, rangeEnd)
                 + OverlapMinutes(day, LunchEnd, WorkDayEnd, rangeStart, rangeEnd);
        }

        private static double OverlapMinutes(DateOnly day, TimeOnly windowStart, TimeOnly windowEnd, DateTime rangeStart, DateTime rangeEnd)
        {
            var overlapStart = Max(day.ToDateTime(windowStart), rangeStart);
            var overlapEnd = Min(day.ToDateTime(windowEnd), rangeEnd);

            return overlapEnd > overlapStart ? (overlapEnd - overlapStart).TotalMinutes : 0;
        }

        private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;
        private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
    }
}
