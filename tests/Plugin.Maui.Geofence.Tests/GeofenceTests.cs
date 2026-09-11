using Plugin.Maui.Geofence;

namespace Plugin.Maui.Geofence.Tests;

sealed class FakePlatform : IGeofencePlatform
{
    public List<string> Registered { get; } = [];
    public Task<GeofenceAddResult> RegisterAsync(GeofenceRegion region, CancellationToken cancellationToken)
    {
        Registered.Add(region.Id);
        return Task.FromResult(GeofenceAddResult.Ok());
    }
    public Task UnregisterAsync(string id, CancellationToken cancellationToken)
    {
        Registered.Remove(id);
        return Task.CompletedTask;
    }
}

public sealed class GeofenceTests
{
    [Fact]
    public async Task Add_list_remove_and_raise()
    {
        var api = new GeofenceImplementation(new GeofenceOptions(), new FakePlatform());
        var added = await api.AddAsync(new GeofenceRegion { Id = "depot", Latitude = 12.97, Longitude = 77.59, RadiusMeters = 150 });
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
        var api = new GeofenceImplementation(new GeofenceOptions { MaxRegions = 20 }, new FakePlatform());
        for (var i = 0; i < 20; i++)
            Assert.True((await api.AddAsync(new GeofenceRegion { Id = $"r{i}", Latitude = 1, Longitude = 1, RadiusMeters = 80 })).Succeeded);
        var extra = await api.AddAsync(new GeofenceRegion { Id = "r20", Latitude = 1, Longitude = 1, RadiusMeters = 80 });
        Assert.Equal(GeofenceAddStatus.LimitReached, extra.Status);
    }

    [Fact]
    public async Task Small_radius_and_empty_id_fail()
    {
        var api = new GeofenceImplementation(new GeofenceOptions { MinimumRadiusMeters = 50 }, new FakePlatform());
        Assert.Equal(GeofenceAddStatus.InvalidId, (await api.AddAsync(new GeofenceRegion { Id = "", RadiusMeters = 80 })).Status);
        Assert.Equal(GeofenceAddStatus.InvalidRadius, (await api.AddAsync(new GeofenceRegion { Id = "x", RadiusMeters = 10 })).Status);
    }
}
