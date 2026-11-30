using GestorEquipos.Models.ViewModels.Desktop;
using Microsoft.AspNetCore.Http;

namespace Gestor_Equipos.Services
{
    public interface IDesktopService
    {
        Task<List<DesktopListViewModel>> GetAllAsync(CancellationToken cancellationToken = default);
        Task<DesktopDetailViewModel?> GetDetailAsync(int desktopId, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(DesktopCreateViewModel vm, CancellationToken ct = default);
        Task UpdateSpecsAsync(int desktopId, DesktopEditViewModel vm, int changedByUserSystemId);
        Task DeactivateAsync(
            int desktopId,
            IFormFile? foto = null, IFormFile? fotoNovedad = null, string? novedadDescripcion = null,
            CancellationToken ct = default);
        Task DeleteAsync(int desktopId);
        Task<EquipmentStatsViewModel> GetEquipmentStatsAsync(CancellationToken cancellationToken = default);
        Task<(byte[] Content, string ContentType)?> GetFotoAsync(int desktopId, bool novedad = false, CancellationToken ct = default);
    }
}
