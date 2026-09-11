#if ANDROID
namespace Plugin.Maui.Geofence;

sealed class PlatformGeofence : IGeofencePlatform
{
    public static IGeofencePlatform Create() => new PlatformGeofence();

    public Task<GeofenceAddResult> RegisterAsync(GeofenceRegion region, CancellationToken cancellationToken) =>
        Task.FromResult(GeofenceAddResult.Ok());

    public Task UnregisterAsync(string id, CancellationToken cancellationToken) => Task.CompletedTask;
}
#endif
