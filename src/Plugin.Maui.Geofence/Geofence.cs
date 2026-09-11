namespace Plugin.Maui.Geofence;

public enum GeofenceTransitionKind { Enter, Exit, Dwell }

public sealed class GeofenceOptions
{
    public int MaxRegions { get; set; } = 20;
    public double DefaultRadiusMeters { get; set; } = 100;
    public double MinimumRadiusMeters { get; set; } = 50;
}

public sealed class GeofenceRegion
{
    public string Id { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double RadiusMeters { get; set; }
    public bool NotifyOnEntry { get; set; } = true;
    public bool NotifyOnExit { get; set; } = true;
    public bool NotifyOnDwell { get; set; }
    public TimeSpan Dwell { get; set; } = TimeSpan.FromMinutes(5);
}

public sealed class GeofenceTransitionEventArgs : EventArgs
{
    public string RegionId { get; init; } = "";
    public GeofenceTransitionKind Kind { get; init; }
}

public enum GeofenceAddStatus { Added, Denied, LimitReached, InvalidRadius, InvalidId, NotSupported }

public sealed class GeofenceAddResult
{
    public GeofenceAddStatus Status { get; init; }
    public string? Message { get; init; }
    public bool Succeeded => Status == GeofenceAddStatus.Added;
    public static GeofenceAddResult Ok() => new() { Status = GeofenceAddStatus.Added };
    public static GeofenceAddResult Fail(GeofenceAddStatus status, string? message = null) => new() { Status = status, Message = message };
}

public interface IGeofencePlatform
{
    Task<GeofenceAddResult> RegisterAsync(GeofenceRegion region, CancellationToken cancellationToken);
    Task UnregisterAsync(string id, CancellationToken cancellationToken);
}

public interface IGeofence
{
    event EventHandler<GeofenceTransitionEventArgs>? Transition;
    Task<GeofenceAddResult> AddAsync(GeofenceRegion region, CancellationToken cancellationToken = default);
    Task RemoveAsync(string id, CancellationToken cancellationToken = default);
    Task RemoveAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<GeofenceRegion>> GetMonitoredAsync(CancellationToken cancellationToken = default);
    void Raise(GeofenceTransitionKind kind, string regionId);
}

public static class Geofence
{
    static IGeofence? current;
    public static IGeofence Current =>
        current ?? throw new InvalidOperationException("Geofence is not initialized. Call builder.UseGeofence().");
    public static void SetDefault(IGeofence implementation) =>
        current = implementation ?? throw new ArgumentNullException(nameof(implementation));

    public static IGeofence Create(GeofenceOptions? options = null, IGeofencePlatform? platform = null)
    {
        var instance = new GeofenceImplementation(options ?? new GeofenceOptions(), platform ?? PlatformGeofence.Create());
        SetDefault(instance);
        return instance;
    }
}

public static class MauiAppBuilderExtensions
{
    public static MauiAppBuilder UseGeofence(this MauiAppBuilder builder, Action<GeofenceOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var options = new GeofenceOptions();
        configure?.Invoke(options);
        builder.Services.AddSingleton(Geofence.Create(options));
        return builder;
    }
}

sealed class GeofenceImplementation : IGeofence
{
    readonly GeofenceOptions options;
    readonly IGeofencePlatform platform;
    readonly Dictionary<string, GeofenceRegion> regions = new(StringComparer.Ordinal);

    public GeofenceImplementation(GeofenceOptions options, IGeofencePlatform platform)
    {
        this.options = options;
        this.platform = platform;
    }

    public event EventHandler<GeofenceTransitionEventArgs>? Transition;

    public async Task<GeofenceAddResult> AddAsync(GeofenceRegion region, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(region);
        if (string.IsNullOrWhiteSpace(region.Id))
            return GeofenceAddResult.Fail(GeofenceAddStatus.InvalidId, "Id is required.");
        if (region.RadiusMeters <= 0)
            region.RadiusMeters = options.DefaultRadiusMeters;
        if (region.RadiusMeters < options.MinimumRadiusMeters)
            return GeofenceAddResult.Fail(GeofenceAddStatus.InvalidRadius, $"Radius must be at least {options.MinimumRadiusMeters}m.");
        if (!regions.ContainsKey(region.Id) && regions.Count >= options.MaxRegions)
            return GeofenceAddResult.Fail(GeofenceAddStatus.LimitReached, $"At most {options.MaxRegions} regions.");

        var result = await platform.RegisterAsync(region, cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded)
            return result;
        regions[region.Id] = region;
        return GeofenceAddResult.Ok();
    }

    public async Task RemoveAsync(string id, CancellationToken cancellationToken = default)
    {
        regions.Remove(id);
        await platform.UnregisterAsync(id, cancellationToken).ConfigureAwait(false);
    }

    public async Task RemoveAllAsync(CancellationToken cancellationToken = default)
    {
        foreach (var id in regions.Keys.ToArray())
            await RemoveAsync(id, cancellationToken).ConfigureAwait(false);
    }

    public Task<IReadOnlyList<GeofenceRegion>> GetMonitoredAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<GeofenceRegion>>(regions.Values.ToList());

    public void Raise(GeofenceTransitionKind kind, string regionId) =>
        Transition?.Invoke(this, new GeofenceTransitionEventArgs { Kind = kind, RegionId = regionId });
}

#if !ANDROID && !IOS
sealed class PlatformGeofence : IGeofencePlatform
{
    public static IGeofencePlatform Create() => new PlatformGeofence();
    public Task<GeofenceAddResult> RegisterAsync(GeofenceRegion region, CancellationToken cancellationToken) =>
        Task.FromResult(GeofenceAddResult.Ok());
    public Task UnregisterAsync(string id, CancellationToken cancellationToken) => Task.CompletedTask;
}
#endif
