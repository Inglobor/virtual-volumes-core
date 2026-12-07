rem Build everything that is to be packaged
msbuild Testing.csproj

rem Publish the package
msbuild Package/Package.proj /t:PublishPackage /p:BuildConfiguration=Release
msbuild Package/Package.proj /t:UploadSymbols
