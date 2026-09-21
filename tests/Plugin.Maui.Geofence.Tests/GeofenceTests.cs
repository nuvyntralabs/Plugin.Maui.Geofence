using Plugin.Maui.Geofence;

namespace Plugin.Maui.Geofence.Tests;

sealed class FakePlatform : IGeofencePlatform
{
    public List<string> Registered { get; } = [];
    public GeofenceAddResult Next { get; set; } = GeofenceAddResult.Ok();
    public Task<GeofenceAddResult> RegisterAsync(GeofenceRegion region, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Next.Succeeded)
            Registered.Add(region.Id);
        return Task.FromResult(Next);
    }
    public Task UnregisterAsync(string id, CancellationToken cancellationToken)
    {
        Registered.Remove(id);
        return Task.CompletedTask;
    }
}

public sealed class GeofenceTests
{
    static GeofenceRegion Region(string id, double radius = 150) => new()
    {
        Id = id,
        Latitude = 12.97,
        Longitude = 77.59,
        RadiusMeters = radius,
        NotifyOnEntry = true,
        NotifyOnExit = true,
        NotifyOnDwell = true,
        Dwell = TimeSpan.FromMinutes(5)
    };

    [Fact]
    public async Task Add_list_remove_and_raise()
    {
        var api = new GeofenceImplementation(new GeofenceOptions(), new FakePlatform(), new MemoryGeofenceStore());
        var added = await api.AddAsync(Region("depot"));
        Assert.True(added.Succeeded);
        Assert.Single(await api.GetMonitoredAsync());
        GeofenceTransitionEventArgs? seen = null;
        api.Transition += (_, e) => seen = e;
        api.Raise(GeofenceTransitionKind.Enter, "depot");
        Assert.Equal(GeofenceTransitionKind.Enter, seen!.Kind);
        await api.RemoveAsync("depot");
        Assert.Empty(await api.GetMonitoredAsync());
    }

    [Fact]
    public async Task Twenty_first_region_is_limit()
    {
        var api = new GeofenceImplementation(new GeofenceOptions { MaxRegions = 20 }, new FakePlatform(), new MemoryGeofenceStore());
        for (var i = 0; i < 20; i++)
            Assert.True((await api.AddAsync(new GeofenceRegion { Id = $"r{i}", Latitude = 1, Longitude = 1, RadiusMeters = 80 })).Succeeded);
        var extra = await api.AddAsync(new GeofenceRegion { Id = "r20", Latitude = 1, Longitude = 1, RadiusMeters = 80 });
        Assert.Equal(GeofenceAddStatus.LimitReached, extra.Status);
    }

    [Fact]
    public async Task Replacing_same_id_does_not_hit_limit()
    {
        var api = new GeofenceImplementation(new GeofenceOptions { MaxRegions = 1 }, new FakePlatform(), new MemoryGeofenceStore());
        Assert.True((await api.AddAsync(Region("depot", 150))).Succeeded);
        Assert.True((await api.AddAsync(Region("depot", 200))).Succeeded);
        var monitored = await api.GetMonitoredAsync();
        Assert.Single(monitored);
        Assert.Equal(200, monitored[0].RadiusMeters);
    }

    [Fact]
    public async Task Small_radius_and_empty_id_fail()
    {
        var api = new GeofenceImplementation(new GeofenceOptions { MinimumRadiusMeters = 50 }, new FakePlatform(), new MemoryGeofenceStore());
        Assert.Equal(GeofenceAddStatus.InvalidId, (await api.AddAsync(new GeofenceRegion { Id = "", RadiusMeters = 80 })).Status);
        Assert.Equal(GeofenceAddStatus.InvalidRadius, (await api.AddAsync(new GeofenceRegion { Id = "x", RadiusMeters = 10 })).Status);
        await Assert.ThrowsAsync<ArgumentNullException>(() => api.AddAsync(null!));
    }

    [Fact]
    public async Task Zero_radius_uses_default()
    {
        var api = new GeofenceImplementation(
            new GeofenceOptions { DefaultRadiusMeters = 120, MinimumRadiusMeters = 50 },
            new FakePlatform(),
            new MemoryGeofenceStore());
        var result = await api.AddAsync(new GeofenceRegion { Id = "here", Latitude = 1, Longitude = 2, RadiusMeters = 0 });
        Assert.True(result.Succeeded);
        Assert.Equal(120, (await api.GetMonitoredAsync())[0].RadiusMeters);
    }

    [Fact]
    public async Task Platform_denied_and_not_supported_are_returned()
    {
        var denied = new FakePlatform { Next = GeofenceAddResult.Fail(GeofenceAddStatus.Denied, "Location permission is required.") };
        var deniedApi = new GeofenceImplementation(new GeofenceOptions(), denied, new MemoryGeofenceStore());
        var deniedResult = await deniedApi.AddAsync(Region("depot"));
        Assert.Equal(GeofenceAddStatus.Denied, deniedResult.Status);
        Assert.Empty(await deniedApi.GetMonitoredAsync());

        var missing = new FakePlatform { Next = GeofenceAddResult.Fail(GeofenceAddStatus.NotSupported, "Google Play services are required.") };
        var missingApi = new GeofenceImplementation(new GeofenceOptions(), missing, new MemoryGeofenceStore());
        Assert.Equal(GeofenceAddStatus.NotSupported, (await missingApi.AddAsync(Region("depot"))).Status);
    }

