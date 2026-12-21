using System.Reflection;
using System.Text;
using MiApp.Application;
using MiApp.Application.Contracts.Infrastructure;
using MiApp.Infrastructure;
using MiApp.Infrastructure.Persistence.Seed;
using MiApp.Infrastructure.Services.Payments;
using MiApp.WebApi.Http;
using MiApp.WebApi.Middleware;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Polly;
using Polly.Extensions.Http;

var builder = WebApplication.CreateBuilder(args);

// Registro de servicios

// Servicios de cada capa
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);

// Autenticación JWT
// La clave se lee de la configuración
// (appsettings o variable de entorno).
var jwtSecret = builder.Configuration["JwtSettings:Secret"];
if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32)
    throw new InvalidOperationException(
        "Falta JwtSettings:Secret (mínimo 32 caracteres). Configuralo en appsettings.Development.json " +
        "o con la variable de entorno JwtSettings__Secret.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["JwtSettings:Issuer"],
            ValidateAudience = true,
            ValidAudience = builder.Configuration["JwtSettings:Audience"],
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

// Cliente HTTP del servicio de pagos
// La URL se lee de appsettings
var paymentServiceUrl = builder.Configuration["Services:Payment"]
    ?? throw new InvalidOperationException("Falta la configuración Services:Payment.");

builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<BearerTokenForwardingHandler>();

builder.Services.AddHttpClient<IPaymentClient, PaymentClient>(client =>
    {
        client.BaseAddress = new Uri(paymentServiceUrl);
        client.Timeout = TimeSpan.FromSeconds(10);           // timeout total
    })
    .AddHttpMessageHandler<BearerTokenForwardingHandler>()   // agrega el token
    .AddPolicyHandler(HttpPolicyExtensions
        .HandleTransientHttpError()                          // errores transitorios
        .Or<Polly.Timeout.TimeoutRejectedException>()
        .WaitAndRetryAsync(2, intento => TimeSpan.FromMilliseconds(300 * intento)))
    .AddPolicyHandler(Policy.TimeoutAsync<HttpResponseMessage>(TimeSpan.FromSeconds(3))); // timeout por intento

builder.Services.AddTransient<GlobalExceptionHandler>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "MiApp — E-commerce API",
        Version = "v1",
        Description = "Backend 2026 — Trabajo Final. Se comunica con PaymentService por HTTP."
    });

    // Comentarios XML en Swagger
    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    c.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, xmlFile));

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Pegá solo el token JWT (sin la palabra 'Bearer').",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// Migraciones y datos iniciales
await DbInitializer.InitializeAsync(app.Services);

// Pipeline de middleware

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseMiddleware<GlobalExceptionHandler>();   // manejo de errores
app.UseAuthentication();                       // autenticación
app.UseAuthorization();                        // autorización
app.MapControllers();

app.Run();

// Exposed for integration tests (WebApplicationFactory)
public partial class Program { }
