using Gestor_Equipos.Services.Implementations;
using Xunit;

namespace GestorEquipos.Tests.Services
{
    // Todas las fechas se dan en UTC; la calculadora resta 5 horas internamente para obtener la
    // hora local de Bogotá (Colombia no tiene horario de verano). Los comentarios documentan la
    // hora LOCAL equivalente para que el caso se pueda razonar sin hacer la resta mentalmente.
    public class CasoTIBusinessHoursCalculatorTests
    {
        // Lunes 2026-12-07 (día hábil fijo, no cae en feriado). Viernes de esa misma semana:
        // 2026-12-11. Sábado 2026-12-12, Domingo 2026-12-13, Lunes siguiente 2026-12-14.
        private static DateTime Utc(int year, int month, int day, int hour, int minute) =>
            new(year, month, day, hour, minute, 0, DateTimeKind.Utc);

        [Fact]
        public void BusinessMinutesBetween_SameDayWithinMorningWindow_ReturnsExactMinutes()
        {
            // Local 9:00-11:00 del lunes -> UTC 14:00-16:00 (local = UTC-5).
            var start = Utc(2026, 12, 7, 14, 0);
            var end = Utc(2026, 12, 7, 16, 0);

            Assert.Equal(120, CasoTIBusinessHoursCalculator.BusinessMinutesBetween(start, end));
        }

        [Fact]
        public void BusinessMinutesBetween_SpanningLunch_ExcludesLunchHour()
        {
            // Local lunes 12:00-14:00 -> UTC 17:00-19:00. Almuerzo 12:30-13:30 se excluye:
            // 30 min (12:00-12:30) + 30 min (13:30-14:00) = 60 min.
            var start = Utc(2026, 12, 7, 17, 0);
            var end = Utc(2026, 12, 7, 19, 0);

            Assert.Equal(60, CasoTIBusinessHoursCalculator.BusinessMinutesBetween(start, end));
        }

        [Fact]
        public void BusinessMinutesBetween_CreatedFridayNightResolvedMondayMorning_StartsCountingNextBusinessDay()
        {
            // Local viernes 2026-12-11 18:00 (fuera de horario) -> UTC 23:00 el mismo día.
            // Local lunes 2026-12-14 09:00 -> UTC 14:00.
            // El viernes después de las 17:00, y todo el fin de semana, no aportan minutos; el
            // lunes solo cuentan los 60 min entre 8:00 y 9:00.
            var start = Utc(2026, 12, 11, 23, 0);
            var end = Utc(2026, 12, 14, 14, 0);

            Assert.Equal(60, CasoTIBusinessHoursCalculator.BusinessMinutesBetween(start, end));
        }

        [Fact]
        public void BusinessMinutesBetween_SpanningChristmasHoliday_ExcludesHolidayAndWeekend()
        {
            // Local jueves 2026-12-24 16:00 -> UTC 21:00. Local lunes 2026-12-28 09:00 -> UTC 14:00.
            // Jueves aporta 60 min (16:00-17:00); viernes 25-dic es Navidad (0); sáb/dom (0);
            // lunes aporta 60 min (8:00-9:00). Total 120 min.
            var start = Utc(2026, 12, 24, 21, 0);
            var end = Utc(2026, 12, 28, 14, 0);

            Assert.Equal(120, CasoTIBusinessHoursCalculator.BusinessMinutesBetween(start, end));
        }

        [Fact]
        public void BusinessMinutesBetween_ResolvedAfterWorkDayEnd_CapsAtWorkDayEnd()
        {
            // Local lunes 16:00 -> UTC 21:00. Local lunes 23:00 (mismo día, de noche) -> UTC 04:00
            // del día siguiente. Solo cuentan los 60 min entre 16:00 y 17:00; nada después de las 17:00.
            var start = Utc(2026, 12, 7, 21, 0);
            var end = Utc(2026, 12, 8, 4, 0);

            Assert.Equal(60, CasoTIBusinessHoursCalculator.BusinessMinutesBetween(start, end));
        }

        [Fact]
        public void BusinessMinutesBetween_EntirelyWithinWeekend_ReturnsZero()
        {
            // Sábado 2026-12-12 a domingo 2026-12-13, íntegramente en fin de semana.
            var start = Utc(2026, 12, 12, 15, 0);
            var end = Utc(2026, 12, 13, 15, 0);

            Assert.Equal(0, CasoTIBusinessHoursCalculator.BusinessMinutesBetween(start, end));
        }

        [Fact]
        public void BusinessMinutesBetween_EndBeforeOrEqualStart_ReturnsZero()
        {
            var sameInstant = Utc(2026, 12, 7, 14, 0);

            Assert.Equal(0, CasoTIBusinessHoursCalculator.BusinessMinutesBetween(sameInstant, sameInstant));
            Assert.Equal(0, CasoTIBusinessHoursCalculator.BusinessMinutesBetween(sameInstant, sameInstant.AddHours(-1)));
        }
    }
}
