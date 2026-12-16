using BookIt.API.Models;
using Microsoft.EntityFrameworkCore;

namespace BookIt.API.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users { get; set; }
    public DbSet<Service> Services { get; set; }
    public DbSet<EventCategory> EventCategories { get; set; }
    public DbSet<ServiceEventCategory> ServiceEventCategories { get; set; }
    public DbSet<Tag> Tags { get; set; }
    public DbSet<ServiceTag> ServiceTags { get; set; }
    public DbSet<Departamento> Departamentos { get; set; }
    public DbSet<Barrio> Barrios { get; set; }
    public DbSet<Direccion> Direcciones { get; set; }
    public DbSet<Reserva> Reservas { get; set; }
    public DbSet<Visita> Visitas { get; set; }
    public DbSet<Pago> Pagos { get; set; }
    public DbSet<SalonService> SalonServices { get; set; }
    public DbSet<Resena> Resenas { get; set; }
    public DbSet<Propuesta> Propuestas { get; set; }
    public DbSet<PropuestaItem> PropuestaItems { get; set; }
    public DbSet<PropuestaColaborador> PropuestaColaboradores { get; set; }
    public DbSet<Invitacion> Invitaciones { get; set; }
    public DbSet<InvitacionApertura> InvitacionAperturas { get; set; }
    public DbSet<InvitacionRespuesta> InvitacionRespuestas { get; set; }
    public DbSet<InvitacionPersona> InvitacionPersonas { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(u => u.Id);
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.Nombre).IsRequired().HasMaxLength(100);
            entity.Property(u => u.Telefono).IsRequired().HasMaxLength(20);
            entity.Property(u => u.Email).IsRequired().HasMaxLength(200);
            entity.Property(u => u.ProfileImageUrl).HasMaxLength(400);
            entity.Property(u => u.PasswordHash).IsRequired();
            entity.Property(u => u.Rol).IsRequired().HasMaxLength(50);
        });

        modelBuilder.Entity<Service>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.HasIndex(s => s.VendorId);
            entity.Property(s => s.Nombre).IsRequired().HasMaxLength(150);
            entity.Property(s => s.Descripcion).IsRequired().HasMaxLength(1000);
            entity.Property(s => s.Ubicacion).IsRequired().HasMaxLength(255);
            entity.Property(s => s.TipoServicio).IsRequired().HasMaxLength(50);
            entity.Property(s => s.PrecioMinimo).HasPrecision(10, 2);
            entity.Property(s => s.PrecioMaximo).HasPrecision(10, 2);
            entity.Property(s => s.ImageUrlsJson).HasColumnType("text");

            // Foreign key relationship
            entity.HasOne(s => s.Vendor)
                .WithMany()
                .HasForeignKey(s => s.VendorId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(s => s.DireccionCompleta)
                .WithMany(d => d.Services)
                .HasForeignKey(s => s.DireccionId)
                .OnDelete(DeleteBehavior.Restrict);

        });

        modelBuilder.Entity<Departamento>(entity =>
        {
            entity.HasKey(d => d.Id);
            entity.Property(d => d.Nombre).IsRequired().HasMaxLength(100);
            entity.HasIndex(d => d.Nombre).IsUnique();
        });

        modelBuilder.Entity<Barrio>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.Property(b => b.Nombre).IsRequired().HasMaxLength(120);
            entity.HasIndex(b => new { b.DepartamentoId, b.Nombre }).IsUnique();

            entity.HasOne(b => b.Departamento)
                .WithMany(d => d.Barrios)
                .HasForeignKey(b => b.DepartamentoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Direccion>(entity =>
        {
            entity.HasKey(d => d.Id);
            entity.Property(d => d.Calle).IsRequired().HasMaxLength(200);

            entity.HasOne(d => d.Departamento)
                .WithMany()
                .HasForeignKey(d => d.DepartamentoId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(d => d.Barrio)
                .WithMany(b => b.Direcciones)
                .HasForeignKey(d => d.BarrioId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Reserva>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Confirmada).HasDefaultValue(false);
            entity.Property(r => r.FechaReservaCliente).IsRequired();
            entity.Property(r => r.MontoAcordado).HasPrecision(10, 2);
            entity.Property(r => r.HorasReservadas).HasPrecision(5, 2);

            entity.HasOne(r => r.Service)
                .WithMany(s => s.Reservas)
                .HasForeignKey(r => r.ServiceId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(r => r.User)
                .WithMany(u => u.Reservas)
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Visita>(entity =>
        {
            entity.HasKey(v => v.Id);
            entity.Property(v => v.Estado).IsRequired().HasMaxLength(30);
            entity.Property(v => v.Mensaje).HasMaxLength(500);
            entity.Property(v => v.FechaHoraSolicitada).IsRequired();
            entity.Property(v => v.FechaCreacion).IsRequired();

            entity.HasOne(v => v.Service)
                .WithMany(s => s.Visitas)
                .HasForeignKey(v => v.ServiceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(v => v.User)
                .WithMany(u => u.Visitas)
                .HasForeignKey(v => v.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(v => new { v.ServiceId, v.FechaHoraSolicitada });
            entity.HasIndex(v => new { v.ServiceId, v.FechaHoraSolicitada, v.Estado });
        });

        modelBuilder.Entity<ServiceEventCategory>(entity =>
        {
            entity.HasKey(sc => new { sc.ServiceId, sc.EventCategoryId });

            entity.HasOne(sc => sc.Service)
                .WithMany(s => s.ServiceEventCategories)
                .HasForeignKey(sc => sc.ServiceId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(sc => sc.EventCategory)
                .WithMany(c => c.ServiceEventCategories)
                .HasForeignKey(sc => sc.EventCategoryId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EventCategory>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Nombre).IsRequired().HasMaxLength(50);
            entity.HasIndex(c => c.Nombre).IsUnique();
        });

        modelBuilder.Entity<Tag>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Nombre).IsRequired().HasMaxLength(100);
            entity.HasIndex(t => t.Nombre).IsUnique();
        });

        modelBuilder.Entity<ServiceTag>(entity =>
        {
            entity.HasKey(st => new { st.ServiceId, st.TagId });

            entity.HasOne(st => st.Service)
                .WithMany(s => s.ServiceTags)
                .HasForeignKey(st => st.ServiceId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(st => st.Tag)
                .WithMany(t => t.ServiceTags)
                .HasForeignKey(st => st.TagId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Pago>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.TipoPago).IsRequired().HasMaxLength(20);
            entity.Property(p => p.Importe).HasPrecision(10, 2);
            entity.Property(p => p.FechaPago).IsRequired();
            entity.Property(p => p.FechaCreacion).IsRequired();
            entity.Property(p => p.FechaActualizacion).IsRequired();

            entity.HasOne(p => p.Reserva)
                .WithMany(r => r.Pagos)
                .HasForeignKey(p => p.ReservaId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SalonService>(entity =>
        {
            entity.HasKey(ss => new { ss.SalonId, ss.ServiceId });

            entity.HasOne(ss => ss.Salon)
                .WithMany(s => s.ServiciosAsociados)
                .HasForeignKey(ss => ss.SalonId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(ss => ss.Servicio)
                .WithMany(s => s.SalonesQueLoIncluyen)
                .HasForeignKey(ss => ss.ServiceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Resena>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Comentario).HasMaxLength(2000);
            entity.Property(r => r.MediaUrlsJson).HasColumnType("text");
            entity.Property(r => r.FechaCreacion).IsRequired();
            entity.Property(r => r.FechaActualizacion).IsRequired();

            entity.HasIndex(r => r.ReservaId).IsUnique();
            entity.HasIndex(r => r.ServiceId);

            entity.HasOne(r => r.Reserva)
                .WithOne(res => res.Resena)
                .HasForeignKey<Resena>(r => r.ReservaId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(r => r.Service)
                .WithMany(s => s.Resenas)
                .HasForeignKey(r => r.ServiceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.User)
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Propuesta>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Nombre).IsRequired().HasMaxLength(150);
            entity.Property(p => p.FechaCreacion).IsRequired();
            entity.Property(p => p.ShareToken).HasMaxLength(64);
            entity.HasIndex(p => p.ShareToken).IsUnique();
            entity.Property(p => p.Version).HasDefaultValue(1).IsConcurrencyToken();

            entity.HasOne(p => p.User)
                .WithMany()
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PropuestaItem>(entity =>
        {
            entity.HasKey(i => i.Id);
            entity.Property(i => i.Id).ValueGeneratedNever();
            entity.Property(i => i.PrecioReferencia).HasPrecision(10, 2);
            entity.HasIndex(i => new { i.PropuestaId, i.ServiceId }).IsUnique();
            entity.HasIndex(i => i.PropuestaId)
                .IsUnique()
                .HasFilter("\"EsSalon\"")
                .HasDatabaseName("IX_PropuestaItems_UnSalon");

            entity.HasOne(i => i.Reserva)
                .WithOne()
                .HasForeignKey<PropuestaItem>(i => i.ReservaId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(i => i.Propuesta)
                .WithMany(p => p.Items)
                .HasForeignKey(i => i.PropuestaId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(i => i.Service)
                .WithMany()
                .HasForeignKey(i => i.ServiceId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PropuestaColaborador>(entity =>
        {
            entity.HasKey(c => new { c.PropuestaId, c.UserId });
            entity.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);

            entity.HasOne(c => c.Propuesta)
                .WithMany(p => p.Colaboradores)
                .HasForeignKey(c => c.PropuestaId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(c => c.User)
                .WithMany()
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Invitacion>(entity =>
        {
            entity.HasKey(i => i.Id);
            entity.Property(i => i.Token).IsRequired().HasMaxLength(64);
            entity.HasIndex(i => i.Token).IsUnique();
            entity.HasOne(i => i.Propuesta)
                .WithOne(p => p.Invitacion)
                .HasForeignKey<Invitacion>(i => i.PropuestaId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InvitacionApertura>(entity =>
        {
            entity.HasKey(a => new { a.InvitacionId, a.VisitanteId });
            entity.HasOne<Invitacion>()
                .WithMany(i => i.Aperturas)
                .HasForeignKey(a => a.InvitacionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InvitacionRespuesta>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Id).ValueGeneratedNever();
            entity.Property(r => r.Codigo).IsRequired().HasMaxLength(64);
            entity.HasIndex(r => r.Codigo).IsUnique();
            entity.HasIndex(r => new { r.InvitacionId, r.EnvioId }).IsUnique();
            entity.HasOne(r => r.Invitacion)
                .WithMany(i => i.Respuestas)
                .HasForeignKey(r => r.InvitacionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InvitacionPersona>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).ValueGeneratedNever();
            entity.Property(p => p.Nombre).IsRequired().HasMaxLength(100);
            entity.Property(p => p.Otra).HasMaxLength(100);
            entity.HasOne<InvitacionRespuesta>()
                .WithMany(r => r.Personas)
                .HasForeignKey(p => p.RespuestaId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        SeedGeography(modelBuilder);
        SeedData(modelBuilder);
    }

    private static void SeedGeography(ModelBuilder modelBuilder)
    {
        var departamentos = new[]
        {
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000001"), Nombre = "Artigas" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000002"), Nombre = "Canelones" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000003"), Nombre = "Cerro Largo" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000004"), Nombre = "Colonia" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000005"), Nombre = "Durazno" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000006"), Nombre = "Flores" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000007"), Nombre = "Florida" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000008"), Nombre = "Lavalleja" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000009"), Nombre = "Maldonado" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000010"), Nombre = "Montevideo" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000011"), Nombre = "Paysandú" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000012"), Nombre = "Río Negro" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000013"), Nombre = "Rivera" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000014"), Nombre = "Rocha" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000015"), Nombre = "Salto" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000016"), Nombre = "San José" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000017"), Nombre = "Soriano" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000018"), Nombre = "Tacuarembó" },
            new Departamento { Id = Guid.Parse("10000000-0000-0000-0000-000000000019"), Nombre = "Treinta y Tres" }
        };

        modelBuilder.Entity<Departamento>().HasData(departamentos);

        var montevideoId = departamentos.Single(d => d.Nombre == "Montevideo").Id;
        var canelonesId = departamentos.Single(d => d.Nombre == "Canelones").Id;
        var maldonadoId = departamentos.Single(d => d.Nombre == "Maldonado").Id;

        var barrios = new[]
        {
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000001"), DepartamentoId = montevideoId, Nombre = "Ciudad Vieja" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000002"), DepartamentoId = montevideoId, Nombre = "Centro" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000003"), DepartamentoId = montevideoId, Nombre = "Barrio Sur" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000004"), DepartamentoId = montevideoId, Nombre = "Cordón" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000005"), DepartamentoId = montevideoId, Nombre = "Palermo" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000006"), DepartamentoId = montevideoId, Nombre = "Parque Rodó" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000007"), DepartamentoId = montevideoId, Nombre = "Punta Carretas" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000008"), DepartamentoId = montevideoId, Nombre = "Pocitos" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000009"), DepartamentoId = montevideoId, Nombre = "Buceo" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000010"), DepartamentoId = montevideoId, Nombre = "La Unión" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000011"), DepartamentoId = montevideoId, Nombre = "La Blanqueada" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000012"), DepartamentoId = montevideoId, Nombre = "Parque Batlle" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000013"), DepartamentoId = montevideoId, Nombre = "Villa Dolores" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000014"), DepartamentoId = montevideoId, Nombre = "La Mondiola" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000015"), DepartamentoId = montevideoId, Nombre = "Malvín" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000016"), DepartamentoId = montevideoId, Nombre = "Malvín Norte" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000017"), DepartamentoId = montevideoId, Nombre = "Punta Gorda" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000018"), DepartamentoId = montevideoId, Nombre = "Carrasco" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000019"), DepartamentoId = montevideoId, Nombre = "Carrasco Norte" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000020"), DepartamentoId = montevideoId, Nombre = "Tres Cruces" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000021"), DepartamentoId = montevideoId, Nombre = "La Comercial" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000022"), DepartamentoId = montevideoId, Nombre = "Villa Muñoz" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000023"), DepartamentoId = montevideoId, Nombre = "Goes" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000024"), DepartamentoId = montevideoId, Nombre = "Aguada" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000025"), DepartamentoId = montevideoId, Nombre = "Reducto" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000026"), DepartamentoId = montevideoId, Nombre = "Arroyo Seco" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000027"), DepartamentoId = montevideoId, Nombre = "Bella Vista" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000028"), DepartamentoId = montevideoId, Nombre = "La Figurita" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000029"), DepartamentoId = montevideoId, Nombre = "Jacinto Vera" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000030"), DepartamentoId = montevideoId, Nombre = "Larrañaga" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000031"), DepartamentoId = montevideoId, Nombre = "Maroñas" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000032"), DepartamentoId = montevideoId, Nombre = "Parque Guaraní" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000033"), DepartamentoId = montevideoId, Nombre = "Flor de Maroñas" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000034"), DepartamentoId = montevideoId, Nombre = "Villa Española" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000035"), DepartamentoId = montevideoId, Nombre = "Simón Bolívar" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000036"), DepartamentoId = montevideoId, Nombre = "Brazo Oriental" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000037"), DepartamentoId = montevideoId, Nombre = "Atahualpa" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000038"), DepartamentoId = montevideoId, Nombre = "Prado" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000039"), DepartamentoId = montevideoId, Nombre = "Capurro" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000040"), DepartamentoId = montevideoId, Nombre = "Paso Molino" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000041"), DepartamentoId = montevideoId, Nombre = "Belvedere" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000042"), DepartamentoId = montevideoId, Nombre = "Sayago" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000043"), DepartamentoId = montevideoId, Nombre = "Paso de las Duranas" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000044"), DepartamentoId = montevideoId, Nombre = "Aires Puros" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000045"), DepartamentoId = montevideoId, Nombre = "Cerrito de la Victoria" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000046"), DepartamentoId = montevideoId, Nombre = "Pérez Castellanos" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000047"), DepartamentoId = montevideoId, Nombre = "Ituzaingó" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000048"), DepartamentoId = montevideoId, Nombre = "La Cruz de Carrasco" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000049"), DepartamentoId = montevideoId, Nombre = "Bella Italia" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000050"), DepartamentoId = montevideoId, Nombre = "Punta de Rieles" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000051"), DepartamentoId = montevideoId, Nombre = "Nueva España" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000052"), DepartamentoId = montevideoId, Nombre = "La Chancha" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000053"), DepartamentoId = montevideoId, Nombre = "Jardines del Hipódromo" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000054"), DepartamentoId = montevideoId, Nombre = "Piedras Blancas" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000055"), DepartamentoId = montevideoId, Nombre = "Marconi" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000056"), DepartamentoId = montevideoId, Nombre = "Plácido Ellauri" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000057"), DepartamentoId = montevideoId, Nombre = "Las Acacias" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000058"), DepartamentoId = montevideoId, Nombre = "Casavalle" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000059"), DepartamentoId = montevideoId, Nombre = "Manga" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000060"), DepartamentoId = montevideoId, Nombre = "Lavalleja" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000061"), DepartamentoId = montevideoId, Nombre = "Peñarol" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000062"), DepartamentoId = montevideoId, Nombre = "Sayago Norte" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000063"), DepartamentoId = montevideoId, Nombre = "Conciliación" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000064"), DepartamentoId = montevideoId, Nombre = "Nuevo París" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000065"), DepartamentoId = montevideoId, Nombre = "La Teja / Pueblo Victoria" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000066"), DepartamentoId = montevideoId, Nombre = "Tres Ombúes" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000067"), DepartamentoId = montevideoId, Nombre = "El Tobogán" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000068"), DepartamentoId = montevideoId, Nombre = "Cerro Norte" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000069"), DepartamentoId = montevideoId, Nombre = "Villa del Cerro" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000070"), DepartamentoId = montevideoId, Nombre = "Casabó" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000071"), DepartamentoId = montevideoId, Nombre = "Santa Catalina" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000072"), DepartamentoId = montevideoId, Nombre = "La Paloma-Tomkinson" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000073"), DepartamentoId = montevideoId, Nombre = "Villa Colón" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000074"), DepartamentoId = montevideoId, Nombre = "Lezica" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000075"), DepartamentoId = montevideoId, Nombre = "Los Bulevares" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000076"), DepartamentoId = montevideoId, Nombre = "Paso de la Arena" },

            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000101"), DepartamentoId = canelonesId, Nombre = "Ciudad de la Costa" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000102"), DepartamentoId = canelonesId, Nombre = "Las Piedras" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000103"), DepartamentoId = canelonesId, Nombre = "Pando" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000104"), DepartamentoId = canelonesId, Nombre = "Barros Blancos" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000105"), DepartamentoId = canelonesId, Nombre = "La Paz" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000106"), DepartamentoId = canelonesId, Nombre = "Santa Lucía" },

            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000201"), DepartamentoId = maldonadoId, Nombre = "Maldonado" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000202"), DepartamentoId = maldonadoId, Nombre = "Punta del Este" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000203"), DepartamentoId = maldonadoId, Nombre = "San Carlos" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000204"), DepartamentoId = maldonadoId, Nombre = "Piriápolis" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000205"), DepartamentoId = maldonadoId, Nombre = "La Barra" }
        };

        var remainingDepartamentoBarrios = new[]
        {
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000301"), DepartamentoId = departamentos.Single(d => d.Nombre == "Artigas").Id, Nombre = "Artigas" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000302"), DepartamentoId = departamentos.Single(d => d.Nombre == "Cerro Largo").Id, Nombre = "Cerro Largo" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000303"), DepartamentoId = departamentos.Single(d => d.Nombre == "Colonia").Id, Nombre = "Colonia" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000304"), DepartamentoId = departamentos.Single(d => d.Nombre == "Durazno").Id, Nombre = "Durazno" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000305"), DepartamentoId = departamentos.Single(d => d.Nombre == "Flores").Id, Nombre = "Flores" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000306"), DepartamentoId = departamentos.Single(d => d.Nombre == "Florida").Id, Nombre = "Florida" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000307"), DepartamentoId = departamentos.Single(d => d.Nombre == "Lavalleja").Id, Nombre = "Lavalleja" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000308"), DepartamentoId = departamentos.Single(d => d.Nombre == "Paysandú").Id, Nombre = "Paysandú" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000309"), DepartamentoId = departamentos.Single(d => d.Nombre == "Río Negro").Id, Nombre = "Río Negro" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000310"), DepartamentoId = departamentos.Single(d => d.Nombre == "Rivera").Id, Nombre = "Rivera" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000311"), DepartamentoId = departamentos.Single(d => d.Nombre == "Rocha").Id, Nombre = "Rocha" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000312"), DepartamentoId = departamentos.Single(d => d.Nombre == "Salto").Id, Nombre = "Salto" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000313"), DepartamentoId = departamentos.Single(d => d.Nombre == "San José").Id, Nombre = "San José" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000314"), DepartamentoId = departamentos.Single(d => d.Nombre == "Soriano").Id, Nombre = "Soriano" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000315"), DepartamentoId = departamentos.Single(d => d.Nombre == "Tacuarembó").Id, Nombre = "Tacuarembó" },
            new Barrio { Id = Guid.Parse("20000000-0000-0000-0000-000000000316"), DepartamentoId = departamentos.Single(d => d.Nombre == "Treinta y Tres").Id, Nombre = "Treinta y Tres" }
        };

        barrios = barrios.Concat(remainingDepartamentoBarrios).ToArray();

        modelBuilder.Entity<Barrio>().HasData(barrios);
    }

    private static void SeedData(ModelBuilder modelBuilder)
    {
        var adminId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var now = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        modelBuilder.Entity<User>().HasData(new User
        {
            Id = adminId,
            Nombre = "Admin BookIt",
            Telefono = "000-000-0000",
            Email = "admin@bookit.com",
            // Hash fijo: si se generara acá, cada migración nueva volvería a pisar la contraseña del admin.
            PasswordHash = "$2a$11$mwvSj2qly83vKXHqNTujF.Urh5UwFgA5OtOJezSy5oFNaqK/dkH3W",
            Rol = "administrador",
            Activo = true,
            FechaCreacion = now,
            FechaActualizacion = now
        });

        var categories = new[]
        {
            new EventCategory { Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), Nombre = "Boda", FechaCreacion = now },
            new EventCategory { Id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), Nombre = "Cumpleaños de XV", FechaCreacion = now },
            new EventCategory { Id = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"), Nombre = "Cumpleaños", FechaCreacion = now },
            new EventCategory { Id = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"), Nombre = "Evento corporativo", FechaCreacion = now },
            new EventCategory { Id = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee"), Nombre = "Bautismo", FechaCreacion = now },
            new EventCategory { Id = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"), Nombre = "Graduación", FechaCreacion = now },
            new EventCategory { Id = Guid.Parse("99999999-9999-9999-9999-999999999999"), Nombre = "Baile", FechaCreacion = now }
        };

        modelBuilder.Entity<EventCategory>().HasData(categories);
    }
}
