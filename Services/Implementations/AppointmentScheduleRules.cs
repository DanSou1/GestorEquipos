namespace Gestor_Equipos.Services.Implementations
{
    // Única fuente de verdad del horario hábil de la agenda de citas TI — la usa tanto
    // CitaTIService.GetAvailableSlotsAsync (qué le muestro al usuario) como ScheduleAsync (qué
    // acepto del servidor), para que nunca puedan desincronizarse.
    public static class AppointmentScheduleRules
    {
        public const int SlotDurationMinutes = 60;

        public static readonly TimeOnly WorkDayStart = new(8, 0);
        public static readonly TimeOnly WorkDayEnd = new(16, 0);
        public static readonly TimeOnly LunchStart = new(12, 30);
        public static readonly TimeOnly LunchEnd = new(14, 0);

        // Vacío sábado/domingo. De lo contrario, cada SlotDurationMinutes desde WorkDayStart
        // hasta que el slot termine <= WorkDayEnd, excluyendo cualquiera que se solape con el
        // almuerzo. Con los valores por defecto produce 08:00, 09:00, 10:00, 11:00, 14:00, 15:00.
        public static IReadOnlyList<DateTime> GetValidSlotsForDay(DateOnly day)
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                return Array.Empty<DateTime>();
            }

            var slots = new List<DateTime>();
            var current = WorkDayStart;

            while (current.Add(TimeSpan.FromMinutes(SlotDurationMinutes)) <= WorkDayEnd)
            {
                var slotEnd = current.Add(TimeSpan.FromMinutes(SlotDurationMinutes));
                var overlapsLunch = current < LunchEnd && slotEnd > LunchStart;

                if (!overlapsLunch)
                {
                    slots.Add(day.ToDateTime(current));
                }

                current = current.Add(TimeSpan.FromMinutes(SlotDurationMinutes));
            }

            return slots;
        }

        public static bool IsValidSlotStart(DateTime fechaHora)
        {
            var day = DateOnly.FromDateTime(fechaHora);
            var slotsOfDay = GetValidSlotsForDay(day);
            return slotsOfDay.Contains(fechaHora);
        }
    }
}
