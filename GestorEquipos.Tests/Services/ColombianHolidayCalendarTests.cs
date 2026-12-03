using System.Linq;
using Gestor_Equipos.Services.Implementations;
using Xunit;

namespace GestorEquipos.Tests.Services
{
    public class ColombianHolidayCalendarTests
    {
        // Calendario oficial 2027 verificado externamente (19 festivos, incluye por primera vez
        // "Nuestra Señora del Rosario de Chiquinquirá" creado por la Ley 2578 de 2026) — sirve
        // como verificación end-to-end del algoritmo completo (fijos + Emiliani + Pascua).
        [Fact]
        public void GetHolidays_2027_MatchesOfficialCalendarExactly()
        {
            var expected = new[]
            {
                new DateOnly(2027, 1, 1),   // Año Nuevo
                new DateOnly(2027, 1, 11),  // Reyes Magos
                new DateOnly(2027, 3, 22),  // San José
                new DateOnly(2027, 3, 25),  // Jueves Santo
                new DateOnly(2027, 3, 26),  // Viernes Santo
                new DateOnly(2027, 5, 1),   // Día del Trabajo
                new DateOnly(2027, 5, 10),  // Ascensión del Señor
                new DateOnly(2027, 5, 31),  // Corpus Christi
                new DateOnly(2027, 6, 7),   // Sagrado Corazón
                new DateOnly(2027, 7, 5),   // San Pedro y San Pablo
                new DateOnly(2027, 7, 12),  // Ntra. Sra. del Rosario de Chiquinquirá
                new DateOnly(2027, 7, 20),  // Día de la Independencia
                new DateOnly(2027, 8, 7),   // Batalla de Boyacá
                new DateOnly(2027, 8, 16),  // Asunción de la Virgen
                new DateOnly(2027, 10, 18), // Día de la Raza
                new DateOnly(2027, 11, 1),  // Todos los Santos
                new DateOnly(2027, 11, 15), // Independencia de Cartagena
                new DateOnly(2027, 12, 8),  // Inmaculada Concepción
                new DateOnly(2027, 12, 25)  // Navidad
            };

            var actual = ColombianHolidayCalendar.GetHolidays(2027);

            Assert.Equal(19, actual.Count);
            Assert.Equal(expected.OrderBy(d => d), actual.OrderBy(d => d));
        }

        [Fact]
        public void GetHolidays_2026_IncludesChiquinquiraShiftedToMonday13July()
        {
            var holidays = ColombianHolidayCalendar.GetHolidays(2026);

            Assert.Contains(new DateOnly(2026, 7, 13), holidays);
        }

        [Fact]
        public void GetHolidays_BeforeLaw2578Effective_DoesNotIncludeChiquinquira()
        {
            // 2025 no tiene el festivo de Chiquinquirá (vigente solo desde 2026). Se verifica
            // 17 en vez de 18 porque ese año "Sagrado Corazón" (27-jun, trasladado) y "San Pedro
            // y San Pablo" (29-jun, trasladado) coinciden ambos en el lunes 30 de junio de 2025
            // — un solapamiento real y documentado del calendario colombiano, no un error del
            // cálculo.
            var holidays = ColombianHolidayCalendar.GetHolidays(2025);

            Assert.Equal(17, holidays.Count);
        }

        [Fact]
        public void GetHolidays_FixedHoliday_IsNotShiftedEvenOnWeekend()
        {
            // 1 de mayo de 2027 cae sábado y permanece ahí (festivo fijo, no se traslada).
            Assert.Contains(new DateOnly(2027, 5, 1), ColombianHolidayCalendar.GetHolidays(2027));
        }

        [Fact]
        public void GetHolidays_EmilianiHoliday_StaysOnDateWhenAlreadyMonday()
        {
            // 1 de noviembre de 2027 ya cae lunes, no se traslada a otra fecha.
            Assert.Contains(new DateOnly(2027, 11, 1), ColombianHolidayCalendar.GetHolidays(2027));
        }

        [Fact]
        public void IsHoliday_KnownHoliday_ReturnsTrue()
        {
            Assert.True(ColombianHolidayCalendar.IsHoliday(new DateOnly(2027, 12, 25)));
        }

        [Fact]
        public void IsHoliday_OrdinaryWeekday_ReturnsFalse()
        {
            Assert.False(ColombianHolidayCalendar.IsHoliday(new DateOnly(2027, 2, 2)));
        }
    }
}
