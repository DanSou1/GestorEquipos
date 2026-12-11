using System.Text.RegularExpressions;

namespace GestorEquipos.Models.Catalogs
{
    public sealed class ProcessorSeriesOption
    {
        public string Value { get; init; } = string.Empty;
        public List<string> Gens { get; init; } = new();
    }

    public sealed class ProcessorFamilyOption
    {
        public string Value { get; init; } = string.Empty;
        public List<ProcessorSeriesOption> Series { get; init; } = new();
    }

    public sealed class ProcessorBrandOption
    {
        public string Value { get; init; } = string.Empty;
        public List<ProcessorFamilyOption> Families { get; init; } = new();
    }

    // Catálogo fijo (a propósito, para estandarizar el registro — ver CLAUDE.md):
    // las 4 combinaciones Marca/Familia/Serie/Generación válidas viven solo aquí,
    // nunca en un campo de texto libre ni en una pantalla de administración.
    // Familias sin serie propia (Celeron/Pentium/Xeon/Athlon/EPYC/A-Series) usan el
    // marcador NoSubSeriesValue como única "serie" y "generación" (ver BuildLabel).
    public static class ProcessorCatalog
    {
        public const string NoSubSeriesValue = "N/A";

        public static readonly IReadOnlyList<ProcessorBrandOption> Brands = BuildBrands();

        public static bool IsValid(string? brand, string? family, string? series, string? gen)
        {
            if (string.IsNullOrWhiteSpace(brand) || string.IsNullOrWhiteSpace(family)
                || string.IsNullOrWhiteSpace(series) || string.IsNullOrWhiteSpace(gen))
            {
                return false;
            }

            var seriesOption = FindSeries(brand, family, series);
            return seriesOption is not null && seriesOption.Gens.Contains(gen);
        }

        public static string BuildLabel(string brand, string family, string series, string gen)
        {
            return series == NoSubSeriesValue
                ? $"{brand} {family}"
                : $"{brand} {family} {series} {gen}";
        }

        // Reconstruye los 4 selects a partir del texto guardado en Desktop.Processor — solo
        // funciona si ese equipo ya fue registrado/editado con este mismo catálogo (el texto
        // libre histórico de antes de esta feature nunca va a calzar con ninguna combinación,
        // y eso es intencional: ver nota en DesktopController.Edit). Comparación sin distinguir
        // mayúsculas porque DesktopService normaliza Disk (no Processor) con ToUpperInvariant.
        public static bool TryParse(string? label, out string brand, out string family, out string series, out string gen)
        {
            brand = family = series = gen = string.Empty;
            if (string.IsNullOrWhiteSpace(label))
            {
                return false;
            }

            foreach (var brandOption in Brands)
            {
                foreach (var familyOption in brandOption.Families)
                {
                    foreach (var seriesOption in familyOption.Series)
                    {
                        foreach (var genOption in seriesOption.Gens)
                        {
                            if (string.Equals(BuildLabel(brandOption.Value, familyOption.Value, seriesOption.Value, genOption), label, StringComparison.OrdinalIgnoreCase))
                            {
                                brand = brandOption.Value;
                                family = familyOption.Value;
                                series = seriesOption.Value;
                                gen = genOption;
                                return true;
                            }
                        }
                    }
                }
            }

            return false;
        }

        // Heurística best-effort para mapear el string crudo que reporta WMI
        // (Win32_Processor.Name, ej. "Intel(R) Core(TM) i5-10400 CPU @ 2.90GHz") a una
        // combinación válida de este catálogo — usada por el agente de detección de hardware
        // (HardwareCaptureService). Nunca inventa una combinación fuera de IsValid(...): si no
        // hay suficiente confianza, devuelve false (los 4 out quedan vacíos) y el técnico
        // completa a mano. Comparación insensible a mayúsculas, igual criterio que TryParse.
        public static bool TryMatchDetected(string? rawCpuName, out string brand, out string family, out string series, out string gen)
        {
            brand = family = series = gen = string.Empty;
            if (string.IsNullOrWhiteSpace(rawCpuName))
            {
                return false;
            }

            if (rawCpuName.Contains("Intel", StringComparison.OrdinalIgnoreCase))
            {
                return TryMatchIntel(rawCpuName, out brand, out family, out series, out gen);
            }

            if (rawCpuName.Contains("AMD", StringComparison.OrdinalIgnoreCase) || rawCpuName.Contains("Ryzen", StringComparison.OrdinalIgnoreCase))
            {
                return TryMatchAmd(rawCpuName, out brand, out family, out series, out gen);
            }

            return false;
        }

        private static bool TryMatchIntel(string rawCpuName, out string brand, out string family, out string series, out string gen)
        {
            brand = "Intel";
            family = series = gen = string.Empty;

            // El número de modelo no sigue una regla fija de "N dígitos = generación N" — se
            // prueban los primeros 2 dígitos primero (cubre 10ma gen en adelante, incluyendo
            // modelos móviles de 4 dígitos como "1255U"/"1165G7") y se cae a 1 dígito si eso no
            // valida contra el catálogo (cubre modelos pre-10ma gen como "8250U"/"4790").
            // Nunca se acepta un candidato que no pase IsValid.
            var coreMatch = Regex.Match(rawCpuName, @"\bi([3579])-([0-9]+)[A-Za-z0-9]*\b", RegexOptions.IgnoreCase);
            if (coreMatch.Success)
            {
                family = "Core";
                series = $"i{coreMatch.Groups[1].Value}";
                var modelDigits = coreMatch.Groups[2].Value;

                if (TryBuildValidGen(brand, family, series, modelDigits, prefixLength: 2, out gen)
                    || TryBuildValidGen(brand, family, series, modelDigits, prefixLength: 1, out gen))
                {
                    return true;
                }

                family = series = gen = string.Empty;
            }

            foreach (var noSubSeriesFamily in new[] { "Celeron", "Pentium", "Xeon" })
            {
                if (rawCpuName.Contains(noSubSeriesFamily, StringComparison.OrdinalIgnoreCase))
                {
                    family = noSubSeriesFamily;
                    series = gen = NoSubSeriesValue;
                    return IsValid(brand, family, series, gen);
                }
            }

            brand = string.Empty;
            return false;
        }

