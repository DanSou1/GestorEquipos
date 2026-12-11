namespace GestorEquipos.Models.Catalogs
{
    // Catálogo fijo (ver ProcessorCatalog): Tipo y Capacidad son independientes entre sí,
    // sin cascada — el técnico elige cualquier combinación de la lista.
    public static class DiskCatalog
    {
        public static readonly IReadOnlyList<string> Types = new List<string>
        {
            "HDD",
            "SSD (SATA)",
            "SSD M.2 (NVMe)",
            "Híbrido (SSHD)"
        };

        public static readonly IReadOnlyList<string> Capacities = new List<string>
        {
            "120GB", "128GB", "160GB", "240GB", "250GB", "256GB", "320GB",
            "480GB", "500GB", "512GB", "1TB", "2TB", "4TB"
        };

        public static bool IsValid(string? type, string? capacity)
        {
            return !string.IsNullOrWhiteSpace(type) && Types.Contains(type)
                && !string.IsNullOrWhiteSpace(capacity) && Capacities.Contains(capacity);
        }

        public static string BuildLabel(string type, string capacity) => $"{type} {capacity}";

        // Ver nota equivalente en ProcessorCatalog.TryParse.
        public static bool TryParse(string? label, out string type, out string capacity)
        {
            type = capacity = string.Empty;
            if (string.IsNullOrWhiteSpace(label))
            {
                return false;
            }

            foreach (var t in Types)
            {
                foreach (var c in Capacities)
                {
                    if (string.Equals(BuildLabel(t, c), label, StringComparison.OrdinalIgnoreCase))
                    {
                        type = t;
                        capacity = c;
                        return true;
                    }
                }
            }

            return false;
        }

        // Heurística best-effort para el agente de detección de hardware (HardwareCaptureService).
        // Tipo y Capacidad se resuelven de forma independiente, igual que en el resto del
        // catálogo: un disco con MediaType/BusType ambiguo (mixto, Unspecified, RAID) deja
        // "type" vacío pero igual puede resolver "capacity" si el tamaño cae dentro de la
        // tolerancia de alguna capacidad conocida.
        public static bool TryMatchDetected(int? totalGB, string? mediaType, string? busType, out string type, out string capacity)
        {
            type = capacity = string.Empty;

            if (totalGB.HasValue)
            {
                // El agente reporta GiB binarios (PowerShell "/1GB" divide por 1024^3), pero las
                // capacidades del catálogo son nominales/decimales (lo que vende el fabricante,
                // 10^9 por GB) — hay que convertir cada valor nominal a "lo que reportaría
                // Windows" antes de comparar, o un disco "512GB" nominal (que reporta ~476.8 GiB)
                // terminaría matcheando por error contra "480GB" en vez de "512GB". Tolerancia
                // ~15% adicional sobre esa conversión para cubrir redondeos de BIOS/firmware.
                const double decimalToBinaryGbFactor = 1_000_000_000.0 / (1024.0 * 1024 * 1024);

                var closest = Capacities
                    .Select(c => new { Value = c, NominalDecimalGb = ParseCapacityNominalDecimalGb(c) })
                    .Where(c => c.NominalDecimalGb > 0)
                    .Select(c => new { c.Value, ExpectedReportedGb = c.NominalDecimalGb * decimalToBinaryGbFactor })
                    .Select(c => new { c.Value, DiffRatio = Math.Abs(c.ExpectedReportedGb - totalGB.Value) / c.ExpectedReportedGb })
                    .OrderBy(c => c.DiffRatio)
                    .FirstOrDefault();

                if (closest is not null && closest.DiffRatio <= 0.15)
                {
                    capacity = closest.Value;
                }
            }

            if (!string.IsNullOrWhiteSpace(mediaType))
            {
                if (string.Equals(mediaType, "HDD", StringComparison.OrdinalIgnoreCase))
                {
                    type = "HDD";
                }
                else if (string.Equals(mediaType, "SSD", StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(busType, "NVMe", StringComparison.OrdinalIgnoreCase))
                    {
                        type = "SSD M.2 (NVMe)";
                    }
                    else if (string.Equals(busType, "SATA", StringComparison.OrdinalIgnoreCase))
                    {
                        type = "SSD (SATA)";
                    }
                }
            }

            return !string.IsNullOrEmpty(type) || !string.IsNullOrEmpty(capacity);
        }

        // GB nominales/decimales (los que vende el fabricante): 1TB = 1000GB, no 1024.
        private static double ParseCapacityNominalDecimalGb(string capacity)
        {
            var digits = new string(capacity.TakeWhile(char.IsDigit).ToArray());
            if (!double.TryParse(digits, out var value))
            {
                return 0;
            }

            return capacity.Contains("TB", StringComparison.OrdinalIgnoreCase) ? value * 1000 : value;
        }
    }
}
