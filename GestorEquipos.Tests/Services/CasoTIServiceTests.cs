using Gestor_Equipos.Data;
using Gestor_Equipos.Services;
using Gestor_Equipos.Services.Auth;
using Gestor_Equipos.Services.Implementations;
using GestorEquipos.Models;
using GestorEquipos.Models.ViewModels.CasoTI;
using GestorEquipos.Tests.TestDoubles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GestorEquipos.Tests.Services
{
    public class CasoTIServiceTests
    {
        private class FakeFormFile : Microsoft.AspNetCore.Http.IFormFile
        {
            private readonly byte[] _content;

            public FakeFormFile(byte[] content, string fileName = "foto.jpg", string contentType = "image/jpeg")
            {
                _content = content;
                FileName = fileName;
                ContentType = contentType;
            }

            public string ContentType { get; }
            public string ContentDisposition => string.Empty;
            public Microsoft.AspNetCore.Http.IHeaderDictionary Headers { get; } = new Microsoft.AspNetCore.Http.HeaderDictionary();
            public long Length => _content.Length;
            public string Name => "Foto";
            public string FileName { get; }

            public void CopyTo(Stream target) => target.Write(_content, 0, _content.Length);

            public Task CopyToAsync(Stream target, CancellationToken cancellationToken = default) =>
                target.WriteAsync(_content, 0, _content.Length, cancellationToken);

            public Stream OpenReadStream() => new MemoryStream(_content);
        }

        private static byte[] CreateTestJpegBytes(int width = 20, int height = 20)
        {
            using var bitmap = new SkiaSharp.SKBitmap(width, height);
            using var canvas = new SkiaSharp.SKCanvas(bitmap);
            canvas.Clear(SkiaSharp.SKColors.CornflowerBlue);
            using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 90);
            return data.ToArray();
        }

        private static CasoTIService CreateService(MyDbContext db, RecordingEmailService? emailService = null)
        {
            var email = emailService ?? new RecordingEmailService();
            var citaTIService = new CitaTIService(db, email, NullLogger<CitaTIService>.Instance);
            return new CasoTIService(db, email, citaTIService, NullLogger<CasoTIService>.Instance);
        }

        private static int SeedTipoCaso(MyDbContext db, string nombre = "Soporte de impresora")
        {
            var tipo = new TipoCaso { Nombre = nombre };
            db.TiposCaso.Add(tipo);
            db.SaveChanges();
            return tipo.Id;
        }

        private static (int UserSystemId, Users Persona) SeedTecnico(MyDbContext db, string username, string roleName, Area? area = null)
        {
            var role = db.Rols.FirstOrDefault(r => r.Name == roleName) ?? new Rol { Name = roleName };
            if (role.Id == 0)
            {
                db.Rols.Add(role);
                db.SaveChanges();
            }

            var persona = new Users { Name = username, LastName = "Apellido", Email = $"{username}@empresa.local", EmailTeams = $"{username}@empresa.local" };
            db.Users.Add(persona);
            db.SaveChanges();

            var userSystem = new UserSystem { Username = username, UserId = persona.Id, RolId = role.Id, PasswordHash = "x" };
            db.UserSystems.Add(userSystem);
            db.SaveChanges();

            return (userSystem.Id, persona);
        }

        private static Users SeedPersonaAtendida(MyDbContext db, string name, Area? area = null)
        {
            var persona = new Users
            {
                Name = name,
                LastName = "Atendida",
                Email = $"{name.ToLowerInvariant()}@empresa.local",
                EmailTeams = $"{name.ToLowerInvariant()}@empresa.local",
                AreaId = area?.Id
            };
            db.Users.Add(persona);
            db.SaveChanges();
            return persona;
        }

        private static CasoTICreateViewModel NewVm(int personaId, int tipoCasoId, string asunto = "Asunto de prueba") => new()
        {
            Asunto = asunto,
            PersonaUserId = personaId,
            TipoCasoId = tipoCasoId
        };

        // Un slot válido lejos en el futuro, inmune a la fecha/hora real en que corra el test.
        private static DateTime PickFutureSlot()
        {
            var day = DateOnly.FromDateTime(DateTime.Now.AddYears(5));
            while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                day = day.AddDays(1);
            }

            return AppointmentScheduleRules.GetValidSlotsForDay(day)[0];
        }

        [Fact]
        public async Task CreateAsync_AlwaysLeavesTecnicoUnassigned_RegardlessOfCreatorRole()
        {
            using var db = TestHelpers.CreateDbContext();
            var (adminId, adminPersona) = SeedTecnico(db, "admin1", AuthBootstrapper.AdministradorRoleName);
            var (tecnicoId, tecnicoPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var idByAdmin = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), adminId, adminPersona.Id, AuthBootstrapper.AdministradorRoleName);
            var idByTecnico = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecnicoId, tecnicoPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            Assert.Null((await db.CasosTI.SingleAsync(c => c.Id == idByAdmin)).TecnicoUserSystemId);
            Assert.Null((await db.CasosTI.SingleAsync(c => c.Id == idByTecnico)).TecnicoUserSystemId);
        }

        [Fact]
        public async Task CreateAsync_AlwaysUsesTodayRegardlessOfAnyClientInput()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var before = DateTime.UtcNow;
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            var after = DateTime.UtcNow;

            var caso = await db.CasosTI.SingleAsync(c => c.Id == casoId);
            Assert.Equal(DateOnly.FromDateTime(DateTime.Now), caso.Fecha);
            Assert.InRange(caso.CreatedAtUtc, before.AddSeconds(-1), after.AddSeconds(1));
        }

        [Fact]
        public async Task CreateAsync_ByColaborador_ForcesPersonaUserIdToActingUsersId()
        {
            using var db = TestHelpers.CreateDbContext();
            var (colaboradorAccountId, colaboradorPersona) = SeedTecnico(db, "colab1", AuthBootstrapper.ColaboradorRoleName);
            var otraPersona = SeedPersonaAtendida(db, "Otra");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            // Intenta hacerse pasar por "otraPersona" — el servicio debe ignorarlo.
            var id = await service.CreateAsync(
                NewVm(otraPersona.Id, tipoCasoId), colaboradorAccountId, colaboradorPersona.Id, AuthBootstrapper.ColaboradorRoleName);

            var caso = await db.CasosTI.SingleAsync(c => c.Id == id);
            Assert.Equal(colaboradorPersona.Id, caso.PersonaUserId);
        }

        [Fact]
        public async Task CreateAsync_SnapshotsAreaAtCreationTime_UnaffectedByLaterChange()
        {
            using var db = TestHelpers.CreateDbContext();
            var areaVentas = new Area { Name = "Ventas" };
            var areaSoporte = new Area { Name = "Soporte" };
            db.Areas.AddRange(areaVentas, areaSoporte);
            db.SaveChanges();

            var (tecnicoId, tecnicoPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1", areaVentas);
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var id = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecnicoId, tecnicoPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            persona.AreaId = areaSoporte.Id;
            await db.SaveChangesAsync();

            var caso = await db.CasosTI.SingleAsync(c => c.Id == id);
            Assert.Equal("Ventas", caso.AreaSnapshot);
        }

        [Fact]
        public async Task CreateAsync_WithoutFoto_LeavesFotoFieldsNull()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var id = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var caso = await db.CasosTI.SingleAsync(c => c.Id == id);
            Assert.Null(caso.FotoBase64);
            Assert.Null(caso.FotoContentType);
        }

        [Fact]
        public async Task CreateAsync_WithValidFoto_SavesProcessedBytesAsBase64AndSetsContentType()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var vm = NewVm(persona.Id, tipoCasoId);
            vm.Foto = new FakeFormFile(CreateTestJpegBytes());

            var id = await service.CreateAsync(vm, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var caso = await db.CasosTI.SingleAsync(c => c.Id == id);
            Assert.NotNull(caso.FotoBase64);
            Assert.Equal("image/jpeg", caso.FotoContentType);
            // Decodifica sin error y produce bytes reales — confirma el round-trip Base64, no
            // solo que el campo quedó no-nulo.
            var decoded = Convert.FromBase64String(caso.FotoBase64!);
            Assert.NotEmpty(decoded);
        }

        [Fact]
        public async Task CreateAsync_WithValidFoto_ResizesToAtMost200Px()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var vm = NewVm(persona.Id, tipoCasoId);
            vm.Foto = new FakeFormFile(CreateTestJpegBytes(width: 1000, height: 600));

            var id = await service.CreateAsync(vm, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var caso = await db.CasosTI.SingleAsync(c => c.Id == id);
            using var decodedBitmap = SkiaSharp.SKBitmap.Decode(Convert.FromBase64String(caso.FotoBase64!));
            Assert.NotNull(decodedBitmap);
            Assert.True(decodedBitmap!.Width <= 200);
            Assert.True(decodedBitmap.Height <= 200);
        }

        [Fact]
        public async Task CreateAsync_WithFotoTooLarge_ThrowsAndDoesNotPersistCaso()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var vm = NewVm(persona.Id, tipoCasoId);
            vm.Foto = new FakeFormFile(new byte[CasoTIService.MaxFotoUploadBytes + 1]);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.CreateAsync(vm, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName));
            Assert.Equal("La foto no debe superar los 2 MB.", ex.Message);
            Assert.Empty(db.CasosTI);
        }

        [Fact]
        public async Task CreateAsync_WithInvalidImageBytes_ThrowsAndDoesNotPersistCaso()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var vm = NewVm(persona.Id, tipoCasoId);
            vm.Foto = new FakeFormFile(System.Text.Encoding.UTF8.GetBytes("no soy una imagen"));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.CreateAsync(vm, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName));
            Assert.Empty(db.CasosTI);
        }

        [Fact]
        public async Task GetFotoAsync_OwnerColaborador_ReturnsBytes()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var vm = NewVm(persona.Id, tipoCasoId);
            vm.Foto = new FakeFormFile(CreateTestJpegBytes());
            var id = await service.CreateAsync(vm, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var result = await service.GetFotoAsync(id, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            Assert.NotNull(result);
            Assert.Equal("image/jpeg", result!.Value.ContentType);
        }

        [Fact]
        public async Task GetFotoAsync_OtherColaborador_ReturnsNull()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var otraPersona = SeedPersonaAtendida(db, "Persona2");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var vm = NewVm(persona.Id, tipoCasoId);
            vm.Foto = new FakeFormFile(CreateTestJpegBytes());
            var id = await service.CreateAsync(vm, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var result = await service.GetFotoAsync(id, 2, otraPersona.Id, AuthBootstrapper.ColaboradorRoleName);

            Assert.Null(result);
        }

        [Fact]
        public async Task GetFotoAsync_NoFotoOnCaso_ReturnsNull()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var id = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var result = await service.GetFotoAsync(id, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            Assert.Null(result);
        }

        [Fact]
        public async Task GetFotoAsync_TecnicoOrAdministrador_CanReadAnyonesFoto()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var (tecnicoId, tecnicoPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var vm = NewVm(persona.Id, tipoCasoId);
            vm.Foto = new FakeFormFile(CreateTestJpegBytes());
            var id = await service.CreateAsync(vm, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var result = await service.GetFotoAsync(id, tecnicoId, tecnicoPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            Assert.NotNull(result);
        }

        [Fact]
        public async Task GetFotoAsync_Auditor_OnlyIfCasoResuelto()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var (auditorId, auditorPersona) = SeedTecnico(db, "aud1", AuthBootstrapper.AuditorRoleName);
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var vm = NewVm(persona.Id, tipoCasoId);
            vm.Foto = new FakeFormFile(CreateTestJpegBytes());
            var id = await service.CreateAsync(vm, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var resultWhileAbierto = await service.GetFotoAsync(id, auditorId, auditorPersona.Id, AuthBootstrapper.AuditorRoleName);
            Assert.Null(resultWhileAbierto);

            var caso = await db.CasosTI.SingleAsync(c => c.Id == id);
            caso.Estado = CasoTIEstado.Resuelto;
            await db.SaveChangesAsync();

            var resultWhileResuelto = await service.GetFotoAsync(id, auditorId, auditorPersona.Id, AuthBootstrapper.AuditorRoleName);
            Assert.NotNull(resultWhileResuelto);
        }

        [Fact]
        public async Task DeleteAsync_WithFoto_RemovesCasoRowEntirely()
        {
            // La foto vive en base64 dentro de la misma fila (CasoTI.FotoBase64) — borrar el caso
            // ya se lleva la foto consigo, sin ningún archivo externo que limpiar aparte.
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var vm = NewVm(persona.Id, tipoCasoId);
            vm.Foto = new FakeFormFile(CreateTestJpegBytes());
            var id = await service.CreateAsync(vm, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);
            Assert.NotNull((await db.CasosTI.SingleAsync(c => c.Id == id)).FotoBase64);

            await service.DeleteAsync(id, persona.Id);

            Assert.Empty(db.CasosTI);
        }

        [Fact]
        public async Task GetIndexAsync_Tecnico_SeesAllCases()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var (tec2Id, tec2Persona) = SeedTecnico(db, "tec2", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec2Id, tec2Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            var result = await service.GetIndexAsync(tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName, new CasoTIIndexFilterViewModel());

            Assert.Equal(2, result.Count);
        }

        [Fact]
        public async Task GetIndexAsync_Colaborador_OnlySeesOwnCasesAsPersona()
        {
            using var db = TestHelpers.CreateDbContext();
            var (colab1Id, colab1Persona) = SeedTecnico(db, "colab1", AuthBootstrapper.ColaboradorRoleName);
            var (colab2Id, colab2Persona) = SeedTecnico(db, "colab2", AuthBootstrapper.ColaboradorRoleName);
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            await service.CreateAsync(NewVm(colab1Persona.Id, tipoCasoId), colab1Id, colab1Persona.Id, AuthBootstrapper.ColaboradorRoleName);
            await service.CreateAsync(NewVm(colab2Persona.Id, tipoCasoId), colab2Id, colab2Persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var result = await service.GetIndexAsync(colab1Id, colab1Persona.Id, AuthBootstrapper.ColaboradorRoleName, new CasoTIIndexFilterViewModel());

            Assert.Single(result);
            Assert.Equal($"{colab1Persona.Name} {colab1Persona.LastName}", result[0].PersonaNombre);
        }

        [Fact]
        public async Task GetIndexAsync_Admin_SeesAllOrFilteredByTecnico()
        {
            using var db = TestHelpers.CreateDbContext();
            var (adminId, adminPersona) = SeedTecnico(db, "admin1", AuthBootstrapper.AdministradorRoleName);
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var (tec2Id, tec2Persona) = SeedTecnico(db, "tec2", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var id1 = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            var id2 = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec2Id, tec2Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            // Simula que cada caso ya fue resuelto por su respectivo técnico (un caso recién
            // creado ya no nace asignado, ver CreateAsync_AlwaysLeavesTecnicoUnassigned...).
            (await db.CasosTI.SingleAsync(c => c.Id == id1)).TecnicoUserSystemId = tec1Id;
            (await db.CasosTI.SingleAsync(c => c.Id == id2)).TecnicoUserSystemId = tec2Id;
            await db.SaveChangesAsync();

            var all = await service.GetIndexAsync(adminId, adminPersona.Id, AuthBootstrapper.AdministradorRoleName, new CasoTIIndexFilterViewModel());
            Assert.Equal(2, all.Count);

            var filtered = await service.GetIndexAsync(adminId, adminPersona.Id, AuthBootstrapper.AdministradorRoleName,
                new CasoTIIndexFilterViewModel { TecnicoUserSystemId = tec1Id });
            Assert.Single(filtered);
        }

        [Fact]
        public async Task GetIndexAsync_FiltersByAsuntoPersonaFechaEstado()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Daniel");
            var otraPersona = SeedPersonaAtendida(db, "Marcela");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var idImpresora = await service.CreateAsync(
                NewVm(persona.Id, tipoCasoId, "Impresora no imprime"), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            var idRed = await service.CreateAsync(
                NewVm(otraPersona.Id, tipoCasoId, "Sin acceso a internet"), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            // La fecha ya no viene del cliente (CreateAsync siempre usa "hoy") — para probar el
            // filtro FechaDesde/Hasta con fechas distintas, se sobrescribe directo en la entidad.
            (await db.CasosTI.SingleAsync(c => c.Id == idImpresora)).Fecha = new DateOnly(2026, 3, 1);
            (await db.CasosTI.SingleAsync(c => c.Id == idRed)).Fecha = new DateOnly(2026, 6, 1);
            await db.SaveChangesAsync();

            var porAsunto = await service.GetIndexAsync(tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName,
                new CasoTIIndexFilterViewModel { Asunto = "impresora" });
            Assert.Single(porAsunto);
            Assert.Equal(idImpresora, porAsunto[0].Id);

            var porPersona = await service.GetIndexAsync(tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName,
                new CasoTIIndexFilterViewModel { PersonaNombre = "Marcela" });
            Assert.Single(porPersona);
            Assert.Equal(idRed, porPersona[0].Id);

            var porFecha = await service.GetIndexAsync(tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName,
                new CasoTIIndexFilterViewModel { FechaDesde = new DateOnly(2026, 5, 1) });
            Assert.Single(porFecha);
            Assert.Equal(idRed, porFecha[0].Id);

            var resueltoId = idImpresora;
            (await db.CasosTI.SingleAsync(c => c.Id == resueltoId)).Estado = CasoTIEstado.Resuelto;
            await db.SaveChangesAsync();

            var porEstado = await service.GetIndexAsync(tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName,
                new CasoTIIndexFilterViewModel { Estado = CasoTIEstado.Resuelto });
            Assert.Single(porEstado);
            Assert.Equal(idImpresora, porEstado[0].Id);
        }

        [Fact]
        public async Task GetIndexAsync_Auditor_OnlySeesResueltoCases()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var (auditorId, auditorPersona) = SeedTecnico(db, "auditor1", AuthBootstrapper.AuditorRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var abiertoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            var resueltoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            var resuelto = await db.CasosTI.SingleAsync(c => c.Id == resueltoId);
            resuelto.Estado = CasoTIEstado.Resuelto;
            await db.SaveChangesAsync();

            var result = await service.GetIndexAsync(auditorId, auditorPersona.Id, AuthBootstrapper.AuditorRoleName, new CasoTIIndexFilterViewModel());

            Assert.Single(result);
            Assert.DoesNotContain(result, r => r.Id == abiertoId);
        }

        [Fact]
        public async Task GetDetailAsync_Tecnico_CanViewAnyCase()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var (tec2Id, tec2Persona) = SeedTecnico(db, "tec2", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            var result = await service.GetDetailAsync(casoId, tec2Id, tec2Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            Assert.NotNull(result);
            Assert.True(result!.CanResolve);
        }

        [Fact]
        public async Task GetDetailAsync_Colaborador_ReturnsNullForOtherPersonaCase()
        {
            using var db = TestHelpers.CreateDbContext();
            var (colab1Id, colab1Persona) = SeedTecnico(db, "colab1", AuthBootstrapper.ColaboradorRoleName);
            var (colab2Id, colab2Persona) = SeedTecnico(db, "colab2", AuthBootstrapper.ColaboradorRoleName);
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var casoId = await service.CreateAsync(NewVm(colab1Persona.Id, tipoCasoId), colab1Id, colab1Persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var result = await service.GetDetailAsync(casoId, colab2Id, colab2Persona.Id, AuthBootstrapper.ColaboradorRoleName);

            Assert.Null(result);
        }

        [Fact]
        public async Task GetDetailAsync_Auditor_ReturnsNullWhileAbierto_NonNullOnceResuelto()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var (auditorId, auditorPersona) = SeedTecnico(db, "auditor1", AuthBootstrapper.AuditorRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            Assert.Null(await service.GetDetailAsync(casoId, auditorId, auditorPersona.Id, AuthBootstrapper.AuditorRoleName));

            var caso = await db.CasosTI.SingleAsync(c => c.Id == casoId);
            caso.Estado = CasoTIEstado.Resuelto;
            await db.SaveChangesAsync();

            Assert.NotNull(await service.GetDetailAsync(casoId, auditorId, auditorPersona.Id, AuthBootstrapper.AuditorRoleName));
        }

        [Fact]
        public async Task ResolveAsync_AnyTecnicoCanResolveAnyOpenCase_AndGetsAssignedAsOwner()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var (tec2Id, tec2Persona) = SeedTecnico(db, "tec2", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var emailService = new RecordingEmailService();
            var service = CreateService(db, emailService);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            await service.ResolveAsync(casoId, "Resuelto por tec2", tec2Id, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}");

            var caso = await db.CasosTI.SingleAsync(c => c.Id == casoId);
            Assert.Equal(CasoTIEstado.Resuelto, caso.Estado);
            Assert.Equal(tec2Id, caso.TecnicoUserSystemId);
            // CreateAsync ya notificó a tec1 y tec2 (ambos Técnico en Sistemas activos) y a la
            // persona (confirmación de creación); el Resolve agrega una cuarta: la de resolución
            // a la persona atendida.
            Assert.Equal(4, emailService.Sent.Count);
            Assert.Contains(emailService.Sent, s => s.ToEmail == persona.Email && s.Subject == "Tu caso de soporte TI fue resuelto");
        }

        [Fact]
        public async Task ResolveAsync_ThrowsWhenPersonaEmailEmpty()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = new Users { Name = "SinCorreo", LastName = "Apellido", Email = "", EmailTeams = "" };
            db.Users.Add(persona);
            await db.SaveChangesAsync();
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ResolveAsync(casoId, "Resuelto", tec1Id, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}"));
        }

        [Fact]
        public async Task ResolveAsync_ThrowsWhenNotasEmpty()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ResolveAsync(casoId, "  ", tec1Id, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}"));
        }

        [Fact]
        public async Task ResolveAsync_ThrowsOnDoubleResolve()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var emailService = new RecordingEmailService();
            var service = CreateService(db, emailService);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            await service.ResolveAsync(casoId, "Resuelto", tec1Id, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}");

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ResolveAsync(casoId, "Resuelto otra vez", tec1Id, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}"));

            // CreateAsync notificó a tec1 + a la persona (confirmación de creación, 2 correos) +
            // el primer Resolve (1 correo) = 3; el segundo intento, al fallar, no debe agregar
            // un cuarto.
            Assert.Equal(3, emailService.Sent.Count);
        }

        [Fact]
        public async Task ResolveAsync_HappyPath_SetsStateTokenAssignsTecnicoAndSendsEmail()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var emailService = new RecordingEmailService();
            var service = CreateService(db, emailService);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            await service.ResolveAsync(casoId, "Se reemplazó el cartucho", tec1Id, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}");

            var caso = await db.CasosTI.SingleAsync(c => c.Id == casoId);
            Assert.Equal(CasoTIEstado.Resuelto, caso.Estado);
            Assert.Equal("Se reemplazó el cartucho", caso.Notas);
            Assert.Equal(tec1Id, caso.TecnicoUserSystemId);
            Assert.NotNull(caso.ResolvedAtUtc);
            Assert.NotNull(caso.RatingToken);
            Assert.NotEqual(Guid.Empty, caso.RatingToken!.Value);

            // CreateAsync notificó a tec1 + a la persona (confirmación de creación, 2 correos) +
            // la resolución a la persona (otro) = 3.
            Assert.Equal(3, emailService.Sent.Count);
            var resolutionEmail = Assert.Single(emailService.Sent, s => s.ToEmail == persona.Email && s.Subject == "Tu caso de soporte TI fue resuelto");
            Assert.Contains(caso.RatingToken.Value.ToString(), resolutionEmail.BodyHtml);
        }

        [Fact]
        public async Task ResolveAsync_LeavesCaseAbiertoWhenEmailFails()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var emailService = new RecordingEmailService { ThrowOnSend = true };
            var service = CreateService(db, emailService);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ResolveAsync(casoId, "Resuelto", tec1Id, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}"));

            var caso = await db.CasosTI.SingleAsync(c => c.Id == casoId);
            Assert.Equal(CasoTIEstado.Abierto, caso.Estado);
            Assert.Null(caso.ResolvedAtUtc);
            Assert.Null(caso.RatingToken);
            Assert.Null(caso.TecnicoUserSystemId);
        }

        [Fact]
        public async Task ResolveAsync_Admin_CanResolveAnyCase()
        {
            using var db = TestHelpers.CreateDbContext();
            var (adminId, adminPersona) = SeedTecnico(db, "admin1", AuthBootstrapper.AdministradorRoleName);
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            await service.ResolveAsync(casoId, "Resuelto por admin", adminId, AuthBootstrapper.AdministradorRoleName, token => $"https://x/{token}");

            var caso = await db.CasosTI.SingleAsync(c => c.Id == casoId);
            Assert.Equal(CasoTIEstado.Resuelto, caso.Estado);
            Assert.Equal(adminId, caso.TecnicoUserSystemId);
        }

        [Fact]
        public async Task DeleteAsync_Colaborador_CanDeleteOwnOpenCase()
        {
            using var db = TestHelpers.CreateDbContext();
            var (colabId, colabPersona) = SeedTecnico(db, "colab1", AuthBootstrapper.ColaboradorRoleName);
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(colabPersona.Id, tipoCasoId), colabId, colabPersona.Id, AuthBootstrapper.ColaboradorRoleName);

            await service.DeleteAsync(casoId, colabPersona.Id);

            Assert.False(await db.CasosTI.AnyAsync(c => c.Id == casoId));
        }

        [Fact]
        public async Task DeleteAsync_ThrowsWhenNotOwner()
        {
            using var db = TestHelpers.CreateDbContext();
            var (colab1Id, colab1Persona) = SeedTecnico(db, "colab1", AuthBootstrapper.ColaboradorRoleName);
            var (_, colab2Persona) = SeedTecnico(db, "colab2", AuthBootstrapper.ColaboradorRoleName);
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(colab1Persona.Id, tipoCasoId), colab1Id, colab1Persona.Id, AuthBootstrapper.ColaboradorRoleName);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteAsync(casoId, colab2Persona.Id));
            Assert.True(await db.CasosTI.AnyAsync(c => c.Id == casoId));
        }

        [Fact]
        public async Task DeleteAsync_ThrowsWhenCaseIsResuelto()
        {
            using var db = TestHelpers.CreateDbContext();
            var (colabId, colabPersona) = SeedTecnico(db, "colab1", AuthBootstrapper.ColaboradorRoleName);
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(colabPersona.Id, tipoCasoId), colabId, colabPersona.Id, AuthBootstrapper.ColaboradorRoleName);
            var caso = await db.CasosTI.SingleAsync(c => c.Id == casoId);
            caso.Estado = CasoTIEstado.Resuelto;
            await db.SaveChangesAsync();

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteAsync(casoId, colabPersona.Id));
            Assert.True(await db.CasosTI.AnyAsync(c => c.Id == casoId));
        }

        [Fact]
        public async Task GetRatingPromptAsync_ReturnsNullForUnknownToken()
        {
            using var db = TestHelpers.CreateDbContext();
            var service = CreateService(db);

            Assert.Null(await service.GetRatingPromptAsync(Guid.NewGuid()));
        }

        [Fact]
        public async Task GetRatingPromptAsync_ReturnsCaseForValidUnsubmittedToken()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await service.ResolveAsync(casoId, "Resuelto", tec1Id, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}");
            var caso = await db.CasosTI.SingleAsync(c => c.Id == casoId);

            var prompt = await service.GetRatingPromptAsync(caso.RatingToken!.Value);

            Assert.NotNull(prompt);
            Assert.False(prompt!.AlreadySubmitted);
            Assert.Equal("Resuelto", prompt.Notas);
        }

        [Fact]
        public async Task SubmitRatingAsync_ReturnsTokenNotFoundAndWritesNothing()
        {
            using var db = TestHelpers.CreateDbContext();
            var service = CreateService(db);

            var result = await service.SubmitRatingAsync(Guid.NewGuid(), 5, "Excelente");

            Assert.Equal(CasoTIRatingSubmitResult.TokenNotFound, result);
        }

        [Fact]
        public async Task SubmitRatingAsync_HappyPath_PersistsRating()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await service.ResolveAsync(casoId, "Resuelto", tec1Id, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}");
            var token = (await db.CasosTI.SingleAsync(c => c.Id == casoId)).RatingToken!.Value;

            var result = await service.SubmitRatingAsync(token, 5, "Excelente atención");

            Assert.Equal(CasoTIRatingSubmitResult.Ok, result);
            var caso = await db.CasosTI.SingleAsync(c => c.Id == casoId);
            Assert.Equal(5, caso.RatingValue);
            Assert.Equal("Excelente atención", caso.RatingComment);
            Assert.NotNull(caso.RatingSubmittedAtUtc);
        }

        [Fact]
        public async Task SubmitRatingAsync_SecondSubmitDoesNotOverwriteFirst()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await service.ResolveAsync(casoId, "Resuelto", tec1Id, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}");
            var token = (await db.CasosTI.SingleAsync(c => c.Id == casoId)).RatingToken!.Value;

            var first = await service.SubmitRatingAsync(token, 5, "Excelente");
            var second = await service.SubmitRatingAsync(token, 1, "Intento de sobreescribir");

            Assert.Equal(CasoTIRatingSubmitResult.Ok, first);
            Assert.Equal(CasoTIRatingSubmitResult.AlreadySubmitted, second);
            var caso = await db.CasosTI.SingleAsync(c => c.Id == casoId);
            Assert.Equal(5, caso.RatingValue);
            Assert.Equal("Excelente", caso.RatingComment);
        }

        [Fact]
        public async Task TakeAsync_HappyPath_AssignsTecnicoAndMovesToEnProgreso()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var emailService = new RecordingEmailService();
            var service = CreateService(db, emailService);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            emailService.Sent.Clear(); // Descarta el correo de aviso de CreateAsync a los técnicos.

            await service.TakeAsync(casoId, tecId, AuthBootstrapper.TecnicoSistemasRoleName, caseId => $"https://x/{caseId}");

            var caso = await db.CasosTI.SingleAsync(c => c.Id == casoId);
            Assert.Equal(CasoTIEstado.EnProgreso, caso.Estado);
            Assert.Equal(tecId, caso.TecnicoUserSystemId);
            Assert.Single(emailService.Sent);
            Assert.Equal(persona.Email, emailService.Sent[0].ToEmail);
        }

        [Fact]
        public async Task TakeAsync_ThrowsWhenCaseAlreadyTaken()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var (tec2Id, _) = SeedTecnico(db, "tec2", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await service.TakeAsync(casoId, tec1Id, AuthBootstrapper.TecnicoSistemasRoleName);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.TakeAsync(casoId, tec2Id, AuthBootstrapper.TecnicoSistemasRoleName));
        }

        [Fact]
        public async Task TakeAsync_ThrowsWhenCaseAlreadyResuelto()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await service.ResolveAsync(casoId, "Resuelto", tecId, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}");

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.TakeAsync(casoId, tecId, AuthBootstrapper.TecnicoSistemasRoleName));
        }

        [Fact]
        public async Task TakeAsync_ThrowsWhenActorIsColaborador()
        {
            using var db = TestHelpers.CreateDbContext();
            var (colabId, colabPersona) = SeedTecnico(db, "colab1", AuthBootstrapper.ColaboradorRoleName);
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(colabPersona.Id, tipoCasoId), colabId, colabPersona.Id, AuthBootstrapper.ColaboradorRoleName);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.TakeAsync(casoId, colabId, AuthBootstrapper.ColaboradorRoleName));
        }

        [Fact]
        public async Task ResolveAsync_AllowsResolvingDirectlyFromAbierto()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            await service.ResolveAsync(casoId, "Resuelto directo", tecId, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}");

            Assert.Equal(CasoTIEstado.Resuelto, (await db.CasosTI.SingleAsync(c => c.Id == casoId)).Estado);
        }

        [Fact]
        public async Task ResolveAsync_AllowsResolvingFromEnProgreso()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await service.TakeAsync(casoId, tecId, AuthBootstrapper.TecnicoSistemasRoleName);

            await service.ResolveAsync(casoId, "Resuelto desde en progreso", tecId, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}");

            Assert.Equal(CasoTIEstado.Resuelto, (await db.CasosTI.SingleAsync(c => c.Id == casoId)).Estado);
        }

        [Fact]
        public async Task ResolveAsync_ThrowsWhenAlreadyResuelto()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await service.ResolveAsync(casoId, "Resuelto", tecId, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}");

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ResolveAsync(casoId, "Otra vez", tecId, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}"));
        }

        [Fact]
        public async Task AddUpdateAsync_PostedByTecnico_NotifiesColaborador()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var emailService = new RecordingEmailService();
            var service = CreateService(db, emailService);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await service.TakeAsync(casoId, tecId, AuthBootstrapper.TecnicoSistemasRoleName);
            emailService.Sent.Clear();

            await service.AddUpdateAsync(casoId, "Reiniciando el equipo, en proceso.", tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            var update = Assert.Single(await db.CasoTIUpdates.Where(u => u.CasoTIId == casoId).ToListAsync());
            Assert.Equal(tecId, update.AuthorUserSystemId);
            Assert.Equal("Reiniciando el equipo, en proceso.", update.Mensaje);
            Assert.Single(emailService.Sent);
            Assert.Equal(persona.Email, emailService.Sent[0].ToEmail);
        }

        [Fact]
        public async Task AddUpdateAsync_PostedByOwningColaborador_NotifiesAssignedTecnico()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var (colabId, colabPersona) = SeedTecnico(db, "colab1", AuthBootstrapper.ColaboradorRoleName);
            var tipoCasoId = SeedTipoCaso(db);
            var emailService = new RecordingEmailService();
            var service = CreateService(db, emailService);
            var casoId = await service.CreateAsync(NewVm(colabPersona.Id, tipoCasoId), colabId, colabPersona.Id, AuthBootstrapper.ColaboradorRoleName);
            await service.TakeAsync(casoId, tecId, AuthBootstrapper.TecnicoSistemasRoleName);
            emailService.Sent.Clear();

            await service.AddUpdateAsync(casoId, "¿Ya hay avance?", colabId, colabPersona.Id, AuthBootstrapper.ColaboradorRoleName);

            Assert.Single(emailService.Sent);
            Assert.Equal(tecPersona.Email, emailService.Sent[0].ToEmail);
        }

        [Fact]
        public async Task AddUpdateAsync_PostedByColaboradorBeforeAssignment_DoesNotThrowAndSkipsEmail()
        {
            using var db = TestHelpers.CreateDbContext();
            var (colabId, colabPersona) = SeedTecnico(db, "colab1", AuthBootstrapper.ColaboradorRoleName);
            var tipoCasoId = SeedTipoCaso(db);
            var emailService = new RecordingEmailService();
            var service = CreateService(db, emailService);
            var casoId = await service.CreateAsync(NewVm(colabPersona.Id, tipoCasoId), colabId, colabPersona.Id, AuthBootstrapper.ColaboradorRoleName);
            emailService.Sent.Clear();

            await service.AddUpdateAsync(casoId, "Sigo esperando respuesta.", colabId, colabPersona.Id, AuthBootstrapper.ColaboradorRoleName);

            Assert.Single(await db.CasoTIUpdates.Where(u => u.CasoTIId == casoId).ToListAsync());
            Assert.Empty(emailService.Sent);
        }

        [Fact]
        public async Task AddUpdateAsync_ThrowsWhenPostedByUnrelatedColaborador()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var (otherColabId, otherColabPersona) = SeedTecnico(db, "colab2", AuthBootstrapper.ColaboradorRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.AddUpdateAsync(casoId, "Intento ajeno", otherColabId, otherColabPersona.Id, AuthBootstrapper.ColaboradorRoleName));
        }

        [Fact]
        public async Task AddUpdateAsync_ThrowsWhenCaseAlreadyResuelto()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await service.ResolveAsync(casoId, "Resuelto", tecId, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}");

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.AddUpdateAsync(casoId, "Tarde", tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName));
        }

        [Fact]
        public async Task AddUpdateAsync_ThrowsWhenMensajeIsBlank()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.AddUpdateAsync(casoId, "   ", tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName));
        }

        [Fact]
        public async Task GetDetailAsync_ReflectsTakenCaseFlagsAndUpdatesInOrder()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            var beforeTake = await service.GetDetailAsync(casoId, tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            Assert.True(beforeTake!.CanTake);
            Assert.True(beforeTake.CanResolve); // Abierto también permite resolver directo, sin pasar por "Tomar caso".

            await service.TakeAsync(casoId, tecId, AuthBootstrapper.TecnicoSistemasRoleName);
            await service.AddUpdateAsync(casoId, "Primer avance", tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await service.AddUpdateAsync(casoId, "Segundo avance", tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            var afterTake = await service.GetDetailAsync(casoId, tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            Assert.False(afterTake!.CanTake);
            Assert.True(afterTake.CanResolve);
            Assert.True(afterTake.CanAddUpdate);
            Assert.Equal(2, afterTake.Updates.Count);
            Assert.Equal("Primer avance", afterTake.Updates[0].Mensaje);
            Assert.Equal("Segundo avance", afterTake.Updates[1].Mensaje);
        }

        [Fact]
        public async Task GetDetailAsync_Colaborador_CanAddUpdateOnOwnCaseButNotOnOthers()
        {
            using var db = TestHelpers.CreateDbContext();
            var (colab1Id, colab1Persona) = SeedTecnico(db, "colab1", AuthBootstrapper.ColaboradorRoleName);
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var casoId = await service.CreateAsync(NewVm(colab1Persona.Id, tipoCasoId), colab1Id, colab1Persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var detail = await service.GetDetailAsync(casoId, colab1Id, colab1Persona.Id, AuthBootstrapper.ColaboradorRoleName);

            Assert.True(detail!.CanAddUpdate);
            Assert.False(detail.CanTake);
        }

        // CreateAsync ya no acepta una fecha del cliente (siempre usa "hoy") — para los tests de
        // GetStatsAsync, que necesitan fechas específicas para probar agrupaciones por
        // semana/mes/año, este helper inserta el caso directo vía EF en vez de pasar por el
        // servicio. tecnicoId/tecnicoPersonaId quedan sin usar en el cuerpo pero se conservan en
        // la firma para no tocar ningún call site existente.
        private async Task<int> CreateCasoOnDateAsync(MyDbContext db, CasoTIService service, int tecnicoId, int tecnicoPersonaId, int personaId, int tipoCasoId, DateOnly fecha)
        {
            var caso = new CasoTI
            {
                Fecha = fecha,
                Asunto = "Asunto de prueba",
                PersonaUserId = personaId,
                TipoCasoId = tipoCasoId,
                Estado = CasoTIEstado.Abierto,
                CreatedAtUtc = fecha.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
            };
            db.CasosTI.Add(caso);
            await db.SaveChangesAsync();
            return caso.Id;
        }

        [Fact]
        public async Task GetStatsAsync_DiaSemana_BucketsByCalendarWeekday()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            // 2026-01-05 es lunes, 2026-01-06 es martes.
            await CreateCasoOnDateAsync(db, service, tecId, tecPersona.Id, persona.Id, tipoCasoId, new DateOnly(2026, 1, 5));
            await CreateCasoOnDateAsync(db, service, tecId, tecPersona.Id, persona.Id, tipoCasoId, new DateOnly(2026, 1, 5));
            await CreateCasoOnDateAsync(db, service, tecId, tecPersona.Id, persona.Id, tipoCasoId, new DateOnly(2026, 1, 6));

            var stats = await service.GetStatsAsync(tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName, null, CasoTIGranularidad.DiaSemana, null, null);

            Assert.Equal(7, stats.BarChart.Labels.Count);
            Assert.Equal("Lunes", stats.BarChart.Labels[0]);
            Assert.Equal(2, stats.BarChart.Values[0]);
            Assert.Equal("Martes", stats.BarChart.Labels[1]);
            Assert.Equal(1, stats.BarChart.Values[1]);
        }

        [Fact]
        public async Task GetStatsAsync_Semana_GroupsSameIsoWeekTogether()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            await CreateCasoOnDateAsync(db, service, tecId, tecPersona.Id, persona.Id, tipoCasoId, new DateOnly(2026, 1, 5));
            await CreateCasoOnDateAsync(db, service, tecId, tecPersona.Id, persona.Id, tipoCasoId, new DateOnly(2026, 1, 6));
            await CreateCasoOnDateAsync(db, service, tecId, tecPersona.Id, persona.Id, tipoCasoId, new DateOnly(2026, 1, 19));

            var stats = await service.GetStatsAsync(tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName, null, CasoTIGranularidad.Semana, null, null);

            Assert.Equal(2, stats.BarChart.Labels.Count);
            Assert.Equal(2, stats.BarChart.Values[0]);
            Assert.Equal(1, stats.BarChart.Values[1]);
        }

        [Fact]
        public async Task GetStatsAsync_Mes_DoesNotMergeAcrossYearBoundary()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            await CreateCasoOnDateAsync(db, service, tecId, tecPersona.Id, persona.Id, tipoCasoId, new DateOnly(2025, 12, 15));
            await CreateCasoOnDateAsync(db, service, tecId, tecPersona.Id, persona.Id, tipoCasoId, new DateOnly(2026, 1, 15));

            var stats = await service.GetStatsAsync(tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName, null, CasoTIGranularidad.Mes, null, null);

            Assert.Equal(2, stats.BarChart.Labels.Count);
            Assert.Equal("dic 2025", stats.BarChart.Labels[0]);
            Assert.Equal("ene 2026", stats.BarChart.Labels[1]);
        }

        [Fact]
        public async Task GetStatsAsync_PieChart_CountsPerTipoCasoAndRespectsMonthFilter()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoRed = SeedTipoCaso(db, "Problema de red");
            var tipoImpresora = SeedTipoCaso(db, "Soporte de impresora");
            var service = CreateService(db);

            await CreateCasoOnDateAsync(db, service, tecId, tecPersona.Id, persona.Id, tipoRed, new DateOnly(2026, 1, 10));
            await CreateCasoOnDateAsync(db, service, tecId, tecPersona.Id, persona.Id, tipoImpresora, new DateOnly(2026, 2, 10));

            var statsEnero = await service.GetStatsAsync(tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName, null, CasoTIGranularidad.Mes, 1, 2026);
            Assert.Single(statsEnero.PieChart.Labels);
            Assert.Equal("Problema de red", statsEnero.PieChart.Labels[0]);

            var statsTodos = await service.GetStatsAsync(tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName, null, CasoTIGranularidad.Mes, null, null);
            Assert.Equal(2, statsTodos.PieChart.Labels.Count);
        }

        [Fact]
        public async Task GetStatsAsync_RoleScoping_TecnicoSeesAll_AdminFilters_AuditorOnlyResuelto()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var (tec2Id, tec2Persona) = SeedTecnico(db, "tec2", AuthBootstrapper.TecnicoSistemasRoleName);
            var (adminId, adminPersona) = SeedTecnico(db, "admin1", AuthBootstrapper.AdministradorRoleName);
            var (auditorId, auditorPersona) = SeedTecnico(db, "auditor1", AuthBootstrapper.AuditorRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var abiertoId = await CreateCasoOnDateAsync(db, service, tec1Id, tec1Persona.Id, persona.Id, tipoCasoId, new DateOnly(2026, 1, 5));
            var resueltoId = await CreateCasoOnDateAsync(db, service, tec1Id, tec1Persona.Id, persona.Id, tipoCasoId, new DateOnly(2026, 1, 6));
            var resuelto = await db.CasosTI.SingleAsync(c => c.Id == resueltoId);
            resuelto.Estado = CasoTIEstado.Resuelto;
            resuelto.TecnicoUserSystemId = tec2Id; // simula que tec2 fue quien lo resolvió
            await db.SaveChangesAsync();

            // Técnico ahora ve TODOS los casos (ya no solo los propios).
            var tec1Stats = await service.GetStatsAsync(tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName, null, CasoTIGranularidad.DiaSemana, null, null);
            Assert.Equal(2, tec1Stats.BarChart.Values.Sum());

            var adminStatsFiltered = await service.GetStatsAsync(adminId, adminPersona.Id, AuthBootstrapper.AdministradorRoleName, tec2Id, CasoTIGranularidad.DiaSemana, null, null);
            Assert.Equal(1, adminStatsFiltered.BarChart.Values.Sum());

            var adminStatsAll = await service.GetStatsAsync(adminId, adminPersona.Id, AuthBootstrapper.AdministradorRoleName, null, CasoTIGranularidad.DiaSemana, null, null);
            Assert.Equal(2, adminStatsAll.BarChart.Values.Sum());

            var auditorStats = await service.GetStatsAsync(auditorId, auditorPersona.Id, AuthBootstrapper.AuditorRoleName, null, CasoTIGranularidad.DiaSemana, null, null);
            Assert.Equal(1, auditorStats.BarChart.Values.Sum());
        }

        private static async Task<int> SeedResolvedCasoAsync(MyDbContext db, int tecnicoId, int personaId, int tipoCasoId, DateTime createdAtUtc, DateTime resolvedAtUtc)
        {
            var caso = new CasoTI
            {
                Fecha = DateOnly.FromDateTime(createdAtUtc),
                Asunto = "Asunto de prueba",
                PersonaUserId = personaId,
                TipoCasoId = tipoCasoId,
                TecnicoUserSystemId = tecnicoId,
                Estado = CasoTIEstado.Resuelto,
                CreatedAtUtc = createdAtUtc,
                ResolvedAtUtc = resolvedAtUtc
            };
            db.CasosTI.Add(caso);
            await db.SaveChangesAsync();
            return caso.Id;
        }

        private static async Task<int> SeedResolvedCasoWithCitaAsync(
            MyDbContext db, int tecnicoId, int personaId, int tipoCasoId,
            DateTime createdAtUtc, DateTime citaFechaHora, DateTime resolvedAtUtc, CitaTIEstado citaEstado = CitaTIEstado.Programada)
        {
            var casoId = await SeedResolvedCasoAsync(db, tecnicoId, personaId, tipoCasoId, createdAtUtc, resolvedAtUtc);
            db.CitasTI.Add(new CitaTI
            {
                CasoTIId = casoId,
                FechaHora = citaFechaHora,
                DurationMinutes = AppointmentScheduleRules.SlotDurationMinutes,
                Estado = citaEstado,
                CreatedAtUtc = createdAtUtc,
                CreatedByUserSystemId = tecnicoId
            });
            await db.SaveChangesAsync();
            return casoId;
        }

        [Fact]
        public async Task GetStatsAsync_UsesCitaFechaHora_AsResolutionStartWhenCasoHasScheduledAppointment()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, "Formateo de equipo");
            var service = CreateService(db);

            // Creado días antes de la cita pactada — si el cálculo usara CreatedAtUtc, el
            // promedio sería de varios días; usando la cita, son solo 30 minutos.
            var creadoUtc = new DateTime(2026, 1, 1, 14, 0, 0, DateTimeKind.Utc);
            var citaUtc = new DateTime(2026, 1, 5, 14, 0, 0, DateTimeKind.Utc); // lunes 09:00 Bogotá
            var resueltoUtc = citaUtc.AddMinutes(30);
            await SeedResolvedCasoWithCitaAsync(db, tecId, persona.Id, tipoCasoId, creadoUtc, citaUtc, resueltoUtc);

            var stats = await service.GetStatsAsync(tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName, null, CasoTIGranularidad.DiaSemana, null, null);

            var index = stats.PieChart.Labels.IndexOf("Formateo de equipo");
            Assert.Equal("30 min", stats.PieAvgResolutionLabels[index]);
        }

        [Fact]
        public async Task GetStatsAsync_FallsBackToCreatedAtUtc_WhenCitaWasCancelledWithoutRescheduling()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, "Formateo de equipo");
            var service = CreateService(db);

            // Mismo caso frontera viernes-noche -> lunes-mañana ya validado en otro test (60
            // minutos hábiles), pero con una cita CANCELADA sin reprogramar — debe ignorarse y
            // caer de vuelta a CreatedAtUtc.
            var creadoUtc = new DateTime(2026, 1, 2, 23, 0, 0, DateTimeKind.Utc);
            var resueltoUtc = new DateTime(2026, 1, 5, 14, 0, 0, DateTimeKind.Utc);
            var citaUtc = new DateTime(2026, 1, 5, 15, 0, 0, DateTimeKind.Utc);
            await SeedResolvedCasoWithCitaAsync(db, tecId, persona.Id, tipoCasoId, creadoUtc, citaUtc, resueltoUtc, CitaTIEstado.Cancelada);

            var stats = await service.GetStatsAsync(tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName, null, CasoTIGranularidad.DiaSemana, null, null);

            var index = stats.PieChart.Labels.IndexOf("Formateo de equipo");
            Assert.Equal("1h 0m", stats.PieAvgResolutionLabels[index]);
        }

        [Fact]
        public async Task GetStatsAsync_ClampsToZero_WhenResolvedBeforeScheduledAppointmentTime()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, "Formateo de equipo");
            var service = CreateService(db);

            // El técnico resolvió el caso de forma remota antes de la hora de la cita pactada —
            // la resta daría negativo; debe quedar en 0, no negativo.
            var creadoUtc = new DateTime(2026, 1, 5, 13, 0, 0, DateTimeKind.Utc);
            var resueltoUtc = new DateTime(2026, 1, 5, 14, 0, 0, DateTimeKind.Utc); // 09:00 Bogotá
            var citaUtc = new DateTime(2026, 1, 5, 15, 0, 0, DateTimeKind.Utc); // 10:00 Bogotá, después de resuelto
            await SeedResolvedCasoWithCitaAsync(db, tecId, persona.Id, tipoCasoId, creadoUtc, citaUtc, resueltoUtc);

            var stats = await service.GetStatsAsync(tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName, null, CasoTIGranularidad.DiaSemana, null, null);

            var index = stats.PieChart.Labels.IndexOf("Formateo de equipo");
            Assert.Equal("0 min", stats.PieAvgResolutionLabels[index]);
        }

        [Fact]
        public async Task GetRatingsAsync_UsesCitaFechaHora_AsResolutionStartWhenCasoHasScheduledAppointment()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, _) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var creadoUtc = new DateTime(2026, 1, 1, 14, 0, 0, DateTimeKind.Utc);
            var citaUtc = new DateTime(2026, 1, 5, 14, 0, 0, DateTimeKind.Utc);
            var resueltoUtc = citaUtc.AddMinutes(30);
            await SeedResolvedCasoWithCitaAsync(db, tecId, persona.Id, tipoCasoId, creadoUtc, citaUtc, resueltoUtc);

            var ratings = await service.GetRatingsAsync(tecId, 0, AuthBootstrapper.TecnicoSistemasRoleName, null);

            var resumen = ratings.Resumen.Single(r => r.TecnicoUserSystemId == tecId);
            Assert.Equal(30, resumen.TiempoPromedioResolucionMinutos);
            Assert.Equal("30 min", resumen.TiempoPromedioResolucionLabel);
        }

        [Fact]
        public async Task GetRatingsAsync_FallsBackToCreatedAtUtc_WhenCitaWasCancelledWithoutRescheduling()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, _) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var creadoUtc = new DateTime(2026, 1, 2, 23, 0, 0, DateTimeKind.Utc);
            var resueltoUtc = new DateTime(2026, 1, 5, 14, 0, 0, DateTimeKind.Utc);
            var citaUtc = new DateTime(2026, 1, 5, 15, 0, 0, DateTimeKind.Utc);
            await SeedResolvedCasoWithCitaAsync(db, tecId, persona.Id, tipoCasoId, creadoUtc, citaUtc, resueltoUtc, CitaTIEstado.Cancelada);

            var ratings = await service.GetRatingsAsync(tecId, 0, AuthBootstrapper.TecnicoSistemasRoleName, null);

            var resumen = ratings.Resumen.Single(r => r.TecnicoUserSystemId == tecId);
            Assert.Equal(60, resumen.TiempoPromedioResolucionMinutos);
            Assert.Equal("1h 0m", resumen.TiempoPromedioResolucionLabel);
        }

        [Fact]
        public async Task GetRatingsAsync_ClampsToZero_WhenResolvedBeforeScheduledAppointmentTime()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, _) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var creadoUtc = new DateTime(2026, 1, 5, 13, 0, 0, DateTimeKind.Utc);
            var resueltoUtc = new DateTime(2026, 1, 5, 14, 0, 0, DateTimeKind.Utc);
            var citaUtc = new DateTime(2026, 1, 5, 15, 0, 0, DateTimeKind.Utc);
            await SeedResolvedCasoWithCitaAsync(db, tecId, persona.Id, tipoCasoId, creadoUtc, citaUtc, resueltoUtc);

            var ratings = await service.GetRatingsAsync(tecId, 0, AuthBootstrapper.TecnicoSistemasRoleName, null);

            var resumen = ratings.Resumen.Single(r => r.TecnicoUserSystemId == tecId);
            Assert.Equal(0, resumen.TiempoPromedioResolucionMinutos);
        }

        [Fact]
        public async Task GetStatsAsync_PieChart_IncludesAverageResolutionTimePerTipo()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoConResueltos = SeedTipoCaso(db, "Formateo de equipo");
            var tipoSinResueltos = SeedTipoCaso(db, "Soporte excel");
            var service = CreateService(db);

            // 2026-01-05 es lunes; 14:00 UTC = 9:00am hora de Bogotá (UTC-5), dentro del horario
            // hábil y antes del almuerzo (12:30-13:30), así los minutos hábiles coinciden con los
            // minutos de reloj para este caso puntual.
            var baseFecha = new DateTime(2026, 1, 5, 14, 0, 0, DateTimeKind.Utc);
            await SeedResolvedCasoAsync(db, tecId, persona.Id, tipoConResueltos, baseFecha, baseFecha.AddMinutes(30));
            await SeedResolvedCasoAsync(db, tecId, persona.Id, tipoConResueltos, baseFecha, baseFecha.AddMinutes(90));
            await CreateCasoOnDateAsync(db, service, tecId, tecPersona.Id, persona.Id, tipoSinResueltos, DateOnly.FromDateTime(baseFecha));

            var stats = await service.GetStatsAsync(tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName, null, CasoTIGranularidad.DiaSemana, null, null);

            var indexConResueltos = stats.PieChart.Labels.IndexOf("Formateo de equipo");
            var indexSinResueltos = stats.PieChart.Labels.IndexOf("Soporte excel");
            Assert.Equal("1h 0m", stats.PieAvgResolutionLabels[indexConResueltos]);
            Assert.Equal("-", stats.PieAvgResolutionLabels[indexSinResueltos]);
        }

        [Fact]
        public async Task GetStatsAsync_PieChart_AverageResolutionTime_UsesBusinessHoursNotWallClock()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            // Abierto viernes 2026-01-02 18:00 hora de Bogotá (23:00 UTC, fuera de horario) y
            // resuelto el lunes 2026-01-05 09:00 hora de Bogotá (14:00 UTC). En reloj de pared
            // serían ~63 horas, pero en horas hábiles son solo 60 minutos (8:00-9:00 del lunes) —
            // exactamente lo que valida que GetStatsAsync ya no usa resta de reloj.
            var creadoUtc = new DateTime(2026, 1, 2, 23, 0, 0, DateTimeKind.Utc);
            var resueltoUtc = new DateTime(2026, 1, 5, 14, 0, 0, DateTimeKind.Utc);
            await SeedResolvedCasoAsync(db, tecId, persona.Id, tipoCasoId, creadoUtc, resueltoUtc);

            var stats = await service.GetStatsAsync(tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName, null, CasoTIGranularidad.DiaSemana, null, null);

            var tipoNombre = (await db.TiposCaso.SingleAsync(t => t.Id == tipoCasoId)).Nombre;
            var index = stats.PieChart.Labels.IndexOf(tipoNombre);
            Assert.Equal("1h 0m", stats.PieAvgResolutionLabels[index]);
        }

        [Fact]
        public async Task GetRatingsAsync_ComputesAverageResolutionTimePerTecnico()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, _) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var (tec2Id, _) = SeedTecnico(db, "tec2", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            // 2026-01-05 es lunes; 14:00 UTC = 9:00am hora de Bogotá, dentro del horario hábil y
            // antes del almuerzo, así los minutos hábiles coinciden con los minutos de reloj.
            var baseFecha = new DateTime(2026, 1, 5, 14, 0, 0, DateTimeKind.Utc);
            await SeedResolvedCasoAsync(db, tec1Id, persona.Id, tipoCasoId, baseFecha, baseFecha.AddMinutes(10));
            await SeedResolvedCasoAsync(db, tec2Id, persona.Id, tipoCasoId, baseFecha, baseFecha.AddMinutes(120));

            var ratings = await service.GetRatingsAsync(tec1Id, 0, AuthBootstrapper.TecnicoSistemasRoleName, null);

            var tec1Resumen = ratings.Resumen.Single(r => r.TecnicoUserSystemId == tec1Id);
            var tec2Resumen = ratings.Resumen.Single(r => r.TecnicoUserSystemId == tec2Id);
            Assert.Equal(10, tec1Resumen.TiempoPromedioResolucionMinutos);
            Assert.Equal("10 min", tec1Resumen.TiempoPromedioResolucionLabel);
            Assert.Equal(120, tec2Resumen.TiempoPromedioResolucionMinutos);
            Assert.Equal("2h 0m", tec2Resumen.TiempoPromedioResolucionLabel);
        }

        [Fact]
        public async Task GetRatingsAsync_AverageResolutionTime_UsesBusinessHoursNotWallClock()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, _) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            // Mismo caso frontera viernes-noche -> lunes-mañana que en GetStatsAsync: en horas
            // hábiles son 60 minutos, no las ~63 horas de reloj.
            var creadoUtc = new DateTime(2026, 1, 2, 23, 0, 0, DateTimeKind.Utc);
            var resueltoUtc = new DateTime(2026, 1, 5, 14, 0, 0, DateTimeKind.Utc);
            await SeedResolvedCasoAsync(db, tecId, persona.Id, tipoCasoId, creadoUtc, resueltoUtc);

            var ratings = await service.GetRatingsAsync(tecId, 0, AuthBootstrapper.TecnicoSistemasRoleName, null);

            var resumen = ratings.Resumen.Single(r => r.TecnicoUserSystemId == tecId);
            Assert.Equal(60, resumen.TiempoPromedioResolucionMinutos);
            Assert.Equal("1h 0m", resumen.TiempoPromedioResolucionLabel);
        }

        [Fact]
        public async Task GetRatingsAsync_BuildsStackedChartOfResueltosPorTipoYTecnico()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, _) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var (tec2Id, _) = SeedTecnico(db, "tec2", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoZoom = SeedTipoCaso(db, "Creación sala zoom");
            var service = CreateService(db);

            var baseFecha = new DateTime(2026, 1, 5, 9, 0, 0, DateTimeKind.Utc);
            for (var i = 0; i < 10; i++)
            {
                await SeedResolvedCasoAsync(db, tec1Id, persona.Id, tipoZoom, baseFecha, baseFecha.AddMinutes(5));
            }
            for (var i = 0; i < 28; i++)
            {
                await SeedResolvedCasoAsync(db, tec2Id, persona.Id, tipoZoom, baseFecha, baseFecha.AddMinutes(5));
            }

            var ratings = await service.GetRatingsAsync(tec1Id, 0, AuthBootstrapper.TecnicoSistemasRoleName, null);

            var tipoIndex = ratings.ResueltosPorTipoYTecnico.Labels.IndexOf("Creación sala zoom");
            Assert.True(tipoIndex >= 0);
            var tec1Serie = ratings.ResueltosPorTipoYTecnico.Series.Single(s => s.Label.StartsWith("tec1"));
            var tec2Serie = ratings.ResueltosPorTipoYTecnico.Series.Single(s => s.Label.StartsWith("tec2"));
            Assert.Equal(10, tec1Serie.Values[tipoIndex]);
            Assert.Equal(28, tec2Serie.Values[tipoIndex]);
        }

        private static async Task ResolveAndRateAsync(MyDbContext db, CasoTIService service, int casoId, int tecnicoId, int rating, string? comment)
        {
            await service.ResolveAsync(casoId, "Resuelto", tecnicoId, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}");
            var token = (await db.CasosTI.SingleAsync(c => c.Id == casoId)).RatingToken!.Value;
            await service.SubmitRatingAsync(token, rating, comment);
        }

        [Fact]
        public async Task GetRatingsAsync_ExcludesUnratedResolvedCasesFromAverage()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var ratedId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await ResolveAndRateAsync(db, service, ratedId, tecId, 4, "Bien");

            var unratedId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await service.ResolveAsync(unratedId, "Resuelto sin calificar", tecId, AuthBootstrapper.TecnicoSistemasRoleName, token => $"https://x/{token}");

            var result = await service.GetRatingsAsync(tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName, null);

            var resumen = result.Resumen.Single();
            Assert.Equal(4, resumen.Promedio);
            Assert.Equal(1, resumen.CantidadCalificados);
        }

        [Fact]
        public async Task GetRatingsAsync_ComputesAverageAcrossMultipleRatings()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var caso1 = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await ResolveAndRateAsync(db, service, caso1, tecId, 4, null);
            var caso2 = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await ResolveAndRateAsync(db, service, caso2, tecId, 2, null);

            var result = await service.GetRatingsAsync(tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName, null);

            Assert.Equal(3, result.Resumen.Single().Promedio);
        }

        [Fact]
        public async Task GetRatingsAsync_Tecnico_SeesAllTecnicosRatings()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var (tec2Id, tec2Persona) = SeedTecnico(db, "tec2", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var caso1 = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await ResolveAndRateAsync(db, service, caso1, tec1Id, 5, null);
            var caso2 = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec2Id, tec2Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await ResolveAndRateAsync(db, service, caso2, tec2Id, 1, null);

            var result = await service.GetRatingsAsync(tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName, null);

            Assert.Equal(2, result.Resumen.Count);
        }

        [Fact]
        public async Task GetRatingsAsync_Admin_AllOrFilteredByTecnico()
        {
            using var db = TestHelpers.CreateDbContext();
            var (adminId, adminPersona) = SeedTecnico(db, "admin1", AuthBootstrapper.AdministradorRoleName);
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var (tec2Id, tec2Persona) = SeedTecnico(db, "tec2", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var caso1 = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await ResolveAndRateAsync(db, service, caso1, tec1Id, 5, null);
            var caso2 = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tec2Id, tec2Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            await ResolveAndRateAsync(db, service, caso2, tec2Id, 1, null);

            var all = await service.GetRatingsAsync(adminId, adminPersona.Id, AuthBootstrapper.AdministradorRoleName, null);
            Assert.Equal(2, all.Resumen.Count);

            var filtered = await service.GetRatingsAsync(adminId, adminPersona.Id, AuthBootstrapper.AdministradorRoleName, tec1Id);
            Assert.Single(filtered.Resumen);
            Assert.Equal(5, filtered.Resumen.Single().Promedio);
        }

        [Fact]
        public async Task GetRatingsAsync_Auditor_NeverSeesAbiertoCaseEvenIfDirectlySeededWithRating()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var (auditorId, auditorPersona) = SeedTecnico(db, "auditor1", AuthBootstrapper.AuditorRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            // Sembrado directo en la BD: un caso Abierto con RatingValue, algo que el flujo
            // normal nunca produce (el token solo se genera al resolver), para probar que el
            // guard Estado==Resuelto es una defensa real y no una coincidencia del flujo normal.
            db.CasosTI.Add(new CasoTI
            {
                Fecha = DateOnly.FromDateTime(DateTime.Now),
                TecnicoUserSystemId = tec1Id,
                PersonaUserId = persona.Id,
                TipoCasoId = tipoCasoId,
                Estado = CasoTIEstado.Abierto,
                RatingValue = 5,
                CreatedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();

            var result = await service.GetRatingsAsync(auditorId, auditorPersona.Id, AuthBootstrapper.AuditorRoleName, null);

            Assert.Empty(result.Resumen);
            Assert.Empty(result.Comentarios);
        }

        [Fact]
        public async Task CreateAsync_NotifiesAllActiveTecnicos()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tec1Id, tec1Persona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var (tec2Id, tec2Persona) = SeedTecnico(db, "tec2", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, "Formateo de equipo");
            var emailService = new RecordingEmailService();
            var service = CreateService(db, emailService);

            var casoId = await service.CreateAsync(
                NewVm(persona.Id, tipoCasoId, asunto: "No enciende el equipo"),
                tec1Id, tec1Persona.Id, AuthBootstrapper.TecnicoSistemasRoleName,
                id => $"https://assetops.local/CasoTI/Details/{id}");

            // 2 técnicos activos + la confirmación de creación al dueño del caso.
            Assert.Equal(3, emailService.Sent.Count);
            Assert.Contains(emailService.Sent, s => s.ToEmail == "tec1@empresa.local");
            Assert.Contains(emailService.Sent, s => s.ToEmail == "tec2@empresa.local");
            Assert.Contains(emailService.Sent, s => s.ToEmail == persona.Email);
            Assert.All(emailService.Sent, s => Assert.Contains("No enciende el equipo", s.BodyHtml));
            Assert.All(emailService.Sent, s => Assert.Contains("Formateo de equipo", s.BodyHtml));
            Assert.All(emailService.Sent, s => Assert.Contains($"https://assetops.local/CasoTI/Details/{casoId}", s.BodyHtml));
        }

        [Fact]
        public async Task CreateAsync_DoesNotNotifyInactiveOrNonTecnicoAccounts()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecActivoId, tecActivoPersona) = SeedTecnico(db, "tecactivo", AuthBootstrapper.TecnicoSistemasRoleName);
            var (adminId, _) = SeedTecnico(db, "admin1", AuthBootstrapper.AdministradorRoleName);
            var (auditorId, _) = SeedTecnico(db, "auditor1", AuthBootstrapper.AuditorRoleName);
            var (tecInactivoId, tecInactivoPersona) = SeedTecnico(db, "tecinactivo", AuthBootstrapper.TecnicoSistemasRoleName);
            tecInactivoPersona.Activo = false;
            await db.SaveChangesAsync();

            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var emailService = new RecordingEmailService();
            var service = CreateService(db, emailService);

            await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecActivoId, tecActivoPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            // El técnico activo + la confirmación de creación al dueño del caso; nada para
            // admin/auditor/técnico inactivo.
            Assert.Equal(2, emailService.Sent.Count);
            Assert.Contains(emailService.Sent, s => s.ToEmail == "tecactivo@empresa.local");
            Assert.Contains(emailService.Sent, s => s.ToEmail == persona.Email);
        }

        [Fact]
        public async Task CreateAsync_SucceedsEvenWhenNotificationEmailFails()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var emailService = new RecordingEmailService { ThrowOnSend = true };
            var service = CreateService(db, emailService);

            var casoId = await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            Assert.True(casoId > 0);
            Assert.True(db.CasosTI.Any(c => c.Id == casoId));
            Assert.Empty(emailService.Sent);
        }

        [Fact]
        public async Task CreateAsync_WithoutBuildCaseUrl_SendsNotificationWithoutLink()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var emailService = new RecordingEmailService();
            var service = CreateService(db, emailService);

            await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            Assert.Equal(2, emailService.Sent.Count);
            Assert.All(emailService.Sent, s => Assert.DoesNotContain("href", s.BodyHtml));
        }

        [Fact]
        public async Task CreateAsync_NotifiesColaboradorOwner_WithConfirmation()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, "Formateo de equipo");
            var emailService = new RecordingEmailService();
            var service = CreateService(db, emailService);

            var casoId = await service.CreateAsync(
                NewVm(persona.Id, tipoCasoId, asunto: "No enciende el equipo"),
                tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName,
                id => $"https://assetops.local/CasoTI/Details/{id}");

            var confirmacion = Assert.Single(emailService.Sent, s => s.ToEmail == persona.Email);
            Assert.Equal("Registramos tu caso de soporte TI", confirmacion.Subject);
            Assert.Contains("No enciende el equipo", confirmacion.BodyHtml);
            Assert.Contains("Formateo de equipo", confirmacion.BodyHtml);
            Assert.Contains($"https://assetops.local/CasoTI/Details/{casoId}", confirmacion.BodyHtml);
        }

        [Fact]
        public async Task CreateAsync_NotifiesColaboradorOwner_EvenWhenCreatedByColaboradorItself()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var emailService = new RecordingEmailService();
            var service = CreateService(db, emailService);

            await service.CreateAsync(NewVm(persona.Id, tipoCasoId), 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var confirmacion = Assert.Single(emailService.Sent, s => s.ToEmail == persona.Email);
            Assert.Equal("Registramos tu caso de soporte TI", confirmacion.Subject);
        }

        [Fact]
        public async Task CreateAsync_SkipsColaboradorNotification_WhenPersonaHasNoEmail()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = new Users { Name = "SinCorreo", LastName = "Apellido", Email = "", EmailTeams = "" };
            db.Users.Add(persona);
            await db.SaveChangesAsync();
            var tipoCasoId = SeedTipoCaso(db);
            var emailService = new RecordingEmailService();
            var service = CreateService(db, emailService);

            await service.CreateAsync(NewVm(persona.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            // Solo el aviso al técnico — la confirmación al dueño se omite sin error por falta
            // de correo, sin bloquear la creación.
            var sent = Assert.Single(emailService.Sent);
            Assert.Equal("tec1@empresa.local", sent.ToEmail);
        }

        [Fact]
        public async Task CreateAsync_WithCitaFechaHora_CreatesCasoAndCitaAtomically()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            // Deliberadamente sin RequiereAgendarCita: el toggle opcional funciona para
            // cualquier tipo de caso, independiente del catálogo.
            var tipoCasoId = SeedTipoCaso(db);
            var emailService = new RecordingEmailService();
            var service = CreateService(db, emailService);
            var slot = PickFutureSlot();

            var vm = NewVm(persona.Id, tipoCasoId);
            vm.CitaFechaHora = slot;

            var casoId = await service.CreateAsync(vm, tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            Assert.True(db.CasosTI.Any(c => c.Id == casoId));
            var cita = await db.CitasTI.SingleAsync(c => c.CasoTIId == casoId);
            Assert.Equal(slot, cita.FechaHora);
            Assert.Equal(CitaTIEstado.Programada, cita.Estado);
            Assert.Contains(emailService.Sent, s => s.ToEmail == persona.Email && s.Subject == "Cita de soporte TI confirmada");
        }

        [Fact]
        public async Task CreateAsync_WithCitaFechaHora_SlotAlreadyTaken_ThrowsAndDoesNotCreateCase()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var personaExistente = SeedPersonaAtendida(db, "PersonaExistente");
            var personaNueva = SeedPersonaAtendida(db, "PersonaNueva");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);
            var slot = PickFutureSlot();

            // Otro caso ya reservó ese slot.
            var otroCasoId = await service.CreateAsync(NewVm(personaExistente.Id, tipoCasoId), tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);
            var citaTIService = new CitaTIService(db, new RecordingEmailService(), NullLogger<CitaTIService>.Instance);
            await citaTIService.ScheduleWithinTransactionAsync(otroCasoId, slot, tecId);

            var vm = NewVm(personaNueva.Id, tipoCasoId);
            vm.CitaFechaHora = slot;

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(vm, tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName));

            // No debe quedar una segunda cita para ese slot. Nota: contra SQL Server real, la
            // transacción Serializable también revierte el CasoTI recién insertado (ver
            // comentario en CasoTIService.CreateAsync); el proveedor InMemory usado en estos
            // tests no soporta rollback real de un SaveChangesAsync ya ejecutado antes del throw,
            // así que aquí solo se verifica lo que SÍ es observable bajo InMemory.
            Assert.Single(db.CitasTI.Where(c => c.FechaHora == slot && c.Estado == CitaTIEstado.Programada));
        }

        [Fact]
        public async Task CreateAsync_WithCitaFechaHora_PastSlot_ThrowsAndDoesNotCreateCase()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var vm = NewVm(persona.Id, tipoCasoId);
            vm.CitaFechaHora = DateTime.Now.AddDays(-1);

            var casosAntes = db.CasosTI.Count();
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(vm, tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName));

            Assert.Equal(casosAntes, db.CasosTI.Count());
        }

        [Fact]
        public async Task CreateAsync_WithCitaFechaHora_MisalignedSlot_ThrowsAndDoesNotCreateCase()
        {
            using var db = TestHelpers.CreateDbContext();
            var (tecId, tecPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db);
            var service = CreateService(db);

            var vm = NewVm(persona.Id, tipoCasoId);
            vm.CitaFechaHora = PickFutureSlot().AddMinutes(15);

            var casosAntes = db.CasosTI.Count();
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(vm, tecId, tecPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName));

            Assert.Equal(casosAntes, db.CasosTI.Count());
        }
    }
}
