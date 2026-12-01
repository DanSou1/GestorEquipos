using Gestor_Equipos.Services;

namespace GestorEquipos.Tests.TestDoubles
{
    public class FakeZoomMeetingClient : IZoomMeetingClient
    {
        private long _nextMeetingId = 1000;

        public record FakeMeeting(string AccountEmail, string Topic, DateTime Start, DateTime End, bool Deleted);

        // Reuniones "creadas" por este fake (vía CreateMeetingAsync), por MeetingId.
        public Dictionary<long, FakeMeeting> Created { get; } = new();

        // Reuniones "externas" simuladas (creadas directo en Zoom, fuera del aplicativo) por
        // cuenta — para probar el cruce en vivo contra Zoom en ReservarAsync/GetDisponibilidadAsync
        // y el merge de GetEventosAsync (Id/Topic para poder des-duplicar y mostrar asunto).
        public Dictionary<string, List<(long Id, string Topic, DateTime Start, DateTime End)>> ExternalMeetings { get; } = new();

        public bool ThrowOnCreate { get; set; }
        public bool ThrowOnDelete { get; set; }

        public List<(string AccountEmail, string Topic, DateTime Start, int DurationMinutes, bool RecordToCloud)> CreateCalls { get; } = new();

        public Task<ZoomMeetingResult> CreateMeetingAsync(
            string accountEmail, string topic, DateTime startTimeLocal, int durationMinutes, bool recordToCloud, CancellationToken ct = default)
        {
            if (ThrowOnCreate)
            {
                throw new InvalidOperationException("Zoom falló (simulado).");
            }

            CreateCalls.Add((accountEmail, topic, startTimeLocal, durationMinutes, recordToCloud));

            var meetingId = _nextMeetingId++;
            Created[meetingId] = new FakeMeeting(accountEmail, topic, startTimeLocal, startTimeLocal.AddMinutes(durationMinutes), false);

            return Task.FromResult(new ZoomMeetingResult(meetingId, $"https://zoom.us/j/{meetingId}", "123456"));
        }

        public Task DeleteMeetingAsync(long meetingId, CancellationToken ct = default)
        {
            if (ThrowOnDelete)
            {
                throw new InvalidOperationException("Zoom falló al borrar (simulado).");
            }

            if (Created.TryGetValue(meetingId, out var meeting))
            {
                Created[meetingId] = meeting with { Deleted = true };
            }

            return Task.CompletedTask;
        }

        public Task<bool> MeetingExistsAsync(long meetingId, CancellationToken ct = default)
        {
            var exists = Created.TryGetValue(meetingId, out var meeting) && !meeting.Deleted;
            return Task.FromResult(exists);
        }

        public Task<List<(DateTime Start, DateTime End)>> GetUpcomingMeetingsAsync(string accountEmail, CancellationToken ct = default)
        {
            var fromExternal = ExternalMeetings.TryGetValue(accountEmail, out var externalList)
                ? externalList.Select(m => (m.Start, m.End))
                : Enumerable.Empty<(DateTime Start, DateTime End)>();

            var fromCreated = Created.Values
                .Where(m => m.AccountEmail == accountEmail && !m.Deleted)
                .Select(m => (m.Start, m.End));

            return Task.FromResult(fromExternal.Concat(fromCreated).ToList());
        }

        public Task<List<ZoomMeetingSummary>> GetUpcomingMeetingDetailsAsync(string accountEmail, CancellationToken ct = default)
        {
            var fromExternal = ExternalMeetings.TryGetValue(accountEmail, out var externalList)
                ? externalList.Select(m => new ZoomMeetingSummary(m.Id, m.Topic, m.Start, m.End))
                : Enumerable.Empty<ZoomMeetingSummary>();

            var fromCreated = Created
                .Where(kvp => kvp.Value.AccountEmail == accountEmail && !kvp.Value.Deleted)
                .Select(kvp => new ZoomMeetingSummary(kvp.Key, kvp.Value.Topic, kvp.Value.Start, kvp.Value.End));

            return Task.FromResult(fromExternal.Concat(fromCreated).ToList());
        }
    }
}
