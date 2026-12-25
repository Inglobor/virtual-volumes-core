msbuild Api.InProc.csproj %*

msbuild Package/Package.proj /t:PublishPackage %*
msbuild Package/Package.proj /t:UploadSymbols %*
