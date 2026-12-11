namespace GestorEquipos.Models.Catalogs
{
    // Normaliza el string crudo que reporta WMI (Win32_ComputerSystem.Manufacturer, ej. "Dell
    // Inc.", "ASUSTeK COMPUTER INC.") al nombre comercial limpio con el que se quiere poblar el
    // catálogo DesktopType — usado por HardwareCaptureService para ofrecer un "alta rápida" de
    // Marca/Modelo estandarizada cuando la detección de hardware no encuentra una fila existente
    // que calce. Mismo criterio que ProcessorCatalog/DiskCatalog.TryMatchDetected: ante la duda,
    // no se adivina — se devuelve null y el técnico elige manualmente.
    public static class ManufacturerNameCatalog
    {
        private static readonly (string Match, string Canonical)[] KnownManufacturers =
        {
            ("dell", "Dell"),
            ("lenovo", "Lenovo"),
            ("hewlett", "HP"),
            ("hp inc", "HP"),
            ("asustek", "Asus"),
            ("asus", "Asus"),
            ("acer", "Acer"),
            ("micro-star", "MSI"),
            ("msi", "MSI"),
            ("gigabyte", "Gigabyte"),
            ("samsung", "Samsung"),
            ("toshiba", "Toshiba"),
            ("fujitsu", "Fujitsu"),
            ("panasonic", "Panasonic"),
            ("sony", "Sony"),
            ("apple", "Apple"),
            ("intel corporation", "Intel"),
            ("microsoft", "Microsoft")
        };

        // Marcadores de SMBIOS no reportado (equipos armados/clonados) o de máquinas virtuales —
        // nunca son un fabricante/modelo real, así que nunca se ofrece el quick-add con estos
        // valores, ni como Marca ni como Modelo.
        private static readonly string[] PlaceholderMarkers =
        {
            "to be filled", "system manufacturer", "system product name", "default string",
            "not specified", "not applicable", "o.e.m", "innotek", "vmware", "qemu", "xen",
            "virtualbox"
        };

        public static string? Normalize(string? rawManufacturer)
        {
            if (string.IsNullOrWhiteSpace(rawManufacturer) || IsPlaceholder(rawManufacturer))
            {
                return null;
            }

            var trimmed = rawManufacturer.Trim();
            foreach (var (match, canonical) in KnownManufacturers)
            {
                if (trimmed.Contains(match, StringComparison.OrdinalIgnoreCase))
                {
                    return canonical;
                }
            }

            return null;
        }

        public static bool IsPlaceholder(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return true;
            }

            foreach (var marker in PlaceholderMarkers)
            {
                if (raw.Contains(marker, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
