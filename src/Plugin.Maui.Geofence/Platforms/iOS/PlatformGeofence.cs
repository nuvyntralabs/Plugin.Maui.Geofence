#if IOS
using CoreLocation;

namespace Plugin.Maui.Geofence;

sealed class PlatformGeofence : IGeofencePlatform
{
    readonly CLLocationManager manager;
    readonly LocationDelegate locationDelegate;
    readonly Dictionary<string, GeofenceRegion> registered = new(StringComparer.Ordinal);
    readonly Dictionary<string, CancellationTokenSource> dwells = new(StringComparer.Ordinal);
    readonly object gate = new();

    public PlatformGeofence()
    {
        locationDelegate = new LocationDelegate(this);
        manager = new CLLocationManager { Delegate = locationDelegate };
        try
        {
            manager.AllowsBackgroundLocationUpdates = true;
        }
        catch
        {
            // Simulator / missing UIBackgroundModes.
        }
    }

    public static IGeofencePlatform Create() => new PlatformGeofence();

    public Task<GeofenceAddResult> RegisterAsync(GeofenceRegion region, CancellationToken cancellationToken)
    {
        if (manager.AuthorizationStatus is CLAuthorizationStatus.Denied or CLAuthorizationStatus.Restricted or CLAuthorizationStatus.NotDetermined)
            return Task.FromResult(GeofenceAddResult.Fail(GeofenceAddStatus.Denied, "Location permission is required."));

        var center = new CLLocationCoordinate2D(region.Latitude, region.Longitude);
        var cl = new CLCircularRegion(center, region.RadiusMeters, region.Id)
        {
            NotifyOnEntry = region.NotifyOnEntry,
            NotifyOnExit = region.NotifyOnExit
        };
        lock (gate)
            registered[region.Id] = region;
        manager.StartMonitoring(cl);
        return Task.FromResult(GeofenceAddResult.Ok());
    }

    public Task UnregisterAsync(string id, CancellationToken cancellationToken)
    {
        CancelDwell(id);
        lock (gate)
            registered.Remove(id);
        var match = manager.MonitoredRegions.OfType<CLCircularRegion>().FirstOrDefault(r => r.Identifier == id);
        if (match is not null)
            manager.StopMonitoring(match);
        return Task.CompletedTask;
    }

    internal void OnEnter(string id)
    {
        GeofenceTransitionBridge.Publish(GeofenceTransitionKind.Enter, id);
        StartDwell(id);
    }

    internal void OnExit(string id)
    {
        CancelDwell(id);
        GeofenceTransitionBridge.Publish(GeofenceTransitionKind.Exit, id);
    }

    void StartDwell(string id)
    {
        GeofenceRegion? region;
        lock (gate)
            registered.TryGetValue(id, out region);
        if (region is null || !region.NotifyOnDwell)
            return;

        CancelDwell(id);
        var cts = new CancellationTokenSource();
        lock (gate)
            dwells[id] = cts;
        _ = WaitDwellAsync(id, region.Dwell, cts.Token);
    }

    async Task WaitDwellAsync(string id, TimeSpan dwell, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(dwell, cancellationToken).ConfigureAwait(false);
            GeofenceTransitionBridge.Publish(GeofenceTransitionKind.Dwell, id);
        }
        catch (OperationCanceledException)
        {
        }
    }

    void CancelDwell(string id)
    {
        CancellationTokenSource? cts;
        lock (gate)
            dwells.Remove(id, out cts);
        cts?.Cancel();
        cts?.Dispose();
    }

    sealed class LocationDelegate(PlatformGeofence owner) : CLLocationManagerDelegate
    {
        public override void RegionEntered(CLLocationManager manager, CLRegion region) =>
            owner.OnEnter(region.Identifier);

        public override void RegionLeft(CLLocationManager manager, CLRegion region) =>
            owner.OnExit(region.Identifier);
    }
}
#endif
