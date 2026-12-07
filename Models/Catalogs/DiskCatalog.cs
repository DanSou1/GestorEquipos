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
    }
}
