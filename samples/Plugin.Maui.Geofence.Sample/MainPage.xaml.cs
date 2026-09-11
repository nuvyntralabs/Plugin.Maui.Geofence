using Plugin.Maui.Geofence;

namespace Plugin.Maui.Geofence.Sample;

public partial class MainPage : ContentPage
{
    readonly Label log = new();

    public MainPage()
    {
        InitializeComponent();
        Geofence.Current.Transition += (_, e) =>
            MainThread.BeginInvokeOnMainThread(() => log.Text = $"{e.Kind} {e.RegionId}\n{log.Text}");
        Root.Children.Add(new Button { Text = "Add depot @ current (or 0,0)", Command = new Command(async () => await Add()) });
        Root.Children.Add(new Button { Text = "Simulate enter", Command = new Command(() => Geofence.Current.Raise(GeofenceTransitionKind.Enter, "depot")) });
        Root.Children.Add(new Button { Text = "Simulate exit", Command = new Command(() => Geofence.Current.Raise(GeofenceTransitionKind.Exit, "depot")) });
        Root.Children.Add(new Button { Text = "List", Command = new Command(async () => log.Text = string.Join(", ", (await Geofence.Current.GetMonitoredAsync()).Select(r => r.Id))) });
        Root.Children.Add(new Button { Text = "Remove all", Command = new Command(async () => await Geofence.Current.RemoveAllAsync()) });
        Root.Children.Add(log);
    }

    async Task Add()
    {
        var location = await Geolocation.Default.GetLastKnownLocationAsync();
        var result = await Geofence.Current.AddAsync(new GeofenceRegion
        {
            Id = "depot",
            Latitude = location?.Latitude ?? 0,
            Longitude = location?.Longitude ?? 0,
            RadiusMeters = 150,
            NotifyOnEntry = true,
            NotifyOnExit = true,
            NotifyOnDwell = true,
            Dwell = TimeSpan.FromMinutes(5)
        });
        log.Text = $"{result.Status} {result.Message}";
    }
}
