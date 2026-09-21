using System.Collections.Concurrent;
using System.Globalization;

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

public interface IGeofenceStore
{
    IReadOnlyList<GeofenceRegion> Load();
    void Save(IReadOnlyList<GeofenceRegion> regions);
}

public sealed class MemoryGeofenceStore : IGeofenceStore
{
    readonly List<GeofenceRegion> regions = [];
    public IReadOnlyList<GeofenceRegion> Load() => regions.ToList();
    public void Save(IReadOnlyList<GeofenceRegion> value)
    {
        regions.Clear();
        regions.AddRange(value);
    }
}

public sealed class FileGeofenceStore : IGeofenceStore
{
    readonly string path;

    public FileGeofenceStore(string? path = null) =>
        this.path = path ?? DefaultPath();

    public IReadOnlyList<GeofenceRegion> Load()
    {
        try
        {
            if (!File.Exists(path))
                return [];
            var list = new List<GeofenceRegion>();
            foreach (var line in File.ReadAllLines(path))
            {
                if (TryParse(line, out var region))
                    list.Add(region);
            }
            return list;
        }
        catch
        {
            return [];
        }
    }

    public void Save(IReadOnlyList<GeofenceRegion> regions)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        File.WriteAllLines(path, regions.Select(Format));
    }

    static string Format(GeofenceRegion region) =>
        string.Join('\t',
            region.Id.Replace('\t', ' '),
            region.Latitude.ToString(CultureInfo.InvariantCulture),
            region.Longitude.ToString(CultureInfo.InvariantCulture),
            region.RadiusMeters.ToString(CultureInfo.InvariantCulture),
            region.NotifyOnEntry ? "1" : "0",
            region.NotifyOnExit ? "1" : "0",
            region.NotifyOnDwell ? "1" : "0",
            ((long)region.Dwell.TotalMilliseconds).ToString(CultureInfo.InvariantCulture));

    static bool TryParse(string line, out GeofenceRegion region)
    {
        region = new GeofenceRegion();
        var parts = line.Split('\t');
        if (parts.Length < 8)
            return false;
        if (!double.TryParse(parts[1], CultureInfo.InvariantCulture, out var lat))
            return false;
        if (!double.TryParse(parts[2], CultureInfo.InvariantCulture, out var lon))
            return false;
        if (!double.TryParse(parts[3], CultureInfo.InvariantCulture, out var radius))
            return false;
        if (!long.TryParse(parts[7], CultureInfo.InvariantCulture, out var dwellMs))
            return false;
        region = new GeofenceRegion
        {
            Id = parts[0],
            Latitude = lat,
            Longitude = lon,
            RadiusMeters = radius,
            NotifyOnEntry = parts[4] == "1",
            NotifyOnExit = parts[5] == "1",
            NotifyOnDwell = parts[6] == "1",
            Dwell = TimeSpan.FromMilliseconds(dwellMs)
        };
        return !string.IsNullOrWhiteSpace(region.Id);
    }

    static string DefaultPath()
    {
        try
        {
            return Path.Combine(FileSystem.AppDataDirectory, "plugin.maui.geofence.regions.tsv");
        }
        catch
        {
            return Path.Combine(Path.GetTempPath(), "plugin.maui.geofence.regions.tsv");
        }
    }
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
    internal static IGeofence? TryCurrent => current;

    public static IGeofence Create(GeofenceOptions? options = null, IGeofencePlatform? platform = null, IGeofenceStore? store = null)
    {
        var instance = new GeofenceImplementation(
            options ?? new GeofenceOptions(),
            platform ?? PlatformGeofence.Create(),
            store ?? new FileGeofenceStore());
        SetDefault(instance);
        _ = instance.Restore();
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

internal static class GeofenceTransitionBridge
{
    static readonly ConcurrentQueue<GeofenceTransitionEventArgs> Pending = new();

    public static void Publish(GeofenceTransitionKind kind, string regionId)
    {
        var args = new GeofenceTransitionEventArgs { Kind = kind, RegionId = regionId };
        if (Geofence.TryCurrent is GeofenceImplementation current && current.HasTransitionListeners)
            current.Raise(kind, regionId);
        else
            Pending.Enqueue(args);
    }

    public static void Flush(IGeofence target)
    {
        while (Pending.TryDequeue(out var args))
            target.Raise(args.Kind, args.RegionId);
    }
}

sealed class GeofenceImplementation : IGeofence
{
    readonly GeofenceOptions options;
    readonly IGeofencePlatform platform;
    readonly IGeofenceStore store;
    readonly Dictionary<string, GeofenceRegion> regions = new(StringComparer.Ordinal);
    readonly object gate = new();

    public GeofenceImplementation(GeofenceOptions options, IGeofencePlatform platform, IGeofenceStore? store = null)
    {
        this.options = options;
        this.platform = platform;
        this.store = store ?? new MemoryGeofenceStore();
    }

    EventHandler<GeofenceTransitionEventArgs>? transition;
    public event EventHandler<GeofenceTransitionEventArgs>? Transition
    {
        add
        {
            transition += value;
            GeofenceTransitionBridge.Flush(this);
        }
        remove => transition -= value;
    }

    internal bool HasTransitionListeners => transition is not null;

    internal Task Restore()
    {
        lock (gate)
        {
            regions.Clear();
            foreach (var region in store.Load())
            {
                if (!string.IsNullOrWhiteSpace(region.Id))
                    regions[region.Id] = region;
            }
        }

        return RegisterPersistedAsync();
    }

    async Task RegisterPersistedAsync()
    {
        GeofenceRegion[] snapshot;
        lock (gate)
            snapshot = regions.Values.ToArray();
        foreach (var region in snapshot)
        {
            try
            {
                await platform.RegisterAsync(region, CancellationToken.None).ConfigureAwait(false);
            }
            catch
            {
                // Keep the persisted list; the host can Add again after granting permission.
            }
        }
    }

    public async Task<GeofenceAddResult> AddAsync(GeofenceRegion region, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(region);
        if (string.IsNullOrWhiteSpace(region.Id))
            return GeofenceAddResult.Fail(GeofenceAddStatus.InvalidId, "Id is required.");
        if (region.RadiusMeters <= 0)
            region.RadiusMeters = options.DefaultRadiusMeters;
        if (region.RadiusMeters < options.MinimumRadiusMeters)
            return GeofenceAddResult.Fail(GeofenceAddStatus.InvalidRadius, $"Radius must be at least {options.MinimumRadiusMeters}m.");

        lock (gate)
        {
            if (!regions.ContainsKey(region.Id) && regions.Count >= options.MaxRegions)
                return GeofenceAddResult.Fail(GeofenceAddStatus.LimitReached, $"At most {options.MaxRegions} regions.");
        }

        var result = await platform.RegisterAsync(region, cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded)
            return result;

        lock (gate)
        {
            regions[region.Id] = region;
            Persist();
        }

        return GeofenceAddResult.Ok();
    }

    public async Task RemoveAsync(string id, CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            regions.Remove(id);
            Persist();
        }

        await platform.UnregisterAsync(id, cancellationToken).ConfigureAwait(false);
    }

    public async Task RemoveAllAsync(CancellationToken cancellationToken = default)
    {
        string[] ids;
        lock (gate)
            ids = regions.Keys.ToArray();
        foreach (var id in ids)
            await RemoveAsync(id, cancellationToken).ConfigureAwait(false);
    }

    public Task<IReadOnlyList<GeofenceRegion>> GetMonitoredAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
            return Task.FromResult<IReadOnlyList<GeofenceRegion>>(regions.Values.ToList());
    }

    public void Raise(GeofenceTransitionKind kind, string regionId) =>
        transition?.Invoke(this, new GeofenceTransitionEventArgs { Kind = kind, RegionId = regionId });

    void Persist() => store.Save(regions.Values.ToList());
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
