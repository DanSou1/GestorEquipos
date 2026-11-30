using Gestor_Equipos.Services.Implementations;
using Xunit;

namespace GestorEquipos.Tests.Services
{
    public class TimeRangeUtilsTests
    {
        private static DateTime T(int hour, int minute = 0) => new(2026, 12, 1, hour, minute, 0);

        [Fact]
        public void GetOverlaps_NoOverlap_ReturnsEmpty()
        {
            var a = new List<(DateTime, DateTime)> { (T(8), T(9)) };
            var b = new List<(DateTime, DateTime)> { (T(10), T(11)) };

            Assert.Empty(TimeRangeUtils.GetOverlaps(a, b));
        }

        [Fact]
        public void GetOverlaps_PartialOverlap_ReturnsIntersection()
        {
            var a = new List<(DateTime, DateTime)> { (T(8), T(10)) };
            var b = new List<(DateTime, DateTime)> { (T(9), T(11)) };

            var result = TimeRangeUtils.GetOverlaps(a, b);

            Assert.Single(result);
            Assert.Equal((T(9), T(10)), result[0]);
        }

        [Fact]
        public void GetOverlaps_OneContainsOther_ReturnsSmaller()
        {
            var a = new List<(DateTime, DateTime)> { (T(8), T(12)) };
            var b = new List<(DateTime, DateTime)> { (T(9), T(10)) };

            var result = TimeRangeUtils.GetOverlaps(a, b);

            Assert.Single(result);
            Assert.Equal((T(9), T(10)), result[0]);
        }

        [Fact]
        public void GetOverlaps_TouchingEdges_NoOverlap()
        {
            var a = new List<(DateTime, DateTime)> { (T(8), T(9)) };
            var b = new List<(DateTime, DateTime)> { (T(9), T(10)) };

            Assert.Empty(TimeRangeUtils.GetOverlaps(a, b));
        }

        [Fact]
        public void GetOverlaps_MultipleIntervals_MergesAdjacentResults()
        {
            var a = new List<(DateTime, DateTime)> { (T(8), T(10)), (T(10), T(12)) };
            var b = new List<(DateTime, DateTime)> { (T(9), T(11)) };

            var result = TimeRangeUtils.GetOverlaps(a, b);

            Assert.Single(result);
            Assert.Equal((T(9), T(11)), result[0]);
        }
    }
}
