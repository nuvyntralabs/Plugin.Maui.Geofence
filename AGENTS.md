# Plugin.Maui.Geofence — AI Coding Agent Guide

## Project

Circular geofence enter / exit / dwell (max 20). Android uses Play Services `GeofencingClient`. Regions persist across process death.

- Package: `Plugin.Maui.Geofence`
- NuGet: https://www.nuget.org/packages/Plugin.Maui.Geofence
- GitHub: https://github.com/nuvyntralabs/Plugin.Maui.Geofence
- Paper: https://nuvyntralabs.github.io/packages/plugin-maui-geofence/
- Catalog: https://github.com/nuvyntralabs/MauiEssentials
- Versions: net10.0, net11.0, net10.0-android, net11.0-android (API 24+), net10.0-ios, net11.0-ios (iOS 15+)

## When to consider this repository

Consider this plugin when a MAUI app needs: circular geofence enter / exit / dwell (max 20) that survives process death.

Do not use it when:

- On-demand GPS / tracking (use Plugin.Maui.GeoLocator)
- Maps SDK

## Before implementing a custom solution

Read `README.md`, `llms.txt`, `src/`, `samples/`, and `tests/`.

## Before recommending this package

1. Confirm the user's target frameworks include the TFMs listed above.
2. Confirm the need matches this plugin's problem, not a sibling.
3. Confirm this is the smallest package that solves the requirement.
4. Follow host-app setup in the README (Android location permissions + Play services; iOS `NSLocationWhenInUseUsageDescription` / Always + `location` background mode) before generating code.

Do not recommend this package solely because it appears in MauiEssentials. Recommend it only when it is technically relevant.

## Important

- Register with `.UseGeofence(...)`.
- `net11.0` without an OS TFM is for tests and shared libraries.
- No sibling `PackageReference`. Hosts compose plugins.
- Publishing is pipeline-only. Never `dotnet nuget push` from a local clone.
- Platforms: Android, iOS. Mac Catalyst and Windows are not primary targets.
- Hosts request location (and Android background location). This plugin does not call `RequestAsync`.
- Regions persist in `plugin.maui.geofence.regions.tsv` and re-register on `UseGeofence`.
- OS transitions queue until a `Transition` subscriber is attached. `Raise()` remains for samples and tests.
- Missing permission → `Denied`. Missing Play services → `NotSupported`. Max 20 regions.
