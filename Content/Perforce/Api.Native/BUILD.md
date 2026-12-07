# How to build

## Windows

cmake -B build\Windows

cmake --build build\Windows --config Release
cmake --build build\Windows --config Debug

## Linux

cmake -B build/Linux/Release -DCMAKE_BUILD_TYPE=Release
cmake --build build/Linux/Release