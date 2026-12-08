using MiApp.Application.Contracts.Infrastructure;
using MiApp.Domain.Entities;
using MiApp.Domain.Enums;
using MiApp.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MiApp.Infrastructure.Persistence.Seed;

/// <summary>
/// Inicializa la base de datos:
/// aplica las migraciones
/// y crea el usuario Admin si no existe.
/// Se ejecuta al iniciar la API.
/// </summary>
public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;

        var context = provider.GetRequiredService<AppDbContext>();
        var configuration = provider.GetRequiredService<IConfiguration>();
        var passwordHasher = provider.GetRequiredService<IPasswordHasher>();
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DbInitializer));

        await context.Database.MigrateAsync();

        var name = configuration["SeedAdmin:Name"];
        var emailText = configuration["SeedAdmin:Email"];
        var password = configuration["SeedAdmin:Password"];

        if (string.IsNullOrWhiteSpace(emailText) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("No hay sección SeedAdmin configurada: no se crea el Admin inicial.");
            return;
        }

        var email = Email.Create(emailText);
        if (await context.Users.AnyAsync(u => u.Email == email))
            return;

        var admin = User.Create(name ?? "Administrador", email, passwordHasher.Hash(password), UserRole.Admin);
        context.Users.Add(admin);
        await context.SaveChangesAsync();

        logger.LogInformation("Usuario Admin inicial creado: {Email}", email.Value);
    }
}
