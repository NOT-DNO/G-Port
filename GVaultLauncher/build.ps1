# Builds G-Port.exe with the C# compiler that is part of Windows. Nothing to install.
param([string]$Out, # another place for the exe, to test while G-Port is open
    [switch]$Tests) # with the self-tests: G-Port.exe --selftest folder
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$icon = Join-Path $here 'gport.ico'
if (-not $Out) { $Out = Join-Path $here 'G-Port.exe' }

if (-not (Test-Path $icon)) { & (Join-Path $here 'icon.ps1') -Out $icon } # delete gport.ico to have it drawn again

# The living pictures and the silk of the welcome screen are drawn by small programs for the graphics card. Windows can compile those too.
Add-Type -Namespace GVaultBuild -Name Shader -MemberDefinition '[System.Runtime.InteropServices.DllImport("d3dcompiler_47.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, PreserveSig = false)] public static extern void D3DCompileFromFile(string file, System.IntPtr defines, System.IntPtr include, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPStr)] string entry, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPStr)] string target, uint flags, uint flags2, out System.IntPtr code, System.IntPtr errors); [System.Runtime.InteropServices.DllImport("d3dcompiler_47.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, PreserveSig = false)] public static extern void D3DWriteBlobToFile(System.IntPtr blob, string file, bool overwrite);'
$effects = foreach ($name in 'Living', 'Satin', 'Water', 'Cloth') {
    $code = [IntPtr]::Zero
    $effect = Join-Path $env:TEMP "gvault-$PID-$name.ps"
    [GVaultBuild.Shader]::D3DCompileFromFile((Get-ChildItem "$here\src" -Recurse -Filter "$name.hlsl").FullName, [IntPtr]::Zero, [IntPtr]::Zero, 'main', 'ps_3_0', 32768, 0, [ref]$code, [IntPtr]::Zero)
    [GVaultBuild.Shader]::D3DWriteBlobToFile($code, $effect, $true)
    "/resource:$effect,$name.ps"
}
$effects = @($effects) + @(foreach ($name in 'Horizon', 'Classic', 'Sky', 'Tiles', 'Water') { # what is behind the settings of every theme
    $code = [IntPtr]::Zero
    $effect = Join-Path $env:TEMP "gvault-$PID-ground-$name.ps"
    [GVaultBuild.Shader]::D3DCompileFromFile("$here\src\Interface\Ground.hlsl", [IntPtr]::Zero, [IntPtr]::Zero, $name, 'ps_3_0', 32768, 0, [ref]$code, [IntPtr]::Zero)
    [GVaultBuild.Shader]::D3DWriteBlobToFile($code, $effect, $true)
    "/resource:$effect,Ground-$name.ps"
})

$refs = @('System.dll', 'System.Core.dll', 'System.Xml.dll', 'System.Security.dll', 'System.IO.Compression.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Web.Extensions.dll', 'System.Xaml.dll', 'System.Runtime.dll', 'System.Runtime.WindowsRuntime.dll', 'System.Runtime.InteropServices.WindowsRuntime.dll') | ForEach-Object { "/r:$fw\$_" }
$refs += @('WindowsBase.dll', 'PresentationCore.dll', 'PresentationFramework.dll') | ForEach-Object { "/r:$fw\WPF\$_" }
$refs += @('Windows.AI.winmd', 'Windows.Foundation.winmd', 'Windows.Graphics.winmd', 'Windows.Storage.winmd', 'Windows.ApplicationModel.winmd', 'Windows.Management.winmd', 'Windows.System.winmd') | ForEach-Object { "/r:$env:WINDIR\System32\WinMetadata\$_" }

# Ready-made profile logos: every picture in the folder "logos", square, 512 x 512 is best
$logos = @(Get-ChildItem (Join-Path $here 'logos') -File -ErrorAction SilentlyContinue | Where-Object { $_.Extension -match '^\.(png|jpe?g)$' } | ForEach-Object { "/resource:$($_.FullName),logo:$($_.BaseName -replace '[,;"]', '')" })

# What Windows shows of the file: its name and version, from src\App\Core.cs
$version = [regex]::Match([IO.File]::ReadAllText("$here\src\App\Core.cs"), 'Version = "([\d.]+)"').Groups[1].Value
if (-not $version) { throw 'No version in src\App\Core.cs' }
$info = Join-Path $env:TEMP "gvault-$PID-info.cs"
[IO.File]::WriteAllText($info, "using System.Reflection; [assembly: AssemblyTitle(`"G-Port`")] [assembly: AssemblyProduct(`"G-Port`")] [assembly: AssemblyCompany(`"G-Port`")] [assembly: AssemblyCopyright(`"$([char]0xA9) 2026 NOT-DNO, MIT License`")] [assembly: AssemblyVersion(`"$version.0`")] [assembly: AssemblyFileVersion(`"$version.0`")] [assembly: AssemblyInformationalVersion(`"$version`")]")

$more = if ($Tests) { '/define:TESTS', "$here\tests\*.cs" }
& "$fw\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /warn:3 "/out:$Out" "/win32icon:$icon" "/win32manifest:$here\app.manifest" $effects $logos $refs $more $info "/recurse:$here\src\*.cs"
$result = $LASTEXITCODE
Remove-Item (Join-Path $env:TEMP "gvault-$PID-*.ps"), $info
if ($result -ne 0) { Write-Host 'Build failed.'; exit 1 }
Write-Host "Built $Out"
