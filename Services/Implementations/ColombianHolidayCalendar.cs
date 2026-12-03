namespace Gestor_Equipos.Services.Implementations
{
    // Calendario de festivos civiles de Colombia, calculado algorítmicamente para cualquier año:
    // 6 fijos (nunca se trasladan) + 8 trasladados al lunes siguiente por la Ley 51 de 1983
    // ("Ley Emiliani") + 5 móviles relativos al Domingo de Pascua (2 fijos respecto a la Pascua,
    // 3 también trasladados a lunes). Total: 19 festivos civiles por año desde 2026 (18 en años
    // anteriores). Sin catálogo editable a propósito — siempre exacto, sin mantenimiento manual
    // año a año.
    public static class ColombianHolidayCalendar
    {
        // Ley 2578 de 2026: declara el 9 de julio "Día de Nuestra Señora del Rosario de
        // Chiquinquirá" como festivo nacional, trasladable por Ley Emiliani — vigente "a partir
        // de este año" (2026); no existía como festivo en años anteriores.
        private const int ChiquinquiraHolidayStartYear = 2026;

        public static IReadOnlySet<DateOnly> GetHolidays(int year)
        {
            var holidays = new HashSet<DateOnly>
            {
                // Fijos.
                new DateOnly(year, 1, 1),   // Año Nuevo
                new DateOnly(year, 5, 1),   // Día del Trabajo
                new DateOnly(year, 7, 20),  // Día de la Independencia
                new DateOnly(year, 8, 7),   // Batalla de Boyacá
                new DateOnly(year, 12, 8),  // Inmaculada Concepción
                new DateOnly(year, 12, 25), // Navidad

                // Trasladados al lunes siguiente (Ley Emiliani) si no caen ya en lunes.
                ToNextMonday(new DateOnly(year, 1, 6)),   // Reyes Magos
                ToNextMonday(new DateOnly(year, 3, 19)),  // San José
                ToNextMonday(new DateOnly(year, 6, 29)),  // San Pedro y San Pablo
                ToNextMonday(new DateOnly(year, 8, 15)),  // Asunción de la Virgen
                ToNextMonday(new DateOnly(year, 10, 12)), // Día de la Raza
                ToNextMonday(new DateOnly(year, 11, 1)),  // Todos los Santos
                ToNextMonday(new DateOnly(year, 11, 11))  // Independencia de Cartagena
            };

            if (year >= ChiquinquiraHolidayStartYear)
            {
                holidays.Add(ToNextMonday(new DateOnly(year, 7, 9))); // Ntra. Sra. del Rosario de Chiquinquirá
            }

            var easter = GetEasterSunday(year);
            holidays.Add(easter.AddDays(-3));               // Jueves Santo (fijo respecto a Pascua)
            holidays.Add(easter.AddDays(-2));                // Viernes Santo (fijo respecto a Pascua)
            holidays.Add(ToNextMonday(easter.AddDays(39)));  // Ascensión del Señor
            holidays.Add(ToNextMonday(easter.AddDays(60)));  // Corpus Christi
            holidays.Add(ToNextMonday(easter.AddDays(68)));  // Sagrado Corazón de Jesús

            return holidays;
        }

        public static bool IsHoliday(DateOnly date) => GetHolidays(date.Year).Contains(date);

        private static DateOnly ToNextMonday(DateOnly date)
        {
            var daysUntilMonday = ((int)DayOfWeek.Monday - (int)date.DayOfWeek + 7) % 7;
            return date.AddDays(daysUntilMonday);
        }

        // Algoritmo de Meeus/Jones/Butcher (calendario gregoriano) para el Domingo de Pascua —
        // exacto para cualquier año, todas las divisiones son enteras a propósito.
        private static DateOnly GetEasterSunday(int year)
        {
            var a = year % 19;
            var b = year / 100;
            var c = year % 100;
            var d = b / 4;
            var e = b % 4;
            var f = (b + 8) / 25;
            var g = (b - f + 1) / 3;
            var h = (19 * a + b - d - g + 15) % 30;
            var i = c / 4;
            var k = c % 4;
            var l = (32 + 2 * e + 2 * i - h - k) % 7;
            var m = (a + 11 * h + 22 * l) / 451;
            var month = (h + l - 7 * m + 114) / 31;
            var day = ((h + l - 7 * m + 114) % 31) + 1;

            return new DateOnly(year, month, day);
        }
    }
}
