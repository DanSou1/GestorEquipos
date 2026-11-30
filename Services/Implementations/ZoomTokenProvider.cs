using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;

namespace Gestor_Equipos.Services.Implementations
{
    // Server-to-Server OAuth de Zoom: obtiene y cachea en memoria el access_token (vive ~1h),
    // protegido con SemaphoreSlim para no pedir un token nuevo por cada request concurrente.
    // Singleton — el cache debe sobrevivir entre requests, a diferencia de los services Scoped.
    public class ZoomTokenProvider
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly SemaphoreSlim _lock = new(1, 1);
        private string? _cachedToken;
        private DateTime _expiresAtUtc = DateTime.MinValue;

        public ZoomTokenProvider(IHttpClientFactory httpClientFactory, IConfiguration configuration)
        {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
        }

        public async Task<string> GetAccessTokenAsync(CancellationToken ct = default)
        {
            if (_cachedToken is not null && DateTime.UtcNow < _expiresAtUtc)
            {
                return _cachedToken;
            }

            await _lock.WaitAsync(ct);
            try
            {
                if (_cachedToken is not null && DateTime.UtcNow < _expiresAtUtc)
                {
                    return _cachedToken;
                }

                var accountId = _configuration["Zoom:AccountId"] ?? throw new InvalidOperationException("Falta configurar Zoom:AccountId.");
                var clientId = _configuration["Zoom:ClientId"] ?? throw new InvalidOperationException("Falta configurar Zoom:ClientId.");
                var clientSecret = _configuration["Zoom:ClientSecret"] ?? throw new InvalidOperationException("Falta configurar Zoom:ClientSecret.");

                using var client = _httpClientFactory.CreateClient();
                using var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    $"https://zoom.us/oauth/token?grant_type=account_credentials&account_id={Uri.EscapeDataString(accountId)}");
                request.Headers.Authorization = new AuthenticationHeaderValue(
                    "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}")));

                using var response = await client.SendAsync(request, ct);
                response.EnsureSuccessStatusCode();

                var payload = await response.Content.ReadFromJsonAsync<ZoomTokenResponse>(cancellationToken: ct)
                    ?? throw new InvalidOperationException("Respuesta inválida al solicitar el token de Zoom.");

                _cachedToken = payload.AccessToken;
                // Margen de 60s para no usar un token a punto de expirar en medio de una llamada.
                _expiresAtUtc = DateTime.UtcNow.AddSeconds(Math.Max(0, payload.ExpiresIn - 60));

                return _cachedToken;
            }
            finally
            {
                _lock.Release();
            }
        }

        private class ZoomTokenResponse
        {
            [JsonPropertyName("access_token")]
            public string AccessToken { get; set; } = string.Empty;

            [JsonPropertyName("expires_in")]
            public int ExpiresIn { get; set; }
        }
    }
}
