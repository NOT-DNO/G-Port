# Builds "G-Port Setup.exe": one offline file with the launcher inside.
# Needs the free llvm-mingw compiler (https://github.com/mstorsjo/llvm-mingw), unpacked to the folder below. Build the launcher first.
param([string]$Out, [string]$Compiler = (Join-Path $env:USERPROFILE 'llvm-mingw'),
    [switch]$Plain) # without the pictures of games in the folder art: the moving silk is behind every page
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$launcher = Join-Path (Split-Path -Parent $here) 'GVaultLauncher'
if (-not $Out) { $Out = Join-Path $here 'G-Port Setup.exe' }
$cxx = Join-Path $Compiler 'bin\x86_64-w64-mingw32-clang++.exe'
$rc = Join-Path $Compiler 'bin\x86_64-w64-mingw32-windres.exe'
if (-not (Test-Path $cxx)) { Write-Host "No compiler in $Compiler"; exit 1 }
$obj = Join-Path $env:TEMP "gport-setup-$PID"
New-Item -ItemType Directory $obj | Out-Null
try {
    # Shaders: compiled now, so the installer never has to. The silk is the launcher's own: GVaultLauncher\src\Welcome\Satin.hlsl
    Add-Type -Namespace GPortBuild -Name Shader -MemberDefinition '[System.Runtime.InteropServices.DllImport("d3dcompiler_47.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] public static extern int D3DCompileFromFile(string file, System.IntPtr defines, System.IntPtr include, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPStr)] string entry, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPStr)] string target, uint flags, uint flags2, out System.IntPtr code, out System.IntPtr errors); [System.Runtime.InteropServices.DllImport("d3dcompiler_47.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, PreserveSig = false)] public static extern void D3DWriteBlobToFile(System.IntPtr blob, string file, bool overwrite);'
    $inc = New-Object Text.StringBuilder
    foreach ($n in @('vsFull', 'vsFlip', 'psSatin', 'psMix', 'psDown', 'psBlur', 'psFinal', 'psFinalSilk', 'psFade') + (1..10 | ForEach-Object { "psP$_" })) {
        $code = [IntPtr]::Zero; $err = [IntPtr]::Zero
        $r = [GPortBuild.Shader]::D3DCompileFromFile("$here\src\posters.hlsl", [IntPtr]::Zero, [IntPtr]1, $n, $n.Substring(0, 2) + '_5_0', 32768, 0, [ref]$code, [ref]$err)
        if ($r -ne 0) { if ($err -ne [IntPtr]::Zero) { [GPortBuild.Shader]::D3DWriteBlobToFile($err, "$obj\err.txt", $true); Get-Content "$obj\err.txt" }; Write-Host "Shader $n failed."; exit 1 }
        [GPortBuild.Shader]::D3DWriteBlobToFile($code, "$obj\$n.cso", $true)
        [void]$inc.Append("static const BYTE ${n}_cso[] = {" + ([IO.File]::ReadAllBytes("$obj\$n.cso") -join ',') + "};`n")
    }
    [IO.File]::WriteAllText("$obj\shaders.inc", $inc.ToString())

    $version = [regex]::Match([IO.File]::ReadAllText("$launcher\src\App\Core.cs"), 'Version = "([\d.]+)"').Groups[1].Value
    $quad = ($version -replace '\.', ',') + ',0'
    Copy-Item "$launcher\gport.ico" "$obj\icon.ico"
    $manifest = '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><assembly xmlns="urn:schemas-microsoft-com:asm.v1" manifestVersion="1.0"><trustInfo xmlns="urn:schemas-microsoft-com:asm.v3"><security><requestedPrivileges><requestedExecutionLevel level="asInvoker" uiAccess="false"/></requestedPrivileges></security></trustInfo><dependency><dependentAssembly><assemblyIdentity type="win32" name="Microsoft.Windows.Common-Controls" version="6.0.0.0" processorArchitecture="*" publicKeyToken="6595b64144ccf1df" language="*"/></dependentAssembly></dependency><compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1"><application><supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}"/></application></compatibility></assembly>'
    [IO.File]::WriteAllText("$obj\app.manifest", $manifest)
    function Write-Rc($name, $title, $extra) {
        [IO.File]::WriteAllText("$obj\$name.rc", @"
1 ICON "icon.ico"
1 24 "app.manifest"
$extra
1 VERSIONINFO
FILEVERSION $quad
PRODUCTVERSION $quad
FILEOS 0x40004
FILETYPE 1
{
 BLOCK "StringFileInfo" { BLOCK "040904B0" { VALUE "FileDescription", "$title" VALUE "ProductName", "G-Port" VALUE "CompanyName", "G-Port" VALUE "FileVersion", "$version" VALUE "ProductVersion", "$version" } }
 BLOCK "VarFileInfo" { VALUE "Translation", 0x409, 1200 }
}
"@)
        Push-Location $obj
        try { & $rc "$name.rc" -o "$name.o"; if ($LASTEXITCODE -ne 0) { throw "Resources of $name failed" } } finally { Pop-Location }
    }
    $flags = '-std=c++17', '-O2', '-municode', '-mwindows', '-static', '-s', '-DUNICODE', '-D_UNICODE', '-DNOMINMAX', '-D_WIN32_WINNT=0x0A00', '-DNTDDI_VERSION=0x0A000006', '-Wall', '-Wno-missing-braces', '-Wno-misleading-indentation'

    Write-Rc 'uninstall' 'Remove G-Port' ''
    & $cxx @flags "$here\src\uninstall.cpp" "$obj\uninstall.o" -o "$obj\Uninstall.exe" -lcomctl32 -lole32 -luuid -lshell32 -ladvapi32
    if ($LASTEXITCODE -ne 0) { Write-Host 'Uninstaller failed.'; exit 1 }

    # The launcher's files, one after the other, each packed in pieces and with its checksum. G-Port.exe comes first; see setup.h
    Add-Type -TypeDefinition @'
using System; using System.IO; using System.Runtime.InteropServices;
public static class GPortPack
{
    [DllImport("cabinet.dll", SetLastError = true)] static extern bool CreateCompressor(uint kind, IntPtr none, out IntPtr h);
    [DllImport("cabinet.dll", SetLastError = true)] static extern bool Compress(IntPtr h, byte[] from, IntPtr n, byte[] to, IntPtr room, out IntPtr used);
    [DllImport("cabinet.dll")] static extern bool CloseCompressor(IntPtr h);
    public static byte[] Pack(byte[] d, bool split) // split: even bytes first, then the odd ones
    {
        const int BLOCK = 4 << 20; IntPtr h, used; if (!CreateCompressor(5, IntPtr.Zero, out h)) throw new Exception("No compressor"); // 5: LZMS
        MemoryStream all = new MemoryStream(); byte[] to = new byte[BLOCK + (1 << 20)];
        for (int at = 0; at < d.Length; at += BLOCK)
        {
            int n = Math.Min(BLOCK, d.Length - at), half = n / 2; byte[] b = new byte[n]; Array.Copy(d, at, b, 0, n);
            if (split) for (int i = 0; i < half; i++) { b[i] = d[at + i * 2]; b[half + i] = d[at + i * 2 + 1]; }
            if (!Compress(h, b, (IntPtr)n, to, (IntPtr)to.Length, out used)) throw new Exception("Packing failed");
            all.Write(BitConverter.GetBytes((uint)used), 0, 4); all.Write(to, 0, (int)used);
        }
        CloseCompressor(h); return all.ToArray();
    }
}
'@
    $files = @(@('G-Port.exe', "$launcher\G-Port.exe"), @('model\depth.onnx', "$launcher\model\depth.onnx"), @('model\upscale.onnx', "$launcher\model\upscale.onnx"), @('model\NOTICE.txt', "$launcher\model\NOTICE.txt"), @('README.md', "$launcher\README.md"), @('Uninstall.exe', "$obj\Uninstall.exe")) + @(Get-ChildItem "$launcher\music\*.m4a" | Sort-Object Name | ForEach-Object { , @("music\$($_.Name)", $_.FullName) }) # the songs of the menu; uninstall.cpp names them too
    $files += @(Get-ChildItem "$launcher\themes" -Recurse -File | Sort-Object FullName | ForEach-Object { , @($_.FullName.Substring($launcher.Length + 1), $_.FullName) }) # Shizuka Night: its pages, pictures and effects
    $w = New-Object IO.BinaryWriter ([IO.File]::Create("$obj\pack.bin"))
    $w.Write([Text.Encoding]::ASCII.GetBytes('GPK2')); $w.Write([uint32]$files.Count)
    $sha = [Security.Cryptography.SHA256]::Create()
    $data = foreach ($f in $files) { $b = [IO.File]::ReadAllBytes($f[1]); $n = [Text.Encoding]::UTF8.GetBytes($f[0]); $w.Write([uint16]$n.Length); $w.Write($n); $split = $f[0] -like '*.onnx'; $z = [GPortPack]::Pack($b, $split); $w.Write([uint64]$b.Length); $w.Write([uint64]$z.Length); $w.Write([byte][int]$split); $w.Write($sha.ComputeHash($b)); , $z }
    foreach ($b in $data) { $w.Write([byte[]]$b) }
    $w.Close()

    # The background pictures, in the order of their names; pictures.h has a line for each
    $art = @(if (-not $Plain) { Get-ChildItem "$here\art\*.jpg" | Sort-Object Name }); $items = 'PACK 10 "pack.bin"' + "`nLOGOSOUND 10 `"logo.wav`""; Copy-Item "$here\art\logo.wav" "$obj\logo.wav"
    for ($n = 1; $n -le $art.Count; $n++) { Copy-Item $art[$n - 1].FullName "$obj\art$n.jpg"; Copy-Item ([IO.Path]::ChangeExtension($art[$n - 1].FullName, 'png')) "$obj\map$n.png"; $items += "`nART$n 10 `"art$n.jpg`"`nMAP$n 10 `"map$n.png`""
        $two = "$here\art\layers\$($art[$n - 1].BaseName)" # a picture in two layers: the background without the hero, the hero, and where its clouds may flow
        if (Test-Path "$two.png") { Copy-Item "$two.jpg" "$obj\back$n.jpg"; Copy-Item "$two.png" "$obj\hero$n.png"; Copy-Item "$two.sky.png" "$obj\map$n.png"; $items += "`nBACK$n 10 `"back$n.jpg`"`nHERO$n 10 `"hero$n.png`"" } }
    Write-Rc 'setup' 'G-Port setup' $items
    & $cxx @flags "-DGPORT_VERSION=L`\`"$version`\`"" "-I$obj" "$here\src\main.cpp" "$obj\setup.o" -o $Out -ld3d11 -ldxgi -ld2d1 -ldwrite -ldcomp -lbcrypt -lwindowscodecs -lole32 -luuid -lshell32 -ladvapi32 -ldwmapi -lcabinet -lwinmm
    if ($LASTEXITCODE -ne 0) { Write-Host 'Installer failed.'; exit 1 }
    Write-Host "Built $Out ($([Math]::Round((Get-Item $Out).Length / 1MB, 1)) MB)"
}
finally { Remove-Item $obj -Recurse -Force }
