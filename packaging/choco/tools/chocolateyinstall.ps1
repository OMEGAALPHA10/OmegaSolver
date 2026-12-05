# OmegaSolver - instalador Chocolatey (descarga el Setup oficial firmado del release)
$ErrorActionPreference = 'Stop'
$toolsDir = "$(Split-Path -Parent $MyInvocation.MyCommand.Definition)"
$url      = 'https://github.com/OmegaAlpha10/OmegaSolver/releases/download/v5.1.0/OmegaSolver-Setup-5.1.0.exe'
$checksum = 'F7D378C73691E72E3201E4AF6B8876ED9BF5B4321C9DD5C8BF4090E327AE4A5A'

$packageArgs = @{
  packageName   = $env:ChocolateyPackageName
  fileType      = 'exe'
  url           = $url
  softwareName  = 'OmegaSolver*'
  checksum      = $checksum
  checksumType  = 'sha256'
  silentArgs    = '/VERYSILENT /NORESTART /SUPPRESSMSGBOXES /SP-'
  validExitCodes= @(0, 3010, 1641)
}
Install-ChocolateyPackage @packageArgs
