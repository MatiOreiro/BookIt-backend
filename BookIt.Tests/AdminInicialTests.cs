using BookIt.API.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Metadata;

namespace BookIt.Tests;

public class AdminInicialTests
{
    // Si el hash del admin cambiara en cada arranque, cada migración nueva volvería a pisar su contraseña.
    [Fact]
    public void El_modelo_no_tiene_cambios_sin_migrar()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql("Host=sin-conexion").Options;
        using var db = new ApplicationDbContext(options);

        var foto = db.GetService<IMigrationsAssembly>().ModelSnapshot!.Model;
        foto = db.GetService<IModelRuntimeInitializer>().Initialize(((IMutableModel)foto).FinalizeModel());
        var cambios = db.GetService<IMigrationsModelDiffer>().GetDifferences(
            foto.GetRelationalModel(),
            db.GetService<IDesignTimeModel>().Model.GetRelationalModel());

        Assert.Empty(cambios);
    }
}
