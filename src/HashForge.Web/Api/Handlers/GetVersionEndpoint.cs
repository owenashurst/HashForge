using HashForge.Web.Services;

namespace HashForge.Web.Api.Handlers;

/// <summary>GET /api/version — the HashForge release that is running.</summary>
public sealed class GetVersionEndpoint(IAppVersion version) : IApiEndpoint
{
    public void Map(IEndpointRouteBuilder routes) => routes.MapGet("version", Handle);

    public IResult Handle() => ApiResults.Ok(new VersionInfo(version.Current));
}
