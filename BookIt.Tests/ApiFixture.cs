using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using BookIt.API.Data;
using BookIt.API.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

namespace BookIt.Tests;

[CollectionDefinition("api", DisableParallelization = true)]
public class ApiCollection : ICollectionFixture<ApiFixture>;

/// <summary>
/// API real sobre una base nueva del PostgreSQL local (scripts/db-local.sh start).
/// </summary>
public class ApiFixture : IAsyncLifetime
{
    private const string SecretKey = "clave-solo-para-pruebas-0123456789-abcdef";
    private const string Server = "Host=127.0.0.1;Port=55432;Username=postgres";
    private readonly List<string> _databases = [];
    private WebApplicationFactory<ApplicationDbContext> _factory = null!;
    private static int _phone;

    public Task InitializeAsync()
    {
        var connection = NewDatabase();

        // Program lee la configuración antes de que la factory pueda reemplazarla, así que va por
        // variables de entorno. Fuera de "Development" no se carga .env (base de producción).
        Set("ASPNETCORE_ENVIRONMENT", "Testing");
        Set("DOTNET_ENVIRONMENT", "Testing");
        Set("ConnectionStrings__DefaultConnection", connection);
        Set("ConnectionStrings__LocalConnection", null);
        Set("DATABASE_URL", null);
        Set("JwtSettings__SecretKey", SecretKey);
        Set("JwtSettings__Issuer", "BookIt.API");
        Set("JwtSettings__Audience", "BookIt.Client");

        _factory = new WebApplicationFactory<ApplicationDbContext>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureTestServices(s => s.AddSingleton<IStartupFilter, UniqueIpFilter>());
        });
        _factory.CreateClient().Dispose();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        foreach (var name in _databases)
            Execute($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)");
    }

    /// <summary>Crea una base vacía y devuelve su cadena de conexión.</summary>
    public string NewDatabase()
    {
        var name = $"bookit_test_{Guid.NewGuid():N}";
        Execute($"CREATE DATABASE \"{name}\"");
        _databases.Add(name);

        var connection = $"{Server};Database={name}";
        if (new NpgsqlConnectionStringBuilder(connection).Host != "127.0.0.1")
            throw new InvalidOperationException("Las pruebas solo pueden usar el PostgreSQL local.");
        return connection;
    }

    public HttpClient ClientFor(Guid? userId)
    {
        var client = _factory.CreateClient();
        if (userId is { } id)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TokenFor(id));
        return client;
    }

    public Task<T> DbAsync<T>(Func<ApplicationDbContext, Task<T>> action) => WithAsync(action);

    public async Task<T> WithAsync<TService, T>(Func<TService, Task<T>> action) where TService : notnull
    {
        using var scope = _factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public Task<User> CreateUserAsync(string nombre, string rol = "usuario") => DbAsync(async db =>
    {
        var user = new User
        {
            Nombre = nombre,
            Email = $"{nombre.ToLowerInvariant()}-{Guid.NewGuid():N}@test.com",
            Telefono = $"09{Interlocked.Increment(ref _phone):D7}",
            PasswordHash = "x",
            Rol = rol
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    });

    public async Task<Service> CreateServiceAsync(string tipo = "Musica", decimal precio = 100, bool activo = true)
    {
        var vendor = await CreateUserAsync("Proveedor", "vendedor");
        return await DbAsync(async db =>
        {
            var service = new Service
            {
                VendorId = vendor.Id,
                Nombre = $"{tipo} {Guid.NewGuid():N}"[..20],
                Descripcion = "Servicio de prueba",
                Ubicacion = "Montevideo",
                TipoServicio = tipo,
                PrecioMinimo = precio,
                PrecioMaximo = precio * 2,
                Activo = activo
            };
            db.Services.Add(service);
            await db.SaveChangesAsync();
            return service;
        });
    }

    private static string TokenFor(Guid userId) => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
        "BookIt.API", "BookIt.Client",
        [new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()), new Claim(ClaimTypes.Role, "usuario")],
        expires: DateTime.UtcNow.AddHours(1),
        signingCredentials: new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SecretKey)), SecurityAlgorithms.HmacSha256)));

    private static void Set(string name, string? value) => Environment.SetEnvironmentVariable(name, value);

    private static void Execute(string sql)
    {
        using var connection = new NpgsqlConnection($"{Server};Database=postgres;Pooling=false");
        connection.Open();
        using var command = new NpgsqlCommand(sql, connection);
        command.ExecuteNonQuery();
    }

    /// <summary>Una IP por request, para que las pruebas no choquen con el límite por minuto.</summary>
    private sealed class UniqueIpFilter : IStartupFilter
    {
        private int _next;

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, proceed) =>
            {
                context.Connection.RemoteIpAddress = new IPAddress(0x0A000000L + Interlocked.Increment(ref _next));
                return proceed(context);
            });
            next(app);
        };
    }
}
