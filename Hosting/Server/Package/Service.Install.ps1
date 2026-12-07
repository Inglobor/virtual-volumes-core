$installDir = $PSScriptRoot + '\..'

Write-Host 'Installing service from directory'$installDir

New-Service -Name WW.VV.Hosting.Server -BinaryPathName "$installDir\WW.VV.Hosting.Server.exe --contentRoot $installDir" -Credential "LocalSystem" -Description "This service hosts virtual volumes as requested by client applications" -DisplayName "Virtual volume host service" -StartupType Automatic
Start-Service -Name WW.VV.Hosting.Server