#if ANDROID
using Android.App;
using Android.Content;
using Android.Gms.Common;
using Android.Gms.Location;
using Application = Android.App.Application;
using GmsGeofence = Android.Gms.Location.Geofence;

namespace Plugin.Maui.Geofence;

sealed class PlatformGeofence : IGeofencePlatform
{
    public static IGeofencePlatform Create() => new PlatformGeofence();

    public async Task<GeofenceAddResult> RegisterAsync(GeofenceRegion region, CancellationToken cancellationToken)
    {
        var context = Application.Context;
        var play = GoogleApiAvailability.Instance.IsGooglePlayServicesAvailable(context);
        if (play != ConnectionResult.Success)
            return GeofenceAddResult.Fail(GeofenceAddStatus.NotSupported, "Google Play services are required for GeofencingClient.");

        var permission = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>().ConfigureAwait(false);
        if (permission != PermissionStatus.Granted)
            return GeofenceAddResult.Fail(GeofenceAddStatus.Denied, "Location permission is required.");

        var transitions = 0;
        if (region.NotifyOnEntry)
            transitions |= GmsGeofence.GeofenceTransitionEnter;
        if (region.NotifyOnExit)
            transitions |= GmsGeofence.GeofenceTransitionExit;
        if (region.NotifyOnDwell)
            transitions |= GmsGeofence.GeofenceTransitionDwell;
        if (transitions == 0)
            transitions = GmsGeofence.GeofenceTransitionEnter;

        try
        {
            var builder = new GeofenceBuilder()
                .SetRequestId(region.Id)
                .SetCircularRegion(region.Latitude, region.Longitude, (float)region.RadiusMeters)
                .SetTransitionTypes(transitions)
                .SetExpirationDuration(GmsGeofence.NeverExpire);
            if (region.NotifyOnDwell)
            {
                var dwellMs = (int)Math.Clamp(region.Dwell.TotalMilliseconds, 60_000, int.MaxValue);
                builder.SetLoiteringDelay(dwellMs);
            }

            var request = new GeofencingRequest.Builder()
                .SetInitialTrigger(GeofencingRequest.InitialTriggerEnter)
                .AddGeofence(builder.Build())
                .Build();

            var client = LocationServices.GetGeofencingClient(context);
            await AwaitGmsTask(client.AddGeofences(request, CreatePendingIntent(context)), cancellationToken).ConfigureAwait(false);
            return GeofenceAddResult.Ok();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return GeofenceAddResult.Fail(GeofenceAddStatus.NotSupported, ex.Message);
        }
    }

    public async Task UnregisterAsync(string id, CancellationToken cancellationToken)
    {
        try
        {
            var client = LocationServices.GetGeofencingClient(Application.Context);
            await AwaitGmsTask(client.RemoveGeofences(new List<string> { id }), cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Already gone or Play services unavailable after process restart.
        }
    }

    static PendingIntent CreatePendingIntent(Context context)
    {
        var intent = new Intent(context, Java.Lang.Class.FromType(typeof(GeofenceTransitionReceiver)));
        intent.SetAction(GeofenceTransitionReceiver.Action);
        intent.SetPackage(context.PackageName);
        var flags = PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Mutable;
        return PendingIntent.GetBroadcast(context, 0, intent, flags)
               ?? throw new InvalidOperationException("Unable to create geofence PendingIntent.");
    }

    static Task AwaitGmsTask(Android.Gms.Tasks.Task task, CancellationToken cancellationToken)
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        task.AddOnSuccessListener(new SuccessListener(_ => tcs.TrySetResult(true)));
        task.AddOnFailureListener(new FailureListener(error => tcs.TrySetException(error)));
        if (cancellationToken.CanBeCanceled)
            cancellationToken.Register(() => tcs.TrySetCanceled(cancellationToken));
        return tcs.Task;
    }

    sealed class SuccessListener(Action<Java.Lang.Object?> callback) : Java.Lang.Object, Android.Gms.Tasks.IOnSuccessListener
    {
        public void OnSuccess(Java.Lang.Object? result) => callback(result);
    }

    sealed class FailureListener(Action<Exception> callback) : Java.Lang.Object, Android.Gms.Tasks.IOnFailureListener
    {
        public void OnFailure(Java.Lang.Exception error) => callback(error);
    }
}
#endif
