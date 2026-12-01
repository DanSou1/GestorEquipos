using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Gestor_Equipos.Services.Implementations
{
    // Implementación real contra la API REST de Zoom (api.zoom.us/v2). HttpClient inyectado
    // como "typed client" (ver Program.cs: AddHttpClient<IZoomMeetingClient, ZoomMeetingClient>
    // con BaseAddress = https://api.zoom.us/v2/). No se testea directo con llamadas HTTP reales
    // en los tests unitarios — se verifica manualmente en la Fase 4, mismo criterio que
    // SmtpEmailService.
    public class ZoomMeetingClient : IZoomMeetingClient
    {
        private readonly HttpClient _httpClient;
        private readonly ZoomTokenProvider _tokenProvider;

        public ZoomMeetingClient(HttpClient httpClient, ZoomTokenProvider tokenProvider)
        {
            _httpClient = httpClient;
            _tokenProvider = tokenProvider;
        }

        public async Task<ZoomMeetingResult> CreateMeetingAsync(
            string accountEmail, string topic, DateTime startTimeLocal, int durationMinutes, bool recordToCloud, CancellationToken ct = default)
        {
            // Zoom exige el instante real en UTC — startTimeLocal llega en hora de Colombia
            // (mismo criterio que CitaTI.FechaHora), se convierte aquí para no filtrar UTC
            // hacia el resto de la app.
            var startTimeUtc = ColombiaTime.ToUtc(startTimeLocal);

            var body = new CreateMeetingRequest
            {
                Topic = topic,
                Type = 2, // scheduled meeting
                StartTime = startTimeUtc.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                Duration = durationMinutes,
                Timezone = "UTC",
                Settings = new CreateMeetingSettings
                {
                    WaitingRoom = false,
                    JoinBeforeHost = true,
                    AutoRecording = recordToCloud ? "cloud" : "none"
                }
            };

            using var request = await BuildRequestAsync(HttpMethod.Post, $"users/{Uri.EscapeDataString(accountEmail)}/meetings", ct);
            request.Content = JsonContent.Create(body);

            using var response = await _httpClient.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();

            var payload = await response.Content.ReadFromJsonAsync<MeetingResponse>(cancellationToken: ct)
                ?? throw new InvalidOperationException("Respuesta inválida de Zoom al crear la reunión.");

            return new ZoomMeetingResult(payload.Id, payload.JoinUrl, payload.Password);
        }

        public async Task DeleteMeetingAsync(long meetingId, CancellationToken ct = default)
        {
            using var request = await BuildRequestAsync(HttpMethod.Delete, $"meetings/{meetingId}", ct);
            using var response = await _httpClient.SendAsync(request, ct);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return;
            }

            response.EnsureSuccessStatusCode();
        }

        public async Task<bool> MeetingExistsAsync(long meetingId, CancellationToken ct = default)
        {
            using var request = await BuildRequestAsync(HttpMethod.Get, $"meetings/{meetingId}", ct);
            using var response = await _httpClient.SendAsync(request, ct);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return false;
            }

            response.EnsureSuccessStatusCode();
            return true;
        }

        public async Task<List<(DateTime Start, DateTime End)>> GetUpcomingMeetingsAsync(string accountEmail, CancellationToken ct = default)
        {
            var items = await FetchUpcomingMeetingItemsAsync(accountEmail, ct);
            return items
                .Select(m =>
                {
                    var startLocal = ParseStartLocal(m);
                    return (startLocal, startLocal.AddMinutes(m.Duration));
                })
                .ToList();
        }

        public async Task<List<ZoomMeetingSummary>> GetUpcomingMeetingDetailsAsync(string accountEmail, CancellationToken ct = default)
        {
            var items = await FetchUpcomingMeetingItemsAsync(accountEmail, ct);
            return items
                .Select(m =>
                {
                    var startLocal = ParseStartLocal(m);
                    return new ZoomMeetingSummary(m.Id, m.Topic, startLocal, startLocal.AddMinutes(m.Duration));
                })
                .ToList();
        }

        private async Task<List<MeetingListItem>> FetchUpcomingMeetingItemsAsync(string accountEmail, CancellationToken ct)
        {
            using var request = await BuildRequestAsync(HttpMethod.Get, $"users/{Uri.EscapeDataString(accountEmail)}/meetings?type=upcoming&page_size=300", ct);
            using var response = await _httpClient.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();

            var payload = await response.Content.ReadFromJsonAsync<MeetingListResponse>(cancellationToken: ct)
                ?? new MeetingListResponse();

            return payload.Meetings.Where(m => m.StartTime is not null).ToList();
        }

        // Zoom siempre devuelve start_time en UTC real (sufijo Z), sin importar la zona horaria
        // configurada al crear la reunión — se convierte de vuelta a hora de Colombia para que
        // sea comparable con lo que guardamos en nuestra BD.
        private static DateTime ParseStartLocal(MeetingListItem item)
        {
            var startUtc = DateTime.Parse(item.StartTime!).ToUniversalTime();
            return ColombiaTime.FromUtc(startUtc);
        }

        private async Task<HttpRequestMessage> BuildRequestAsync(HttpMethod method, string relativeUrl, CancellationToken ct)
        {
            var token = await _tokenProvider.GetAccessTokenAsync(ct);
            var request = new HttpRequestMessage(method, relativeUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return request;
        }

        private class CreateMeetingRequest
        {
            [JsonPropertyName("topic")] public string Topic { get; set; } = string.Empty;
            [JsonPropertyName("type")] public int Type { get; set; }
            [JsonPropertyName("start_time")] public string StartTime { get; set; } = string.Empty;
            [JsonPropertyName("duration")] public int Duration { get; set; }
            [JsonPropertyName("timezone")] public string Timezone { get; set; } = "UTC";
            [JsonPropertyName("settings")] public CreateMeetingSettings Settings { get; set; } = new();
        }

        private class CreateMeetingSettings
        {
            [JsonPropertyName("waiting_room")] public bool WaitingRoom { get; set; }
            [JsonPropertyName("join_before_host")] public bool JoinBeforeHost { get; set; }
            [JsonPropertyName("auto_recording")] public string AutoRecording { get; set; } = "none";
        }

        private class MeetingResponse
        {
            [JsonPropertyName("id")] public long Id { get; set; }
            [JsonPropertyName("join_url")] public string JoinUrl { get; set; } = string.Empty;
            [JsonPropertyName("password")] public string? Password { get; set; }
        }

        private class MeetingListResponse
        {
            [JsonPropertyName("meetings")] public List<MeetingListItem> Meetings { get; set; } = new();
        }

        private class MeetingListItem
        {
            [JsonPropertyName("id")] public long Id { get; set; }
            [JsonPropertyName("topic")] public string Topic { get; set; } = string.Empty;
            [JsonPropertyName("start_time")] public string? StartTime { get; set; }
            [JsonPropertyName("duration")] public int Duration { get; set; }
        }
    }
}
