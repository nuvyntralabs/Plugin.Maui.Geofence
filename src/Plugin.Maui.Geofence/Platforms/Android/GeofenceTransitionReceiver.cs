#if ANDROID
using Android.App;
using Android.Content;
using Android.Gms.Location;
using GmsGeofence = Android.Gms.Location.Geofence;

namespace Plugin.Maui.Geofence;

[BroadcastReceiver(Name = "plugin.maui.geofence.GeofenceTransitionReceiver", Enabled = true, Exported = true)]
[IntentFilter([Action])]
public sealed class GeofenceTransitionReceiver : BroadcastReceiver
{
    public const string Action = "plugin.maui.geofence.TRANSITION";

    public override void OnReceive(Context? context, Intent? intent)
    {
        if (intent is null)
            return;

        var ev = GeofencingEvent.FromIntent(intent);
        if (ev is null || ev.HasError)
            return;

        var kind = Map(ev.GeofenceTransition);
        var fences = ev.TriggeringGeofences;
        if (fences is null)
            return;

        foreach (var fence in fences)
        {
            if (fence?.RequestId is { } id && id.Length > 0)
                GeofenceTransitionBridge.Publish(kind, id);
        }
    }

    static GeofenceTransitionKind Map(int transition)
    {
        if (transition == GmsGeofence.GeofenceTransitionExit)
            return GeofenceTransitionKind.Exit;
        if (transition == GmsGeofence.GeofenceTransitionDwell)
            return GeofenceTransitionKind.Dwell;
        return GeofenceTransitionKind.Enter;
    }
}
#endif
