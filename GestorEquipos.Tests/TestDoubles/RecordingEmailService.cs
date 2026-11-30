using Gestor_Equipos.Services;

namespace GestorEquipos.Tests.TestDoubles
{
    public class RecordingEmailService : IEmailService
    {
        public List<(string ToEmail, string ToName, string Subject, string BodyHtml)> Sent { get; } = new();
        public bool ThrowOnSend { get; set; }

        public Task SendAsync(string toEmail, string toName, string subject, string bodyHtml,
            IReadOnlyList<EmailAttachment> attachments, CancellationToken cancellationToken = default)
        {
            if (ThrowOnSend)
            {
                throw new InvalidOperationException("SMTP falló (simulado).");
            }

            Sent.Add((toEmail, toName, subject, bodyHtml));
            return Task.CompletedTask;
        }
    }
}
