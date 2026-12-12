# Changelog

## 1.1.1

- Adds .NET 11. Multi-target libraries keep their existing frameworks and add net11. Single-target libraries are net11.


## 1.1.0

- Android uses Play Services `GeofencingClient` + `BroadcastReceiver` for enter / exit / dwell.
- Regions persist in app-private storage and are re-registered after process death.
- iOS `CLLocationManagerDelegate` raises enter / exit; dwell is a timer after enter.
- Missing location permission or Play services returns `Denied` / `NotSupported`.
- OS transitions queue until a `Transition` subscriber is attached so they are not dropped during startup.

## 1.0.3

- Catalog copy matches 1.0: Android is in-memory + `Raise()`; regions do not survive process death.

## 1.0.2

- Pack `nuget.png` as the NuGet gallery icon.

## 1.0.1

- README lists Android and iOS host permissions. Sample iOS `Info.plist` includes location usage strings.

## 1.0.0

- Circular geofence enter / exit / dwell (max 20 regions)
- `UseGeofence` registration
- Add / list / remove, Transitions, Dwell
- Sample app and `net10.0` unit tests