        private static bool TryMatchAmd(string rawCpuName, out string brand, out string family, out string series, out string gen)
        {
            brand = "AMD";
            family = series = gen = string.Empty;

            var ryzenMatch = Regex.Match(rawCpuName, @"Ryzen\s*([3579])\s*(\d)\d{3}", RegexOptions.IgnoreCase);
            if (ryzenMatch.Success)
            {
                family = "Ryzen";
                series = $"Ryzen {ryzenMatch.Groups[1].Value}";
                gen = $"Serie {ryzenMatch.Groups[2].Value}000";
                if (IsValid(brand, family, series, gen))
                {
                    return true;
                }

                family = series = gen = string.Empty;
            }

            foreach (var noSubSeriesFamily in new[] { "Athlon", "EPYC", "A-Series" })
            {
                if (rawCpuName.Contains(noSubSeriesFamily, StringComparison.OrdinalIgnoreCase))
                {
                    family = noSubSeriesFamily;
                    series = gen = NoSubSeriesValue;
                    return IsValid(brand, family, series, gen);
                }
            }

            brand = string.Empty;
            return false;
        }

        private static bool TryBuildValidGen(string brand, string family, string series, string modelDigits, int prefixLength, out string gen)
        {
            gen = string.Empty;
            if (modelDigits.Length < prefixLength)
            {
                return false;
            }

            if (!int.TryParse(modelDigits.Substring(0, prefixLength), out var genNumber) || genNumber is < 1 or > 16)
            {
                return false;
            }

            var candidate = Gens(genNumber, genNumber)[0];
            if (!IsValid(brand, family, series, candidate))
            {
                return false;
            }

            gen = candidate;
            return true;
        }

        private static ProcessorSeriesOption? FindSeries(string brand, string family, string series)
        {
            var brandOption = Brands.FirstOrDefault(b => b.Value == brand);
            var familyOption = brandOption?.Families.FirstOrDefault(f => f.Value == family);
            return familyOption?.Series.FirstOrDefault(s => s.Value == series);
        }

        private static List<string> Gens(int fromGen, int toGen)
        {
            // Ordinales en español tal como se usan comercialmente (ej. "13va Gen").
            string[] ordinal =
            {
                "", "1ra", "2da", "3ra", "4ta", "5ta", "6ta", "7ma", "8va", "9na",
                "10ma", "11va", "12va", "13va", "14va", "15va", "16va"
            };

            var gens = new List<string>();
            for (var n = fromGen; n <= toGen; n++)
            {
                gens.Add($"{ordinal[n]} Gen");
            }

            return gens;
        }

        private static List<string> RyzenSeries()
        {
            var series = new List<string>();
            for (var n = 1; n <= 9; n++)
            {
                series.Add($"Serie {n}000");
            }

            return series;
        }

        private static ProcessorSeriesOption NoSubSeries() => new()
        {
            Value = NoSubSeriesValue,
            Gens = new List<string> { NoSubSeriesValue }
        };

        private static List<ProcessorBrandOption> BuildBrands()
        {
            return new List<ProcessorBrandOption>
            {
                new()
                {
                    Value = "Intel",
                    Families = new List<ProcessorFamilyOption>
                    {
                        new()
                        {
                            Value = "Core",
                            Series = new List<ProcessorSeriesOption>
                            {
                                new() { Value = "i3", Gens = Gens(1, 14) },
                                new() { Value = "i5", Gens = Gens(1, 14) },
                                new() { Value = "i7", Gens = Gens(1, 14) },
                                new() { Value = "i9", Gens = Gens(8, 14) }
                            }
                        },
                        new() { Value = "Celeron", Series = new List<ProcessorSeriesOption> { NoSubSeries() } },
                        new() { Value = "Pentium", Series = new List<ProcessorSeriesOption> { NoSubSeries() } },
                        new() { Value = "Xeon", Series = new List<ProcessorSeriesOption> { NoSubSeries() } }
                    }
                },
                new()
                {
                    Value = "AMD",
                    Families = new List<ProcessorFamilyOption>
                    {
                        new()
                        {
                            Value = "Ryzen",
                            Series = new List<ProcessorSeriesOption>
                            {
                                new() { Value = "Ryzen 3", Gens = RyzenSeries() },
                                new() { Value = "Ryzen 5", Gens = RyzenSeries() },
                                new() { Value = "Ryzen 7", Gens = RyzenSeries() },
                                new() { Value = "Ryzen 9", Gens = RyzenSeries() }
                            }
                        },
                        new() { Value = "Athlon", Series = new List<ProcessorSeriesOption> { NoSubSeries() } },
                        new() { Value = "EPYC", Series = new List<ProcessorSeriesOption> { NoSubSeries() } },
                        new() { Value = "A-Series", Series = new List<ProcessorSeriesOption> { NoSubSeries() } }
                    }
                }
            };
        }
    }
}
