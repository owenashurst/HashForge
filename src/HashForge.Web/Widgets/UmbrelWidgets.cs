using Microsoft.Extensions.Options;

namespace HashForge.Web.Widgets;

public static class UmbrelWidgets
{
    /// <summary>
    /// Kept apart from /api, which the Umbrel package opens to anyone: through the web port these need the
    /// Umbrel login, while umbrelOS itself fetches them from the container.
    /// </summary>
    public const string BasePath = "/widgets/umbrel";

    public static IServiceCollection AddUmbrelWidgets(this IServiceCollection services)
    {
        services.AddOptions<UmbrelWidgetOptions>().BindConfiguration(UmbrelWidgetOptions.SectionName);
        services.AddSingleton<IUmbrelWidget, PoolWidget>();
        services.AddSingleton<IUmbrelWidget, WorkersWidget>();
        services.AddSingleton<IUmbrelWidget, ChanceWidget>();
        return services;
    }

    /// <summary>Maps each widget, when the installation has asked for them.</summary>
    public static IEndpointRouteBuilder MapUmbrelWidgets(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        if (!routes.ServiceProvider.GetRequiredService<IOptions<UmbrelWidgetOptions>>().Value.Enabled)
        {
            return routes;
        }

        var group = routes.MapGroup(BasePath);
        foreach (var widget in routes.ServiceProvider.GetServices<IUmbrelWidget>())
        {
            group.MapGet(widget.Id, async (CancellationToken cancellationToken) => Results.Json(await widget.ReadAsync(cancellationToken)));
        }

        return routes;
    }
}
