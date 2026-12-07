pushd .
cd .\Content\Perforce\Proxies\MetadataProxy\
msbuild Package\Package.proj /t:PublishPackage /p:BuildConfiguration=Release
popd