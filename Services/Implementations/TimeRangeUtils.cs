namespace Gestor_Equipos.Services.Implementations
{
    // Intersección pura de dos listas de intervalos — usado para calcular en qué ventanas
    // ambas cuentas Zoom están ocupadas a la vez (SalaVirtualService.GetDisponibilidadAsync).
    // Volumen bajo esperado (reuniones internas), así que un barrido O(n·m) simple es
    // suficiente sin necesidad de un algoritmo de barrido optimizado.
    public static class TimeRangeUtils
    {
        public static List<(DateTime Start, DateTime End)> GetOverlaps(
            IEnumerable<(DateTime Start, DateTime End)> a, IEnumerable<(DateTime Start, DateTime End)> b)
        {
            var overlaps = new List<(DateTime Start, DateTime End)>();

            foreach (var intervalA in a)
            {
                foreach (var intervalB in b)
                {
                    var start = intervalA.Start > intervalB.Start ? intervalA.Start : intervalB.Start;
                    var end = intervalA.End < intervalB.End ? intervalA.End : intervalB.End;

                    if (start < end)
                    {
                        overlaps.Add((start, end));
                    }
                }
            }

            return Merge(overlaps);
        }

        // Dos intervalos que se solapan o son contiguos se reemplazan por uno solo, para que
        // el calendario público no muestre ventanas "ocupado" duplicadas/fragmentadas.
        private static List<(DateTime Start, DateTime End)> Merge(List<(DateTime Start, DateTime End)> intervals)
        {
            if (intervals.Count == 0)
            {
                return intervals;
            }

            var sorted = intervals.OrderBy(i => i.Start).ToList();
            var merged = new List<(DateTime Start, DateTime End)> { sorted[0] };

            for (var i = 1; i < sorted.Count; i++)
            {
                var last = merged[^1];
                var current = sorted[i];

                if (current.Start <= last.End)
                {
                    merged[^1] = (last.Start, current.End > last.End ? current.End : last.End);
                }
                else
                {
                    merged.Add(current);
                }
            }

            return merged;
        }
    }
}
