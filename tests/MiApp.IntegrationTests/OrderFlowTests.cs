using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MiApp.Application.Common.Exceptions;
using MiApp.Application.Contracts.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace MiApp.IntegrationTests;

/// <summary>
/// Runs the real API (controllers, JWT auth, MediatR pipeline, EF Core + SQLite migrations)
/// with PaymentService replaced by a controllable fake.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"miapp-test-{Guid.NewGuid():N}.db");
    public FakePaymentClient Payments { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development"); // dev JWT secret + seeded admin
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");
        builder.ConfigureTestServices(services => services.AddSingleton<IPaymentClient>(Payments));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { File.Delete(_dbPath); } catch (IOException) { }
    }
}

public sealed class FakePaymentClient : IPaymentClient
{
    public Func<PaymentRequest, PaymentResult> Behavior { get; set; } = _ => new(true, "TX-TEST0001", null);

    public Task<PaymentResult> ProcessPaymentAsync(PaymentRequest request, CancellationToken ct = default)
        => Task.FromResult(Behavior(request));
}

public class OrderFlowTests : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly ApiFactory _factory;

    public OrderFlowTests(ApiFactory factory) => _factory = factory;

    private async Task<HttpClient> ClientAs(string? token)
    {
        var client = _factory.CreateClient();
        if (token is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await Task.FromResult(client);
    }

    private async Task<string> AdminToken()
    {
        var client = await ClientAs(null);
        var res = await client.PostAsJsonAsync("/api/auth/login", new { email = "admin@sistema.com", password = "Admin123!" });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("token").GetString()!;
    }

    private async Task<string> CustomerToken()
    {
        var client = await ClientAs(null);
        var res = await client.PostAsJsonAsync("/api/auth/register",
            new { name = "Ana", email = $"ana-{Guid.NewGuid():N}@mail.com", password = "Secret123!" });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("token").GetString()!;
    }

    private async Task<Guid> CreateProduct(decimal price, int stock)
    {
        var admin = await ClientAs(await AdminToken());
        var res = await admin.PostAsJsonAsync("/api/products",
            new { nombre = $"Item {Guid.NewGuid():N}", descripcion = "test", precio = price, stock });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreateOrder(HttpClient customer, Guid productId, int qty)
    {
        var res = await customer.PostAsJsonAsync("/api/orders",
            new { items = new[] { new { productId, quantity = qty } } });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> Get(HttpClient client, string url)
        => await (await client.GetAsync(url)).Content.ReadFromJsonAsync<JsonElement>(Json);

    [Fact]
    public async Task Customer_buys_and_pays_an_order()
    {
        _factory.Payments.Behavior = _ => new(true, "TX-PAID0001", null);
        var productId = await CreateProduct(15_000m, 10);
        var customer = await ClientAs(await CustomerToken());

        var orderId = await CreateOrder(customer, productId, 2);
        var confirm = await customer.PostAsync($"/api/orders/{orderId}/confirm", null);

        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var order = await Get(customer, $"/api/orders/{orderId}");
        Assert.Equal("Paid", order.GetProperty("estado").GetString());
        Assert.Equal(30_000m, order.GetProperty("total").GetDecimal());
        Assert.Equal("TX-PAID0001", order.GetProperty("transactionId").GetString());
        Assert.Equal(8, (await Get(customer, $"/api/products/{productId}")).GetProperty("stock").GetInt32());
    }

    [Fact]
    public async Task Rejected_payment_restores_stock()
    {
        _factory.Payments.Behavior = _ => new(false, "TX-REJ00001", "Over the approval limit.");
        var productId = await CreateProduct(900_000m, 5);
        var customer = await ClientAs(await CustomerToken());

        var orderId = await CreateOrder(customer, productId, 1);
        Assert.Equal(4, (await Get(customer, $"/api/products/{productId}")).GetProperty("stock").GetInt32());

        var confirm = await customer.PostAsync($"/api/orders/{orderId}/confirm", null);

        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        Assert.Equal("PaymentRejected", (await Get(customer, $"/api/orders/{orderId}")).GetProperty("estado").GetString());
        Assert.Equal(5, (await Get(customer, $"/api/products/{productId}")).GetProperty("stock").GetInt32());
    }

    [Fact]
    public async Task Payment_service_down_returns_503_and_order_stays_pending()
    {
        _factory.Payments.Behavior = _ => throw new ServiceUnavailableException("PaymentService is down");
        var productId = await CreateProduct(1_000m, 5);
        var customer = await ClientAs(await CustomerToken());
        var orderId = await CreateOrder(customer, productId, 1);

        var confirm = await customer.PostAsync($"/api/orders/{orderId}/confirm", null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, confirm.StatusCode);
        Assert.Equal("Pending", (await Get(customer, $"/api/orders/{orderId}")).GetProperty("estado").GetString());
    }

    [Fact]
    public async Task Customer_cannot_confirm_someone_elses_order()
    {
        var productId = await CreateProduct(1_000m, 5);
        var owner = await ClientAs(await CustomerToken());
        var other = await ClientAs(await CustomerToken());
        var orderId = await CreateOrder(owner, productId, 1);

        var res = await other.PostAsync($"/api/orders/{orderId}/confirm", null);

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Admin_only_endpoints_are_protected()
    {
        var anonymous = await ClientAs(null);
        var customer = await ClientAs(await CustomerToken());
        var admin = await ClientAs(await AdminToken());

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/orders")).StatusCode);
    }

    [Fact]
    public async Task Ordering_more_than_the_stock_is_rejected()
    {
        var productId = await CreateProduct(1_000m, 2);
        var customer = await ClientAs(await CustomerToken());

        var res = await customer.PostAsJsonAsync("/api/orders",
            new { items = new[] { new { productId, quantity = 3 } } });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
