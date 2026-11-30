using GestorEquipos.Models;
using Microsoft.AspNetCore.Http;

namespace Gestor_Equipos.Services
{
    public interface IPeripheralAssignmentService
    {
        Task AssignAsync(
            int peripheralId, int userId,
            IFormFile? foto = null, IFormFile? fotoNovedad = null, string? novedadDescripcion = null,
            CancellationToken ct = default);

        Task<List<PeripheralAssignment>> GetHistoryAsync(int peripheralId, CancellationToken cancellationToken = default);
        Task<(byte[] Content, string ContentType)?> GetFotoAsync(int assignmentId, bool novedad = false, CancellationToken ct = default);
    }
}
