# VirtualVolumes.Api.Common

This package is a component of VirtualVolumes suite and provides common types used by packages implementing additional features, such as platform-specific mount adapters or client interop packages.


## Building NuGet package

This package ties together a bunch of modules which are not exposed as dedicated packages at this time. To control package content and transitive behavior in build, there are some "special" steps needed when packaging for NuGet:
1. Build using `dotnet build ...`
2. Package using `dotnet pack --no-build -p:BuildingPackage=true ...`