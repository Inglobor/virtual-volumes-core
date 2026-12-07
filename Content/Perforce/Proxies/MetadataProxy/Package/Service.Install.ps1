$installDir = $PSScriptRoot + '\..'

Write-Host 'Installing service from directory' $installDir

New-Service -Name WW.VV.Content.Perforce.Proxies.MetadataProxy -BinaryPathName "$installDir\WW.VV.Content.Perforce.Proxies.MetadataProxy.exe --contentRoot $installDir" -Credential "LocalSystem" -Description "This service provides access to P4 server content metadata" -DisplayName "Virtual volume Perforce metadata proxy" -StartupType Automatic
Start-Service -Name WW.VV.Content.Perforce.Proxies.MetadataProxy