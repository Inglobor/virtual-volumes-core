msbuild Api.Common.csproj  /p:Configuration=Release 

msbuild Package/Package.proj /t:PublishPackage /p:BuildConfiguration=Release 
msbuild Package/Package.proj /t:UploadSymbols /p:BuildConfiguration=Release 
