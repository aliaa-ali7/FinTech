using Microsoft.AspNetCore.Http;

namespace FinTech.BuildingBlocks.Web.Correlation;

/// <summary>Sends the correlation id of the current request along with outgoing HTTP calls.</summary>
internal sealed class CorrelationIdForwardingHandler : DelegatingHandler
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CorrelationIdForwardingHandler(IHttpContextAccessor httpContextAccessor) =>
        _httpContextAccessor = httpContextAccessor;

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_httpContextAccessor.HttpContext?.GetCorrelationId() is { } correlationId)
        {
            request.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, correlationId);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
