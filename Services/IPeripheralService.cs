using GestorEquipos.Models;
using GestorEquipos.Models.ViewModels.Peripheral;
using Microsoft.AspNetCore.Http;

namespace Gestor_Equipos.Services
{
    public interface IPeripheralService
    {
        Task<int> AddAsync(PeripheralCreateViewModel vm, CancellationToken ct = default);
        Task<Peripheral?> GetByIdAsync(int id);
        Task<PeripheralDetailViewModel?> GetDetailAsync(int id, CancellationToken cancellationToken = default);
        Task UpdateAsync(int id, PeripheralEditViewModel vm);
        Task DeleteAsync(int id, int actingAdminUserSystemId, string? adminPassword);
        Task RetireToRaesAsync(
            int id,
            IFormFile? foto = null, IFormFile? fotoNovedad = null, string? novedadDescripcion = null,
            CancellationToken ct = default);
        Task<List<PeripheralInventoryItem>> GetInventoryAsync(CancellationToken cancellationToken = default);
        Task<PeripheralInventoryStatsViewModel> GetInventoryStatsAsync(CancellationToken cancellationToken = default);
        Task<(byte[] Content, string ContentType)?> GetFotoAsync(int peripheralId, bool novedad = false, CancellationToken ct = default);
    }
}
