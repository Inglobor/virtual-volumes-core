# VV InProc API Readme

_TODO_

## Building the NuGet package

`Api.InProc` uses shared base package, `Api.Common`, as a foundation. Together, these two tie a bunch of modules which are not exposed as dedicated packages at this time. To control package content and transitive behavior in build, the package uses explicit `nuspec` file defining the package content.

To build the package, run `Publish.bat /p:BuildConfiguration=Release` or equivalent of its internal `msbuild` invocation. Note that the packaging script currently has undocumented dependencies - on environment etc. - this is still TODO. TL;DR; the core call is something like `dotnet pack Api.InProc.csproj -c Release --no-build --no-restore -p:NuspecFile=...\Package.nuspec -p:NuspecBasePath=".\"`.