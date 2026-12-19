$ErrorActionPreference = 'Stop'

$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\dependencies\AzurLuaModLoader'))
$settingsPath = Join-Path $root 'settings.json'
if (-not (Test-Path -LiteralPath $settingsPath -PathType Leaf)) { throw "AzurLua settings were not found: $settingsPath" }
$settings = Get-Content -LiteralPath $settingsPath -Raw -Encoding UTF8 | ConvertFrom-Json
$gameExe = [string]$settings.Game
if (-not $gameExe) { throw 'AzurLua settings do not contain a game executable path.' }
$gameDir = Split-Path -Parent $gameExe
$bootstrap = Join-Path $gameDir 'azurlua-bootstrap.ini'
$proxy = Join-Path $gameDir 'xinput1_4.dll'
$logs = Join-Path $root 'logs'
$state = Join-Path $root 'state'

Add-Type -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode, SetLastError=true)]
public static extern uint GetPrivateProfileString(string section, string key, string fallback, System.Text.StringBuilder value, uint size, string file);
'@ -Name KiboIniReader -Namespace KiboDetector

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class KiboModuleSnapshot {
    const uint SNAPMODULE=0x00000008, SNAPMODULE32=0x00000010;
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    public struct Entry {
        public uint size, moduleId, processId, globalUse, processUse;
        public IntPtr baseAddress; public uint baseSize; public IntPtr module;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=256)] public string name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=260)] public string path;
    }
    [DllImport("kernel32.dll", SetLastError=true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool Module32FirstW(IntPtr snapshot, ref Entry entry);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool Module32NextW(IntPtr snapshot, ref Entry entry);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool CloseHandle(IntPtr handle);
    public static string Read(uint pid) {
        IntPtr snapshot=CreateToolhelp32Snapshot(SNAPMODULE|SNAPMODULE32,pid);
        if(snapshot==new IntPtr(-1)) return "SNAPSHOT_ERROR="+Marshal.GetLastWin32Error();
        try {
            Entry entry=new Entry(); entry.size=(uint)Marshal.SizeOf(typeof(Entry));
            if(!Module32FirstW(snapshot,ref entry)) return "FIRST_ERROR="+Marshal.GetLastWin32Error();
            StringBuilder result=new StringBuilder(); int count=0;
            do { result.AppendLine(entry.name+" | "+entry.path); count++; entry.size=(uint)Marshal.SizeOf(typeof(Entry)); }
            while(Module32NextW(snapshot,ref entry));
            return "MODULE_COUNT="+count+Environment.NewLine+result.ToString();
        } finally { CloseHandle(snapshot); }
    }
}
'@

function Read-LoaderValue([string]$Key) {
    $value = [System.Text.StringBuilder]::new(32768)
    [void][KiboDetector.KiboIniReader]::GetPrivateProfileString('Loader', $Key, '', $value, [uint32]$value.Capacity, $bootstrap)
    return $value.ToString()
}

Write-Output '=== JP runtime diagnostic (read-only) ==='
Write-Output "Game EXE: $gameExe"
Write-Output "Game exists: $(Test-Path -LiteralPath $gameExe)"
Write-Output "Bootstrap exists: $(Test-Path -LiteralPath $bootstrap)"
Write-Output "XInput proxy exists: $(Test-Path -LiteralPath $proxy)"

if (Test-Path -LiteralPath $bootstrap) {
    foreach ($key in 'Enabled','Game','Library','LogDirectory','DelayMs') {
        Write-Output ("Bootstrap {0}: {1}" -f $key, (Read-LoaderValue $key))
    }
}

$processes = @(Get-Process -Name 'AzurPromiliaJP' -ErrorAction SilentlyContinue)
if ($processes.Count -eq 0) {
    Write-Output 'Game process: not running'
} else {
    foreach ($process in $processes) {
        Write-Output ("Game process: PID={0}, Started={1}" -f $process.Id, $process.StartTime)
        try {
            $modules = $process.Modules
            if ($null -eq $modules) {
                Write-Output 'Loaded module query: Windows/.NET returned no module list; proxy load cannot be confirmed'
            } else {
                $matches = @($modules | Where-Object { $_.ModuleName -match '^(xinput1_[34]|AzurLuaHost)\.dll$' })
                if ($matches.Count -eq 0) {
                    Write-Output ("Loaded bootstrap/runtime modules: no match among {0} visible modules" -f $modules.Count)
                } else {
                    foreach ($module in $matches) { Write-Output ("Loaded module: {0}" -f $module.FileName) }
                }
            }
        } catch {
            Write-Output ("Loaded module query: unavailable ({0})" -f $_.Exception.Message)
        }
        try {
            $snapshot = [KiboModuleSnapshot]::Read([uint32]$process.Id)
            if ($snapshot -match '^SNAPSHOT_ERROR=5') {
                Write-Output 'Toolhelp module snapshot: access denied (Win32 5)'
            } else {
                Write-Output "Toolhelp module snapshot:`n$snapshot"
            }
        } catch {
            Write-Output ("Toolhelp module snapshot: unavailable ({0})" -f $_.Exception.Message)
        }
    }
}

if ((Test-Path -LiteralPath $proxy) -and (Test-Path -LiteralPath (Join-Path $root 'install-manifest.json'))) {
    $manifest = Get-Content -LiteralPath (Join-Path $root 'install-manifest.json') -Raw | ConvertFrom-Json
    $owned = $manifest.ownership | Where-Object { $_.path -ieq $proxy } | Select-Object -First 1
    if ($owned) {
        $actual = (Get-FileHash -LiteralPath $proxy -Algorithm SHA256).Hash
        Write-Output ("Proxy matches installation manifest: {0}" -f ($actual -ieq $owned.installed_sha256))
    }
}

foreach ($folder in @($logs, $state)) {
    Write-Output "Folder: $folder"
    if (-not (Test-Path -LiteralPath $folder)) {
        Write-Output '  missing'
        continue
    }
    $files = @(Get-ChildItem -LiteralPath $folder -File -Recurse -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 12)
    if ($files.Count -eq 0) { Write-Output '  empty'; continue }
    foreach ($file in $files) {
        Write-Output ("  {0} | {1} bytes | {2}" -f $file.FullName, $file.Length, $file.LastWriteTime)
        if ($file.Extension -eq '.log' -or $file.Name -match 'heartbeat|status') {
            Get-Content -LiteralPath $file.FullName -Tail 12 -ErrorAction SilentlyContinue |
                ForEach-Object { Write-Output ("    {0}" -f $_) }
        }
    }
}

Write-Output '=== End diagnostic ==='
