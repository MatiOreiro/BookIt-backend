using BookIt.API.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BookIt.Tests;

[Collection("api")]
public class MigracionRubrosTests(ApiFixture api)
{
    private const string Anterior = "20261216014222_ListaDeInvitados";

    private static readonly (string Nombre, string Tipo, string? Rubro)[] Casos =
    [
        ("Catering Prado Gourmet", "Servicio", "Catering"),
        ("Repostería Fina Delicia", "Servicio", "Pastelería"),
        ("Tortas y Postres Cielo", "Servicio", "Pastelería"),
        ("Florería Pétalos", "Servicio", "Flores"),
        ("Limusinas del Río", "Servicio", "Transporte"),
        ("Traslados Elegance", "Servicio", "Transporte"),
        ("Custodia VIP Uruguay", "Servicio", "Seguridad"),
        ("Show Infantil Sonrisas", "Servicio", "Animación"),
        ("Click Producciones", "Servicio", "Fotografía"),
        ("Estudio Luz de Luna", "Servicio", "Fotografía"),
        ("Audio Show Uruguay", "Servicio", "Sonido e iluminación"),
        ("Ambientaciones Bella Época", "Servicio", "Decoración"),
        ("Deco Eventos Premium", "Servicio", "Decoración"),
        ("DJ Leo", "Servicio", "Música"),
        ("Orquesta Show Total", "Servicio", "Música"),
        ("Algo Distinto", "Servicio", null),
        ("Salón Catering Real", "Salón", null),
        ("Banda con tag previo", "Servicio", "Previo")
    ];

    [Fact]
    public async Task Asigna_rubros_por_nombre_y_se_puede_revertir()
    {
        await using var db = await BaseAnteriorAsync();
        var previo = Guid.NewGuid();
        await InsertarTagAsync(db, previo, "Previo");
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "ServiceTags" ("ServiceId","TagId") SELECT "Id", {previo} FROM "Services" WHERE "Nombre" = 'Banda con tag previo'
            """);

        await db.GetService<IMigrator>().MigrateAsync();

        var tags = await db.ServiceTags.AsNoTracking().Include(t => t.Service).Include(t => t.Tag).ToListAsync();
        foreach (var caso in Casos)
            Assert.Equal((caso.Nombre, caso.Rubro), (caso.Nombre, tags.SingleOrDefault(t => t.Service!.Nombre == caso.Nombre)?.Tag!.Nombre));
        Assert.Equal(11, await db.Tags.CountAsync());

        await db.GetService<IMigrator>().MigrateAsync(Anterior);

        Assert.Equal("Previo", (await db.Tags.AsNoTracking().SingleAsync()).Nombre);
        Assert.Equal(previo, (await db.ServiceTags.AsNoTracking().SingleAsync()).TagId);
    }

    [Fact]
    public async Task Usa_un_tag_que_ya_existia_con_el_mismo_nombre()
    {
        await using var db = await BaseAnteriorAsync();
        var existente = Guid.NewGuid();
        await InsertarTagAsync(db, existente, "Catering");

        await db.GetService<IMigrator>().MigrateAsync();

        Assert.Equal(10, await db.Tags.CountAsync());
        Assert.Equal(existente, (await db.ServiceTags.SingleAsync(t => t.Service!.Nombre == "Catering Prado Gourmet")).TagId);
    }

    private static Task InsertarTagAsync(ApplicationDbContext db, Guid id, string nombre) =>
        db.Database.ExecuteSqlAsync($"""INSERT INTO "Tags" ("Id","Nombre","FechaCreacion") VALUES ({id}, {nombre}, now())""");

    private async Task<ApplicationDbContext> BaseAnteriorAsync()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(api.NewDatabase()).Options);
        await db.GetService<IMigrator>().MigrateAsync(Anterior);
        var user = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "Users" ("Id","Nombre","Telefono","Email","PasswordHash","Rol","Activo","FechaCreacion","FechaActualizacion")
            VALUES ({user}, 'Ana', '091234567', 'ana@test.com', 'x', 'usuario', TRUE, now(), now())
            """);
        foreach (var (nombre, tipo, _) in Casos)
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO "Services" ("Id","VendorId","Nombre","Descripcion","Ubicacion","TipoServicio","PrecioMinimo","PrecioMaximo","Activo","FechaCreacion","FechaActualizacion")
                VALUES ({Guid.NewGuid()}, {user}, {nombre}, 'x', 'x', {tipo}, 1, 2, TRUE, now(), now())
                """);
        return db;
    }
}
