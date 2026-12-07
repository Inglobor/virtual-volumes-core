@echo off

set SOURCE_ROOT_DIR="c:\git-sdk-64-new - Copy\"
set TARGET_ROOT_DIR="c:\git-sdk-64-new\"

rem TODO: Use %1 if defined

echo HACK! TODO Fix me!

call c:\tmp\purify-folder.bat %SOURCE_ROOT_DIR%mingw64\libexec\git-core\ %TARGET_ROOT_DIR%mingw64\libexec\git-core\ /mingw64/libexec/git-core/
call c:\tmp\purify-folder.bat %SOURCE_ROOT_DIR%mingw64\bin\ %TARGET_ROOT_DIR%mingw64\bin\ /mingw64/bin/
call c:\tmp\purify-folder.bat %SOURCE_ROOT_DIR%usr\src\git\ %TARGET_ROOT_DIR%usr\src\git\ /usr/src/git/
call c:\tmp\purify-folder.bat %SOURCE_ROOT_DIR%usr\src\build-extra\ %TARGET_ROOT_DIR%usr\src\build-extra\ /usr/scr/build-extra

rem Handle /var/cache/pacman/pkg/
echo Purifying /var/cache/pacman/pkg/

rd /s /q %TARGET_ROOT_DIR%var\cache\pacman\pkg\ 