    [Fact]
    public async Task Persist_reload_re_registers()
    {
        var store = new MemoryGeofenceStore();
        var first = new GeofenceImplementation(new GeofenceOptions(), new FakePlatform(), store);
        Assert.True((await first.AddAsync(Region("depot"))).Succeeded);

        var platform = new FakePlatform();
        var restored = new GeofenceImplementation(new GeofenceOptions(), platform, store);
        await restored.Restore();
        var monitored = await restored.GetMonitoredAsync();
        Assert.Single(monitored);
        Assert.Equal("depot", monitored[0].Id);
        Assert.True(monitored[0].NotifyOnDwell);
        Assert.Contains("depot", platform.Registered);
    }

    [Fact]
    public async Task RemoveAll_clears_store()
    {
        var store = new MemoryGeofenceStore();
        var api = new GeofenceImplementation(new GeofenceOptions(), new FakePlatform(), store);
        await api.AddAsync(Region("a"));
        await api.AddAsync(Region("b"));
        await api.RemoveAllAsync();
        Assert.Empty(await api.GetMonitoredAsync());
        Assert.Empty(store.Load());
    }

    [Fact]
    public void Os_transition_waits_for_subscriber()
    {
        var api = new GeofenceImplementation(new GeofenceOptions(), new FakePlatform(), new MemoryGeofenceStore());
        Geofence.SetDefault(api);
        GeofenceTransitionBridge.Publish(GeofenceTransitionKind.Enter, "depot");
        GeofenceTransitionEventArgs? seen = null;
        api.Transition += (_, e) => seen = e;
        Assert.Equal(GeofenceTransitionKind.Enter, seen!.Kind);
        Assert.Equal("depot", seen.RegionId);
    }

    [Fact]
    public void Os_transition_delivers_immediately_when_subscribed()
    {
        var api = new GeofenceImplementation(new GeofenceOptions(), new FakePlatform(), new MemoryGeofenceStore());
        Geofence.SetDefault(api);
        var kinds = new List<GeofenceTransitionKind>();
        api.Transition += (_, e) => kinds.Add(e.Kind);
        GeofenceTransitionBridge.Publish(GeofenceTransitionKind.Exit, "depot");
        GeofenceTransitionBridge.Publish(GeofenceTransitionKind.Dwell, "depot");
        Assert.Equal([GeofenceTransitionKind.Exit, GeofenceTransitionKind.Dwell], kinds);
    }

    [Fact]
    public void File_store_round_trips()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gf-{Guid.NewGuid():N}.tsv");
        try
        {
            var store = new FileGeofenceStore(path);
            store.Save([new GeofenceRegion
            {
                Id = "yard",
                Latitude = 1.2,
                Longitude = 3.4,
                RadiusMeters = 80,
                NotifyOnDwell = true,
                Dwell = TimeSpan.FromMinutes(2)
            }]);
            var loaded = store.Load();
            Assert.Single(loaded);
            Assert.Equal("yard", loaded[0].Id);
            Assert.Equal(80, loaded[0].RadiusMeters);
            Assert.True(loaded[0].NotifyOnDwell);
            Assert.Equal(TimeSpan.FromMinutes(2), loaded[0].Dwell);
        }
        finally
        {
            try { File.Delete(path); } catch { }
        }
    }

    [Fact]
    public void File_store_skips_bad_lines_and_missing_file()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gf-missing-{Guid.NewGuid():N}.tsv");
        Assert.Empty(new FileGeofenceStore(path).Load());

        File.WriteAllLines(path, ["not-a-region", "ok\t1\t2\t80\t1\t1\t0\t0", "\t1\t2\t80\t1\t1\t0\t0"]);
        try
        {
            var loaded = new FileGeofenceStore(path).Load();
            Assert.Single(loaded);
            Assert.Equal("ok", loaded[0].Id);
        }
        finally
        {
            try { File.Delete(path); } catch { }
        }
    }

    [Fact]
    public void Create_sets_current()
    {
        var api = Geofence.Create(new GeofenceOptions(), new FakePlatform(), new MemoryGeofenceStore());
        Assert.Same(api, Geofence.Current);
        Assert.Throws<ArgumentNullException>(() => Geofence.SetDefault(null!));
    }

    [Fact]
    public async Task GetMonitored_honors_cancellation()
    {
        var api = new GeofenceImplementation(new GeofenceOptions(), new FakePlatform(), new MemoryGeofenceStore());
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => api.GetMonitoredAsync(cts.Token));
    }
}
