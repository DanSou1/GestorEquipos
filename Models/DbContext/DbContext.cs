using Microsoft.EntityFrameworkCore;
using GestorEquipos.Models; 

namespace Gestor_Equipos.Data;

public class MyDbContext : DbContext
{
    public MyDbContext(DbContextOptions<MyDbContext> options) : base(options)
    {
    }

    public DbSet<Desktop> Desktops { get; set; }
    public DbSet<DesktopType> DesktopTypes { get; set; }
    public DbSet<Users> Users { get; set; }
    public DbSet<UserSystem> UserSystems { get; set; }
    public DbSet<Area> Areas { get; set; }
    public DbSet<Regional> Regionals { get; set; }
    public DbSet<Rol> Rols { get; set; }
    public DbSet<OSVersion> OSVersions { get; set; }
    public DbSet<Ram> Rams { get; set; }
    public DbSet<Remote> Remotes { get; set; }
    public DbSet<Maintenance> Maintenances { get; set; }
    public DbSet<MaintenanceType> MaintenanceTypes { get; set; }
    public DbSet<MaintenanceChecklist> MaintenanceChecklists { get; set; }
    public DbSet<MaintenanceEquipmentSnapshotItem> MaintenanceEquipmentSnapshotItems { get; set; }
    public DbSet<Asignation> Asignations { get; set; }
    public DbSet<PeripheralType> PeripheralTypes { get; set; }
    public DbSet<Peripheral> Peripherals { get; set; }
    public DbSet<PeripheralAssignment> PeripheralAssignments { get; set; }
    public DbSet<PeripheralMaintenance> PeripheralMaintenances { get; set; }
    public DbSet<License> Licenses { get; set; }
    public DbSet<SpecChangeLog> SpecChangeLogs { get; set; }
    public DbSet<AuditLogEntry> AuditLogEntries { get; set; }
    public DbSet<Cargo> Cargos { get; set; }
    public DbSet<CargoAssignment> CargoAssignments { get; set; }
    public DbSet<MaintenanceCampaignItem> MaintenanceCampaignItems { get; set; }
    public DbSet<TipoCaso> TiposCaso { get; set; }
    public DbSet<CasoTI> CasosTI { get; set; }
    public DbSet<UserSavedSignature> UserSavedSignatures { get; set; }
    public DbSet<CitaTI> CitasTI { get; set; }
    public DbSet<CasoTIUpdate> CasoTIUpdates { get; set; }
    public DbSet<HardwareCaptureSession> HardwareCaptureSessions { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure table names
        modelBuilder.Entity<Desktop>().ToTable("Desktop");
        modelBuilder.Entity<DesktopType>().ToTable("DesktopType");
        modelBuilder.Entity<Users>().ToTable("Users");
        modelBuilder.Entity<UserSystem>().ToTable("UserSystem");
        modelBuilder.Entity<Area>().ToTable("Area");
        modelBuilder.Entity<Regional>().ToTable("Regional");
        modelBuilder.Entity<Rol>().ToTable("Rol");
        modelBuilder.Entity<OSVersion>().ToTable("OSVersion");
        modelBuilder.Entity<Ram>().ToTable("Ram");
        modelBuilder.Entity<Remote>().ToTable("Remote", t => t.HasCheckConstraint(
            "CK_Remote_ConnectionTypeFields",
            "(ConnectionType = 0 AND AppDescription IS NOT NULL) OR " +
            "(ConnectionType = 1 AND IPAddress IS NOT NULL AND Port IS NOT NULL AND Username IS NOT NULL AND Password IS NOT NULL)"));
        modelBuilder.Entity<Maintenance>().ToTable("Maintenance");
        modelBuilder.Entity<MaintenanceType>().ToTable("MaintenanceType");
        modelBuilder.Entity<Asignation>().ToTable("Asignation");
        modelBuilder.Entity<PeripheralType>().ToTable("PeripheralType");
        modelBuilder.Entity<Peripheral>().ToTable("Peripheral");
        modelBuilder.Entity<PeripheralAssignment>().ToTable("PeripheralAssignment");
        modelBuilder.Entity<PeripheralMaintenance>().ToTable("PeripheralMaintenance");
        modelBuilder.Entity<MaintenanceChecklist>().ToTable("MaintenanceChecklist");
        modelBuilder.Entity<MaintenanceEquipmentSnapshotItem>().ToTable("MaintenanceEquipmentSnapshotItem");
        modelBuilder.Entity<License>().ToTable("License");
        modelBuilder.Entity<SpecChangeLog>().ToTable("SpecChangeLog");
        modelBuilder.Entity<AuditLogEntry>().ToTable("AuditLogEntry");
        modelBuilder.Entity<Cargo>().ToTable("Cargo");
        modelBuilder.Entity<CargoAssignment>().ToTable("CargoAssignment");
        modelBuilder.Entity<MaintenanceCampaignItem>().ToTable("MaintenanceCampaignItem");
        modelBuilder.Entity<TipoCaso>().ToTable("TipoCaso");
        modelBuilder.Entity<CasoTI>().ToTable("CasoTI");
        modelBuilder.Entity<UserSavedSignature>().ToTable("UserSavedSignature");
        modelBuilder.Entity<CitaTI>().ToTable("CitaTI");
        modelBuilder.Entity<CasoTIUpdate>().ToTable("CasoTIUpdate");
        modelBuilder.Entity<HardwareCaptureSession>().ToTable("HardwareCaptureSession");

        modelBuilder.Entity<Users>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.Entity<UserSystem>()
            .HasIndex(us => us.Username)
            .IsUnique();

        modelBuilder.Entity<UserSystem>()
            .HasIndex(us => us.UserId)
            .IsUnique();

        modelBuilder.Entity<UserSystem>()
            .Property(us => us.SecurityStamp)
            .HasDefaultValueSql("NEWID()");

        modelBuilder.Entity<UserSystem>()
            .Property(us => us.MustChangePassword)
            .HasDefaultValue(true);

        modelBuilder.Entity<Rol>()
            .HasIndex(r => r.Name)
            .IsUnique();

        modelBuilder.Entity<PeripheralType>()
            .HasIndex(pt => pt.Name)
            .IsUnique();

        modelBuilder.Entity<DesktopType>()
            .HasIndex(dt => new { dt.Brand, dt.Model })
            .IsUnique();

        modelBuilder.Entity<MaintenanceType>()
            .HasIndex(mt => mt.Type)
            .IsUnique();

        modelBuilder.Entity<TipoCaso>()
            .HasIndex(t => t.Nombre)
            .IsUnique();

        modelBuilder.Entity<TipoCaso>()
            .Property(t => t.RequiereAgendarCita)
            .HasDefaultValue(false);

        modelBuilder.Entity<CasoTI>()
            .HasIndex(c => c.RatingToken)
            .IsUnique();

        modelBuilder.Entity<HardwareCaptureSession>()
            .HasIndex(h => h.Token)
            .IsUnique();

        modelBuilder.Entity<MaintenanceChecklist>()
            .HasIndex(c => c.MaintenanceId)
            .IsUnique();

        modelBuilder.Entity<Ram>()
            .HasIndex(r => r.Especification)
            .IsUnique();

        // LOG-06: two Create requests with the same serial used to both succeed — nothing
        // enforced uniqueness for a physical asset's identifying serial.
        modelBuilder.Entity<Desktop>()
            .HasIndex(d => d.SerialNumber)
            .IsUnique();

        modelBuilder.Entity<Desktop>()
            .Property(d => d.Estado)
            .HasDefaultValue(true);

        // Evita duplicar un ítem de campaña para el mismo equipo en el mismo período —
        // ver MaintenanceCampaignService.SyncOpenPeriodsAsync.
        modelBuilder.Entity<MaintenanceCampaignItem>()
            .HasIndex(c => new { c.DesktopId, c.PeriodYear, c.PeriodMonth })
            .IsUnique();

        modelBuilder.Entity<Users>()
            .Property(u => u.Activo)
            .HasDefaultValue(true);

        modelBuilder.Entity<Peripheral>()
            .Property(p => p.Estado)
            .HasDefaultValue(true);

        // Configure relationships
        modelBuilder.Entity<Users>()
            .HasOne(u => u.Area)
            .WithMany()
            .HasForeignKey(u => u.AreaId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Users>()
            .HasOne(u => u.Regional)
            .WithMany()
            .HasForeignKey(u => u.RegionalId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<UserSystem>()
            .HasOne(us => us.Rol)
            .WithMany()
            .HasForeignKey(us => us.RolId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<UserSystem>()
            .HasOne(us => us.User)
            .WithMany(u => u.UserSystems)
            .HasForeignKey(us => us.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Desktop>()
            .HasOne(d => d.DesktopType)
            .WithMany(dt => dt.Desktops)
            .HasForeignKey(d => d.DesktopTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Desktop>()
            .HasOne(d => d.OSVersion)
            .WithMany()
            .HasForeignKey(d => d.OSVersionId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Desktop>()
            .HasOne(d => d.Ram)
            .WithMany()
            .HasForeignKey(d => d.RamId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Desktop>()
            .HasOne(d => d.Remote)
            .WithMany()
            .HasForeignKey(d => d.RemoteId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<Asignation>()
            .HasOne(a => a.Desktop)
            .WithMany(d => d.Asignations)
            .HasForeignKey(a => a.DesktopId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Asignation>()
            .HasOne(a => a.User)
            .WithMany(u => u.Asignations)
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Maintenance>()
            .HasOne(m => m.Desktop)
            .WithMany(d => d.Maintenances)
            .HasForeignKey(m => m.DesktopId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<MaintenanceChecklist>()
            .HasOne(c => c.Maintenance)
            .WithOne(m => m.Checklist)
            .HasForeignKey<MaintenanceChecklist>(c => c.MaintenanceId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<MaintenanceEquipmentSnapshotItem>()
            .HasOne(s => s.Maintenance)
            .WithMany(m => m.EquipmentSnapshot)
            .HasForeignKey(s => s.MaintenanceId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Peripheral>()
            .HasOne(p => p.Desktop)
            .WithMany(d => d.Peripherals)
            .HasForeignKey(p => p.DesktopId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<Peripheral>()
            .HasOne(p => p.PeripheralType)
            .WithMany(pt => pt.Peripherals)
            .HasForeignKey(p => p.PeripheralTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<PeripheralMaintenance>()
            .HasOne(m => m.Peripheral)
            .WithMany(p => p.Maintenances)
            .HasForeignKey(m => m.PeripheralId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<PeripheralMaintenance>()
            .HasOne(m => m.MaintenanceType)
            .WithMany(mt => mt.PeripheralMaintenances)
            .HasForeignKey(m => m.MaintenanceTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<PeripheralAssignment>()
            .HasOne(a => a.Peripheral)
            .WithMany(p => p.Assignments)
            .HasForeignKey(a => a.PeripheralId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<PeripheralAssignment>()
            .HasOne(a => a.User)
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<License>()
            .HasOne(l => l.Desktop)
            .WithMany(d => d.Licenses)
            .HasForeignKey(l => l.DesktopId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<SpecChangeLog>()
            .HasOne(s => s.Desktop)
            .WithMany(d => d.SpecChangeLogs)
            .HasForeignKey(s => s.DesktopId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<SpecChangeLog>()
            .HasOne(s => s.ChangedByUserSystem)
            .WithMany()
            .HasForeignKey(s => s.ChangedByUserSystemId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<CargoAssignment>()
            .HasOne(a => a.User)
            .WithMany(u => u.CargoAssignments)
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<CargoAssignment>()
            .HasOne(a => a.Cargo)
            .WithMany(c => c.Assignments)
            .HasForeignKey(a => a.CargoId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict (no Cascade): es un registro de auditoría/seguimiento, no debe
        // desaparecer en silencio si el Desktop se borra — ver DesktopService.DeleteAsync.
        modelBuilder.Entity<MaintenanceCampaignItem>()
            .HasOne(c => c.Desktop)
            .WithMany()
            .HasForeignKey(c => c.DesktopId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<MaintenanceCampaignItem>()
            .HasOne(c => c.Maintenance)
            .WithMany()
            .HasForeignKey(c => c.MaintenanceId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<MaintenanceCampaignItem>()
            .HasOne(c => c.SignerUserSystem)
            .WithMany()
            .HasForeignKey(c => c.SignerUserSystemId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict (no Cascade): es quien recibió el link de firma, no debe desaparecer en
        // silencio si la persona se borra (en la práctica Users nunca se borra, solo se
        // desactiva — ver UserAdminService.DeactivateAsync).
        modelBuilder.Entity<MaintenanceCampaignItem>()
            .HasOne(c => c.AssignedSigner)
            .WithMany()
            .HasForeignKey(c => c.AssignedSignerUsersId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<UserSavedSignature>()
            .HasIndex(s => s.UserId)
            .IsUnique();

        modelBuilder.Entity<UserSavedSignature>()
            .HasOne(s => s.User)
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<CasoTI>()
            .HasOne(c => c.Tecnico)
            .WithMany()
            .HasForeignKey(c => c.TecnicoUserSystemId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<CasoTI>()
            .HasOne(c => c.Persona)
            .WithMany()
            .HasForeignKey(c => c.PersonaUserId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<CasoTI>()
            .HasOne(c => c.TipoCaso)
            .WithMany(t => t.Casos)
            .HasForeignKey(c => c.TipoCasoId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<CasoTIUpdate>()
            .HasOne(u => u.CasoTI)
            .WithMany()
            .HasForeignKey(u => u.CasoTIId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<CasoTIUpdate>()
            .HasOne(u => u.AuthorUserSystem)
            .WithMany()
            .HasForeignKey(u => u.AuthorUserSystemId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<CasoTIUpdate>()
            .HasIndex(u => u.CasoTIId);

        // Índice único filtrado: solo bloquea duplicados mientras Estado = Programada (0) —
        // cancelar libera el slot sin borrar la fila, mismo mecanismo que RatingToken único en
        // CasoTI. Defensa de última línea contra la condición de carrera; la primaria es el
        // AnyAsync dentro de la transacción Serializable en CitaTIService.ScheduleAsync.
        modelBuilder.Entity<CitaTI>()
            .HasIndex(c => c.FechaHora)
            .IsUnique()
            .HasFilter("[Estado] = 0");

        modelBuilder.Entity<CitaTI>()
            .HasOne(c => c.CasoTI)
            .WithMany()
            .HasForeignKey(c => c.CasoTIId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<CitaTI>()
            .HasOne(c => c.CreatedByUserSystem)
            .WithMany()
            .HasForeignKey(c => c.CreatedByUserSystemId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<HardwareCaptureSession>()
            .HasOne(h => h.GeneratedByUserSystem)
            .WithMany()
            .HasForeignKey(h => h.GeneratedByUserSystemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
