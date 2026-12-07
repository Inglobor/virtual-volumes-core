set SOURCE_DIR=%1
set TARGET_DIR=%2
set LOGICAL_DIR_NAME=%3

rem Handle %LOGICAL_DIR_NAME%
echo Purifying %LOGICAL_DIR_NAME%

rd /s /q %TARGET_DIR%
xcopy /EIYH %SOURCE_DIR% %TARGET_DIR%

