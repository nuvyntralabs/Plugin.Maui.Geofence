using Microsoft.Extensions.Logging;
using Plugin.Maui.Geofence;

namespace Plugin.Maui.Geofence.Sample;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.Services.AddSingleton<MainPage>();
        builder.UseMauiApp<App>()
            .UseGeofence(o => { o.MaxRegions = 20; o.MinimumRadiusMeters = 50; });
#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }
}
