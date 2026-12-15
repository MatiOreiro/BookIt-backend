using BookIt.API.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BookIt.Tests;

[Collection("api")]
public class MigracionPropuestasTests(ApiFixture api)
{
    private const string Anterior = "20260719235138_SeedAllMontevideoBarrios";

    [Fact]
    public async Task Migracion_conserva_propuestas_y_se_puede_revertir()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(api.NewDatabase()).Options;
        await using var db = new ApplicationDbContext(options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(Anterior);

        Guid user = Guid.NewGuid(), salon = Guid.NewGuid(), dj = Guid.NewGuid(), catering = Guid.NewGuid(), propuestaId = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "Users" ("Id","Nombre","Telefono","Email","PasswordHash","Rol","Activo","FechaCreacion","FechaActualizacion")
            VALUES ({user}, 'Ana', '091234567', 'ana@test.com', 'x', 'usuario', TRUE, now(), now())
            """);
        foreach (var (id, tipo) in new[] { (salon, "Salón"), (dj, "Musica"), (catering, "Catering") })
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO "Services" ("Id","VendorId","Nombre","Descripcion","Ubicacion","TipoServicio","PrecioMinimo","PrecioMaximo","Activo","FechaCreacion","FechaActualizacion")
                VALUES ({id}, {user}, {tipo}, 'x', 'x', {tipo}, 1, 2, TRUE, now(), now())
                """);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "Propuestas" ("Id","UserId","Nombre","SalonId","FechaCreacion") VALUES ({propuestaId}, {user}, 'Cumple', {salon}, now())
            """);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "PropuestaServicios" ("PropuestaId","ServiceId") VALUES ({propuestaId}, {dj}), ({propuestaId}, {catering})
            """);

        await migrator.MigrateAsync();

        var propuesta = await db.Propuestas.Include(p => p.Items).SingleAsync();
        Assert.Equal(3, propuesta.Items.Count);
        Assert.Equal(salon, Assert.Single(propuesta.Items, i => i.EsSalon).ServiceId);
        Assert.All(propuesta.Items, i => Assert.Null(i.PrecioReferencia));
        Assert.Equal(1, propuesta.Version);
        Assert.Null(propuesta.ShareToken);

        await migrator.MigrateAsync(Anterior);

        Assert.Equal(salon, await db.Database.SqlQuery<Guid>($"""SELECT "SalonId" AS "Value" FROM "Propuestas" """).SingleAsync());
        Assert.Equal(2, await db.Database.SqlQuery<int>($"""SELECT count(*)::int AS "Value" FROM "PropuestaServicios" """).SingleAsync());
    }
}
