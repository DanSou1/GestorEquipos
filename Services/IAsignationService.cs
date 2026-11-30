using GestorEquipos.Models;
using Microsoft.AspNetCore.Http;

namespace Gestor_Equipos.Services
{
    public interface IAsignationService
    {
        Task AssignAsync(
            int desktopId, int userId,
            IFormFile? foto = null, IFormFile? fotoNovedad = null, string? novedadDescripcion = null,
            CancellationToken ct = default);

        Task ReturnAsync(int desktopId, CancellationToken ct = default);
        Task<List<Asignation>> GetHistoryAsync(int desktopId, CancellationToken cancellationToken = default);
        Task<(byte[] Content, string ContentType)?> GetFotoAsync(int asignationId, bool novedad = false, CancellationToken ct = default);
    }
}
