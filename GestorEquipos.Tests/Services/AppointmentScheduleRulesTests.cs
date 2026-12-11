using Gestor_Equipos.Services.Implementations;
using Xunit;

namespace GestorEquipos.Tests.Services
{
    public class AppointmentScheduleRulesTests
    {
        // Lunes 2026-12-07 (día hábil fijo, no cae en feriado relevante al test).
        private static readonly DateOnly Monday = new(2026, 12, 7);
        private static readonly DateOnly Saturday = new(2026, 12, 12);
        private static readonly DateOnly Sunday = new(2026, 12, 13);

        [Fact]
        public void GetValidSlotsForDay_Weekday_ReturnsExpectedSixSlotsExcludingLunch()
        {
            var slots = AppointmentScheduleRules.GetValidSlotsForDay(Monday);

            var expected = new[] { (8, 30), (9, 30), (10, 30), (11, 30), (14, 30), (15, 30) };
            Assert.Equal(expected.Length, slots.Count);
            for (var i = 0; i < expected.Length; i++)
            {
                Assert.Equal(Monday.ToDateTime(new TimeOnly(expected[i].Item1, expected[i].Item2)), slots[i]);
            }
        }

        [Fact]
        public void GetValidSlotsForDay_Saturday_ReturnsEmpty()
        {
            Assert.Empty(AppointmentScheduleRules.GetValidSlotsForDay(Saturday));
        }

        [Fact]
        public void GetValidSlotsForDay_Sunday_ReturnsEmpty()
        {
            Assert.Empty(AppointmentScheduleRules.GetValidSlotsForDay(Sunday));
        }

        [Fact]
        public void IsValidSlotStart_ExactSlotBoundary_ReturnsTrue()
        {
            Assert.True(AppointmentScheduleRules.IsValidSlotStart(Monday.ToDateTime(new TimeOnly(9, 30))));
        }

        [Fact]
        public void IsValidSlotStart_MisalignedMinutes_ReturnsFalse()
        {
            Assert.False(AppointmentScheduleRules.IsValidSlotStart(Monday.ToDateTime(new TimeOnly(9, 15))));
        }

        [Fact]
        public void IsValidSlotStart_DuringLunch_ReturnsFalse()
        {
            Assert.False(AppointmentScheduleRules.IsValidSlotStart(Monday.ToDateTime(new TimeOnly(13, 0))));
        }

        [Fact]
        public void IsValidSlotStart_BeforeWorkDayStart_ReturnsFalse()
        {
            Assert.False(AppointmentScheduleRules.IsValidSlotStart(Monday.ToDateTime(new TimeOnly(7, 0))));
        }

        [Fact]
        public void IsValidSlotStart_AtOrAfterWorkDayEnd_ReturnsFalse()
        {
            Assert.False(AppointmentScheduleRules.IsValidSlotStart(Monday.ToDateTime(new TimeOnly(16, 0))));
            Assert.False(AppointmentScheduleRules.IsValidSlotStart(Monday.ToDateTime(new TimeOnly(17, 0))));
        }

        [Fact]
        public void IsValidSlotStart_Weekend_ReturnsFalse()
        {
            Assert.False(AppointmentScheduleRules.IsValidSlotStart(Saturday.ToDateTime(new TimeOnly(9, 0))));
        }
    }
}
