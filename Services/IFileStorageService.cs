namespace Gestor_Equipos.Services
{
    public interface IFileStorageService
    {
        Task<string> SaveAsync(byte[] content, string fileExtension, CancellationToken ct = default);
        Task<byte[]?> ReadAsync(string fileName, CancellationToken ct = default);
        Task<bool> DeleteAsync(string fileName, CancellationToken ct = default);
    }
}
