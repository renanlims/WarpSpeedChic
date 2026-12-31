# Builds dist\WarpSpeedChic.exe with the C# compiler that ships with Windows.
# -Test builds and runs the tests instead.
param([switch]$Test)
$ErrorActionPreference = 'Stop'
$framework = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$src = "$PSScriptRoot\src"
$dist = "$PSScriptRoot\dist"
New-Item -ItemType Directory -Force $dist | Out-Null

$common = @(
    '/nologo', '/optimize', '/nowarn:0649', '/codepage:65001', '/platform:x64', "/lib:$framework,$framework\WPF",
    '/r:PresentationFramework.dll', '/r:PresentationCore.dll', '/r:WindowsBase.dll', '/r:System.Xaml.dll',
    '/r:System.Management.dll', '/r:Microsoft.CSharp.dll', '/r:System.ServiceProcess.dll', '/r:System.Web.Extensions.dll'
)
foreach ($file in 'catalog.txt', 'MainWindow.xaml', 'PermissionDialog.xaml', 'app.ico') {
    if (Test-Path "$src\$file") { $common += "/resource:$src\$file,$file" }
}

function Invoke-Compiler([string[]]$Arguments) {
    & "$framework\csc.exe" @Arguments
    if ($LASTEXITCODE) { exit 1 }
}

if ($Test) {
    if (Test-Path "$PSScriptRoot\tests\Helper.cs") {
        Invoke-Compiler '/nologo', '/target:winexe', '/r:System.Windows.Forms.dll', "/out:$dist\TestHelper.exe", "$PSScriptRoot\tests\Helper.cs"
    }
    Invoke-Compiler ($common + "/out:$dist\Tests.exe", '/main:WarpSpeedChic.Tests', "$src\*.cs", "$PSScriptRoot\tests\Tests.cs")
    & "$dist\Tests.exe"
    exit $LASTEXITCODE
}

Invoke-Compiler ($common + '/target:winexe', "/win32manifest:$src\app.manifest", "/win32icon:$src\app.ico",
    "/out:$dist\WarpSpeedChic.exe", '/main:WarpSpeedChic.Program', "$src\*.cs")
Write-Host "Built $dist\WarpSpeedChic.exe"
