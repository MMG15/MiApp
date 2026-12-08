using System.Net.Http.Headers;
using Microsoft.Net.Http.Headers;

namespace MiApp.WebApi.Http;

/// <summary>
/// Reenvía el token del usuario
/// en las llamadas al servicio de pagos
/// (agrega el header Authorization).
/// Se registra en Program.cs.
/// </summary>
public class BearerTokenForwardingHandler : DelegatingHandler
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public BearerTokenForwardingHandler(IHttpContextAccessor httpContextAccessor)
        => _httpContextAccessor = httpContextAccessor;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var authorization = _httpContextAccessor.HttpContext?.Request.Headers[HeaderNames.Authorization].ToString();

        if (!string.IsNullOrWhiteSpace(authorization) && AuthenticationHeaderValue.TryParse(authorization, out var header))
            request.Headers.Authorization = header;

        return base.SendAsync(request, cancellationToken);
    }
}
