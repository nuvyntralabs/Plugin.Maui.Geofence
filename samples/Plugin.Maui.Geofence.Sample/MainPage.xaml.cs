using System.Globalization;
using Plugin.Maui.Geofence;

namespace Plugin.Maui.Geofence.Sample;

public partial class MainPage : ContentPage
{
    readonly Entry lat = new() { Placeholder = "Latitude", Keyboard = Keyboard.Numeric };
    readonly Entry lon = new() { Placeholder = "Longitude", Keyboard = Keyboard.Numeric };
    readonly Entry radius = new() { Placeholder = "Radius meters (150)", Keyboard = Keyboard.Numeric, Text = "150" };
    readonly Label log = new() { LineBreakMode = LineBreakMode.WordWrap };

    public MainPage()
    {
        InitializeComponent();
        Geofence.Current.Transition += (_, e) =>
            MainThread.BeginInvokeOnMainThread(() => log.Text = $"{e.Kind} {e.RegionId}\n{log.Text}");
        Root.Children.Add(new Button { Text = "Request location", Command = new Command(async () => await RequestLocation()) });
#if ANDROID
        Root.Children.Add(new Button { Text = "Request background location", Command = new Command(async () => await RequestBackground()) });
#endif
        Root.Children.Add(lat);
        Root.Children.Add(lon);
        Root.Children.Add(radius);
        Root.Children.Add(new Button { Text = "Add depot @ current (or 0,0)", Command = new Command(async () => await Add(useTyped: false)) });
        Root.Children.Add(new Button { Text = "Add depot @ typed lat/lon", Command = new Command(async () => await Add(useTyped: true)) });
        Root.Children.Add(new Button { Text = "Simulate enter", Command = new Command(() => Geofence.Current.Raise(GeofenceTransitionKind.Enter, "depot")) });
        Root.Children.Add(new Button { Text = "Simulate exit", Command = new Command(() => Geofence.Current.Raise(GeofenceTransitionKind.Exit, "depot")) });
        Root.Children.Add(new Button { Text = "Simulate dwell", Command = new Command(() => Geofence.Current.Raise(GeofenceTransitionKind.Dwell, "depot")) });
        Root.Children.Add(new Button { Text = "List persisted regions", Command = new Command(async () => await List()) });
        Root.Children.Add(new Button { Text = "Remove all", Command = new Command(async () => { await Geofence.Current.RemoveAllAsync(); log.Text = "removed"; }) });
        Root.Children.Add(log);
        _ = List();
    }

    async Task RequestLocation()
    {
        var status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
        log.Text = $"location {status}";
    }

#if ANDROID
    async Task RequestBackground()
    {
        var status = await Permissions.RequestAsync<Permissions.LocationAlways>();
        log.Text = $"background location {status}";
    }
#endif

    async Task Add(bool useTyped)
    {
        double latitude;
        double longitude;
        if (useTyped)
        {
            if (!double.TryParse(lat.Text, CultureInfo.InvariantCulture, out latitude)
                || !double.TryParse(lon.Text, CultureInfo.InvariantCulture, out longitude))
            {
                log.Text = "Typed lat/lon is required.";
                return;
            }
        }
        else
        {
            var location = await Geolocation.Default.GetLastKnownLocationAsync();
            latitude = location?.Latitude ?? 0;
            longitude = location?.Longitude ?? 0;
            lat.Text = latitude.ToString(CultureInfo.InvariantCulture);
            lon.Text = longitude.ToString(CultureInfo.InvariantCulture);
        }

        if (!double.TryParse(radius.Text, CultureInfo.InvariantCulture, out var meters) || meters <= 0)
            meters = 150;

        var result = await Geofence.Current.AddAsync(new GeofenceRegion
        {
            Id = "depot",
            Latitude = latitude,
            Longitude = longitude,
            RadiusMeters = meters,
            NotifyOnEntry = true,
            NotifyOnExit = true,
            NotifyOnDwell = true,
            Dwell = TimeSpan.FromMinutes(5)
        });
        log.Text = result.Succeeded
            ? $"{result.Status} {latitude:F5},{longitude:F5} r={meters} (persists across process death)"
            : $"{result.Status} {result.Message}";
    }

    async Task List()
    {
        var regions = await Geofence.Current.GetMonitoredAsync();
        log.Text = regions.Count == 0
            ? "no persisted regions"
            : string.Join('\n', regions.Select(r => $"{r.Id} {r.Latitude:F5},{r.Longitude:F5} r={r.RadiusMeters}"));
    }
}
