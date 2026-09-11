#if IOS
using CoreLocation;

namespace Plugin.Maui.Geofence;

sealed class PlatformGeofence : IGeofencePlatform
{
    readonly CLLocationManager manager = new();

    public static IGeofencePlatform Create() => new PlatformGeofence();

    public Task<GeofenceAddResult> RegisterAsync(GeofenceRegion region, CancellationToken cancellationToken)
    {
        var center = new CLLocationCoordinate2D(region.Latitude, region.Longitude);
        var cl = new CLCircularRegion(center, region.RadiusMeters, region.Id)
        {
            NotifyOnEntry = region.NotifyOnEntry,
            NotifyOnExit = region.NotifyOnExit
        };
        manager.StartMonitoring(cl);
        return Task.FromResult(GeofenceAddResult.Ok());
    }

    public Task UnregisterAsync(string id, CancellationToken cancellationToken)
    {
        var match = manager.MonitoredRegions.OfType<CLCircularRegion>().FirstOrDefault(r => r.Identifier == id);
        if (match is not null)
            manager.StopMonitoring(match);
        return Task.CompletedTask;
    }
}
#endif
