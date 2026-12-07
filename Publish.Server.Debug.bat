pushd .
cd .\Hosting\Server\
msbuild Package\Package.proj /t:PublishPackage /p:BuildConfiguration=Debug 
popd