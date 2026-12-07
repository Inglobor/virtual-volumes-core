pushd .
cd .\Hosting\Server\
msbuild Package\Package.proj /t:PublishPackage /p:BuildConfiguration=Release 
popd