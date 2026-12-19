# AzurLua Simple Manager
# Independent, Windows-only UI for the existing AzurLua installation format.
# It does not install or replace the AzurLua runtime.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.Windows.Forms.Application]::EnableVisualStyles()

$script:Root = ''
$script:Settings = $null
$script:Grid = $null
$script:StatusBox = $null
$script:RootBox = $null
$script:GameBox = $null
$script:LauncherBox = $null
$script:Form = $null

function Show-Error([string]$Message) {
    [void][System.Windows.Forms.MessageBox]::Show($script:Form, $Message, 'AzurLua Simple Manager', 'OK', 'Error')
}

function Read-Settings([string]$Root) {
    $path = Join-Path $Root 'settings.json'
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { return $null }
    return (Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json)
}

function Test-Install([string]$Root) {
    return (Test-Path -LiteralPath (Join-Path $Root 'settings.json') -PathType Leaf) -and
           (Test-Path -LiteralPath (Join-Path $Root 'mods') -PathType Container)
}

function Get-IniEnabled([string]$Root) {
    $values = @{}
    $path = Join-Path $Root 'enabled.ini'
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { return $values }
    $active = $false
    $reader = New-Object System.IO.StreamReader($path, [System.Text.Encoding]::UTF8, $true)
    try { $iniText = $reader.ReadToEnd() } finally { $reader.Dispose() }
    foreach ($line in ($iniText -split "`r?`n")) {
        $trimmed = $line.Trim()
        if ($trimmed -match '^\[(.+)\]$') { $active = $Matches[1] -ieq 'mods'; continue }
        if ($active -and $trimmed -match '^([a-zA-Z0-9._-]+)\s*=\s*([01])$') {
            $values[$Matches[1]] = $Matches[2] -eq '1'
        }
    }
    return $values
}

function Get-ModInfo([string]$Directory) {
    $manifest = Join-Path $Directory 'mod.ini'
    if (-not (Test-Path -LiteralPath $manifest -PathType Leaf)) { return $null }
    $values = @{}
    $inMod = $false
    foreach ($line in [IO.File]::ReadAllLines($manifest, [Text.Encoding]::UTF8)) {
        $text = $line.Trim()
        if ($text -match '^\[(.+)\]$') { $inMod = $Matches[1] -ieq 'mod'; continue }
        if ($inMod -and $text -match '^([^=]+)=(.*)$') { $values[$Matches[1].Trim().ToLowerInvariant()] = $Matches[2].Trim() }
    }
    if (-not $values.ContainsKey('id') -or $values['id'] -notmatch '^[a-z0-9][a-z0-9._-]{0,95}$') { return $null }
    $displayName = if ($values['name']) { [string]$values['name'] } else { [string]$values['id'] }
    if ($displayName -notmatch '^[\x20-\x7E]+$') { $displayName = [string]$values['id'] }
    $version = [string]$values['version']
    if ($version -notmatch '^[\x20-\x7E]*$') { $version = 'Unknown' }
    return [pscustomobject]@{
        Id = [string]$values['id']; Name = $displayName; Version = $version
        Entry = [string]$values['entry']; Directory = $Directory
    }
}

function Get-RuntimeLabel([string]$Id, $Runtime) {
    if ($null -eq $Runtime -or $null -eq $Runtime.mods) { return 'Not reported' }
    $entry = $Runtime.mods | Where-Object { $_.id -eq $Id } | Select-Object -First 1
    if ($null -eq $entry) { return 'Not loaded' }
    $state = [string]$entry.state
    if ($state -notmatch '^[\x20-\x7E]+$') { return 'Status available in runtime logs' }
    if ($state -eq 'failed' -and $entry.message) { return 'Failed (see runtime logs)' }
    return $state
}

function Refresh-View {
    $root = $script:RootBox.Text.Trim()
    if (-not (Test-Install $root)) { throw 'Select an AzurLua installation folder that contains settings.json and a mods folder.' }
    $script:Root = [IO.Path]::GetFullPath($root)
    $script:Settings = Read-Settings $script:Root
    if ($null -eq $script:Settings) { throw 'The AzurLua settings file could not be read.' }
    if ($null -eq $script:Settings.Enabled) { $script:Settings | Add-Member -NotePropertyName Enabled -NotePropertyValue ([pscustomobject]@{}) }
    $script:GameBox.Text = [string]$script:Settings.Game
    $script:LauncherBox.Text = [string]$script:Settings.Launcher
    $runtime = $null
    $statusPath = Join-Path $script:Root 'status.json'
    if (Test-Path -LiteralPath $statusPath -PathType Leaf) {
        try { $runtime = Get-Content -LiteralPath $statusPath -Raw -Encoding UTF8 | ConvertFrom-Json } catch {}
    }
    $script:Grid.Rows.Clear()
    $modsPath = Join-Path $script:Root 'mods'
    $ini = Get-IniEnabled $script:Root
    foreach ($directory in (Get-ChildItem -LiteralPath $modsPath -Directory | Sort-Object Name)) {
        $mod = Get-ModInfo $directory.FullName
        if ($null -eq $mod) { continue }
        $enabled = $false
        $configured = $script:Settings.Enabled.PSObject.Properties[$mod.Id]
        if ($null -ne $configured) { $enabled = [bool]$configured.Value }
        else {
            if ($ini.ContainsKey($mod.Id)) { $enabled = [bool]$ini[$mod.Id] }
        }
        $index = $script:Grid.Rows.Add($enabled, $mod.Name, $mod.Version, $mod.Id, (Get-RuntimeLabel $mod.Id $runtime))
        $script:Grid.Rows[$index].Tag = $mod
    }
    $runtimeName = if ($null -ne $runtime) { [string]$runtime.runtime } else { 'No runtime status file' }
    if ($runtimeName -notmatch '^[\x20-\x7E]+$') { $runtimeName = 'Status available in runtime logs' }
    $pidText = if ($null -ne $runtime -and $runtime.pid) { ' (PID ' + $runtime.pid + ')' } else { '' }
    $script:StatusBox.Text = "Runtime: $runtimeName$pidText`r`nMods listed: $($script:Grid.Rows.Count)`r`nState folder: $(Join-Path $script:Root 'state')"
}

function Save-Paths {
    if (-not (Test-Install $script:RootBox.Text.Trim())) { throw 'Select a valid AzurLua installation folder first.' }
    $script:Root = [IO.Path]::GetFullPath($script:RootBox.Text.Trim())
    $script:Settings = Read-Settings $script:Root
    $script:Settings.Game = $script:GameBox.Text.Trim()
    $script:Settings.Launcher = $script:LauncherBox.Text.Trim()
    $json = ConvertTo-Json -InputObject $script:Settings -Depth 50
    [IO.File]::WriteAllText((Join-Path $script:Root 'settings.json'), $json + [Environment]::NewLine, (New-Object System.Text.UTF8Encoding($false)))
    Refresh-View
    [void][System.Windows.Forms.MessageBox]::Show($script:Form, 'Game and launcher paths saved.', 'Saved', 'OK', 'Information')
}

function Save-ModStates {
    [void]$script:Grid.EndEdit()
    $settingsPath = Join-Path $script:Root 'settings.json'
    $script:Settings = Read-Settings $script:Root
    if ($null -eq $script:Settings.Enabled) { $script:Settings | Add-Member -NotePropertyName Enabled -NotePropertyValue ([pscustomobject]@{}) }
    $enabled = Get-IniEnabled $script:Root
    foreach ($property in $script:Settings.Enabled.PSObject.Properties) {
        if (-not $enabled.ContainsKey($property.Name)) { $enabled[$property.Name] = [bool]$property.Value }
    }
    foreach ($row in $script:Grid.Rows) {
        if ($null -eq $row.Tag) { continue }
        $mod = $row.Tag
        $value = [bool]$row.Cells[0].Value
        $property = $script:Settings.Enabled.PSObject.Properties[$mod.Id]
        if ($null -eq $property) { $script:Settings.Enabled | Add-Member -NotePropertyName $mod.Id -NotePropertyValue $value }
        else { $property.Value = $value }
        $enabled[$mod.Id] = $value
    }
    $json = ConvertTo-Json -InputObject $script:Settings -Depth 50
    [IO.File]::WriteAllText($settingsPath, $json + [Environment]::NewLine, (New-Object System.Text.UTF8Encoding($false)))
    $lines = @('[mods]') + @($enabled.Keys | Sort-Object | ForEach-Object { $_ + '=' + $(if ($enabled[$_]) { '1' } else { '0' }) })
    [IO.File]::WriteAllLines((Join-Path $script:Root 'enabled.ini'), $lines, [Text.Encoding]::Unicode)
    Refresh-View
    [void][System.Windows.Forms.MessageBox]::Show($script:Form, 'Module settings saved. Restart the game to load changed modules.', 'Saved', 'OK', 'Information')
}

function Import-ModZip {
    $dialog = New-Object System.Windows.Forms.OpenFileDialog
    $dialog.Title = 'Select a Lua mod ZIP package'
    $dialog.Filter = 'ZIP packages (*.zip)|*.zip'
    if ($dialog.ShowDialog($script:Form) -ne 'OK') { return }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead($dialog.FileName)
    $temp = Join-Path ([IO.Path]::GetTempPath()) ('azurlua-mod-' + [guid]::NewGuid().ToString('N'))
    try {
        foreach ($entry in $archive.Entries) {
            $name = $entry.FullName.Replace('\', '/')
            if ($name.StartsWith('/') -or $name -match '(^|/)\.\.(/|$)' -or $name -match '^[a-zA-Z]:') { throw 'The ZIP contains an unsafe path and was rejected.' }
        }
        [IO.Directory]::CreateDirectory($temp) | Out-Null
        [IO.Compression.ZipFile]::ExtractToDirectory($dialog.FileName, $temp)
        $manifestPath = Join-Path $temp 'mod.ini'
        if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) { throw 'This package must contain mod.ini at the ZIP root.' }
        $mod = Get-ModInfo $temp
        if ($null -eq $mod -or $mod.Id -notmatch '^[a-z0-9][a-z0-9._-]{0,95}$') { throw 'The package has an invalid module ID.' }
        if (-not $mod.Entry -or [IO.Path]::IsPathRooted($mod.Entry) -or $mod.Entry -match '(^|[\\/])\.\.([\\/]|$)' -or -not $mod.Entry.EndsWith('.lua', [StringComparison]::OrdinalIgnoreCase)) { throw 'The package has an invalid Lua entry path.' }
        $entryPath = [IO.Path]::GetFullPath((Join-Path $temp $mod.Entry))
        if (-not $entryPath.StartsWith([IO.Path]::GetFullPath($temp).TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase) -or -not (Test-Path -LiteralPath $entryPath -PathType Leaf)) { throw 'The package entry script was not found.' }
        $destination = Join-Path (Join-Path $script:Root 'mods') $mod.Id
        if (Test-Path -LiteralPath $destination) {
            $answer = [System.Windows.Forms.MessageBox]::Show($script:Form, "Module '$($mod.Id)' already exists. Replace its files?", 'Replace module', 'YesNo', 'Question')
            if ($answer -ne 'Yes') { return }
            $backup = $destination + '.backup-' + [guid]::NewGuid().ToString('N')
            Move-Item -LiteralPath $destination -Destination $backup
            try { Move-Item -LiteralPath $temp -Destination $destination }
            catch { Move-Item -LiteralPath $backup -Destination $destination; throw }
            Remove-Item -LiteralPath $backup -Recurse -Force
        } else {
            Move-Item -LiteralPath $temp -Destination $destination
        }
        $temp = ''
        Refresh-View
        [void][System.Windows.Forms.MessageBox]::Show($script:Form, "Imported $($mod.Name). Enable it in the list, then restart the game.", 'Import complete', 'OK', 'Information')
    }
    finally {
        $archive.Dispose()
        if ($temp -and (Test-Path -LiteralPath $temp)) { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
    }
}

function Open-Folder([string]$Path) {
    if (Test-Path -LiteralPath $Path) { Start-Process explorer.exe -ArgumentList @($Path) }
    else { [void][System.Windows.Forms.MessageBox]::Show($script:Form, "Folder not found:`r`n$Path", 'Folder unavailable', 'OK', 'Warning') }
}

$form = New-Object System.Windows.Forms.Form
$form.Text = 'AzurLua Simple Manager'
$form.StartPosition = 'CenterScreen'
$form.Size = New-Object System.Drawing.Size(1040, 740)
$form.MinimumSize = New-Object System.Drawing.Size(860, 600)
$form.BackColor = [System.Drawing.Color]::FromArgb(24, 31, 44)
$form.ForeColor = [System.Drawing.Color]::FromArgb(232, 238, 247)
$form.Font = New-Object System.Drawing.Font('Segoe UI', 9)
$script:Form = $form

$rootLabel = New-Object System.Windows.Forms.Label; $rootLabel.Text = 'AzurLua folder'; $rootLabel.Location = '18,18'; $rootLabel.Size = '120,24'
$rootBox = New-Object System.Windows.Forms.TextBox; $rootBox.Location = '140,15'; $rootBox.Size = '700,26'; $rootBox.Anchor = 'Top,Left,Right'; $rootBox.Text = ''; $script:RootBox = $rootBox
$browseRoot = New-Object System.Windows.Forms.Button; $browseRoot.Text = 'Browse...'; $browseRoot.Location = '850,14'; $browseRoot.Size = '150,28'; $browseRoot.Anchor = 'Top,Right'

$gameLabel = New-Object System.Windows.Forms.Label; $gameLabel.Text = 'Game executable'; $gameLabel.Location = '18,54'; $gameLabel.Size = '120,24'
$gameBox = New-Object System.Windows.Forms.TextBox; $gameBox.Location = '140,51'; $gameBox.Size = '700,26'; $gameBox.Anchor = 'Top,Left,Right'; $script:GameBox = $gameBox
$browseGame = New-Object System.Windows.Forms.Button; $browseGame.Text = 'Browse...'; $browseGame.Location = '850,50'; $browseGame.Size = '150,28'; $browseGame.Anchor = 'Top,Right'

$launcherLabel = New-Object System.Windows.Forms.Label; $launcherLabel.Text = 'Official launcher'; $launcherLabel.Location = '18,90'; $launcherLabel.Size = '120,24'
$launcherBox = New-Object System.Windows.Forms.TextBox; $launcherBox.Location = '140,87'; $launcherBox.Size = '700,26'; $launcherBox.Anchor = 'Top,Left,Right'; $script:LauncherBox = $launcherBox
$browseLauncher = New-Object System.Windows.Forms.Button; $browseLauncher.Text = 'Browse...'; $browseLauncher.Location = '850,86'; $browseLauncher.Size = '150,28'; $browseLauncher.Anchor = 'Top,Right'

$buttons = @()
foreach ($spec in @(
    @('Save Paths', 18, 'save'), @('Import Lua Mod (.zip)', 120, 'import'), @('Apply Module Changes', 288, 'apply'),
    @('Refresh', 474, 'refresh'), @('Open Mods', 576, 'mods'), @('Open Logs', 678, 'logs'), @('Launch Official Launcher', 780, 'launch')
)) {
        $button = New-Object System.Windows.Forms.Button; $button.Text = $spec[0]; $button.Location = New-Object System.Drawing.Point([int]$spec[1], 127); $width = if ($spec[2] -eq 'apply') { 178 } elseif ($spec[2] -eq 'launch') { 212 } elseif ($spec[2] -eq 'import') { 160 } else { 94 }; $button.Size = New-Object System.Drawing.Size($width, 32)
    $button.Tag = $spec[2]; $buttons += $button
}

$grid = New-Object System.Windows.Forms.DataGridView
$grid.Location = '18,172'; $grid.Size = '982,330'; $grid.Anchor = 'Top,Bottom,Left,Right'; $grid.BackgroundColor = [System.Drawing.Color]::FromArgb(32, 43, 59); $grid.ForeColor = [System.Drawing.Color]::FromArgb(20, 24, 32)
$grid.AllowUserToAddRows = $false; $grid.AllowUserToDeleteRows = $false; $grid.AutoSizeColumnsMode = 'Fill'; $grid.RowHeadersVisible = $false; $grid.SelectionMode = 'FullRowSelect'; $grid.MultiSelect = $false; $grid.EditMode = 'EditOnEnter'; $grid.ColumnHeadersHeight = 30
$grid.DefaultCellStyle.BackColor = [System.Drawing.Color]::FromArgb(32, 43, 59); $grid.DefaultCellStyle.ForeColor = [System.Drawing.Color]::FromArgb(232, 238, 247); $grid.DefaultCellStyle.SelectionBackColor = [System.Drawing.Color]::FromArgb(54, 84, 125); $grid.DefaultCellStyle.SelectionForeColor = [System.Drawing.Color]::White
$grid.ColumnHeadersDefaultCellStyle.BackColor = [System.Drawing.Color]::FromArgb(44, 57, 76); $grid.ColumnHeadersDefaultCellStyle.ForeColor = [System.Drawing.Color]::White; $grid.EnableHeadersVisualStyles = $false
$enabledColumn = New-Object System.Windows.Forms.DataGridViewCheckBoxColumn; $enabledColumn.Name = 'Enabled'; $enabledColumn.HeaderText = 'Enabled'; $enabledColumn.FillWeight = 48
[void]$grid.Columns.Add($enabledColumn)
foreach ($column in @(@('Name', 'Module', 150), @('Version', 'Version', 55), @('Id', 'Module ID', 110), @('Runtime', 'Runtime status', 140))) {
    $textColumn = New-Object System.Windows.Forms.DataGridViewTextBoxColumn; $textColumn.Name = $column[0]; $textColumn.HeaderText = $column[1]; $textColumn.FillWeight = $column[2]; $textColumn.ReadOnly = $true; [void]$grid.Columns.Add($textColumn)
}
$script:Grid = $grid

$statusLabel = New-Object System.Windows.Forms.Label; $statusLabel.Text = 'Runtime and paths'; $statusLabel.Location = '18,516'; $statusLabel.Size = '300,22'; $statusLabel.Anchor = 'Bottom,Left'
$statusBox = New-Object System.Windows.Forms.TextBox; $statusBox.Location = '18,540'; $statusBox.Size = '982,145'; $statusBox.Anchor = 'Bottom,Left,Right'; $statusBox.Multiline = $true; $statusBox.ReadOnly = $true; $statusBox.ScrollBars = 'Vertical'; $statusBox.BackColor = [System.Drawing.Color]::FromArgb(19, 25, 36); $statusBox.ForeColor = [System.Drawing.Color]::FromArgb(205, 216, 232); $script:StatusBox = $statusBox
$hint = New-Object System.Windows.Forms.Label; $hint.Text = 'Module changes take effect after restarting the game. This app manages an existing AzurLua installation.'; $hint.Location = '18,694'; $hint.Size = '970,22'; $hint.Anchor = 'Bottom,Left,Right'; $hint.ForeColor = [System.Drawing.Color]::FromArgb(160, 176, 198)

foreach ($control in (@($rootLabel, $rootBox, $browseRoot, $gameLabel, $gameBox, $browseGame, $launcherLabel, $launcherBox, $browseLauncher, $grid, $statusLabel, $statusBox, $hint) + $buttons)) { $form.Controls.Add($control) }

$browseRoot.Add_Click({
    $dialog = New-Object System.Windows.Forms.FolderBrowserDialog; $dialog.Description = 'Select the folder that contains settings.json and mods.'; $dialog.SelectedPath = $script:RootBox.Text
    if ($dialog.ShowDialog($script:Form) -eq 'OK') { $script:RootBox.Text = $dialog.SelectedPath; Refresh-View }
})
$browseGame.Add_Click({ $dialog = New-Object System.Windows.Forms.OpenFileDialog; $dialog.Title = 'Select the game executable'; $dialog.Filter = 'Windows executables (*.exe)|*.exe'; if ($dialog.ShowDialog($script:Form) -eq 'OK') { $script:GameBox.Text = $dialog.FileName } })
$browseLauncher.Add_Click({ $dialog = New-Object System.Windows.Forms.OpenFileDialog; $dialog.Title = 'Select the official game launcher'; $dialog.Filter = 'Windows executables (*.exe)|*.exe'; if ($dialog.ShowDialog($script:Form) -eq 'OK') { $script:LauncherBox.Text = $dialog.FileName } })

foreach ($button in $buttons) {
    $action = [string]$button.Tag
    $button.Add_Click({
        try {
            switch ($action) {
                'save' { Save-Paths }
                'import' { Import-ModZip }
                'apply' { Save-ModStates }
                'refresh' { Refresh-View }
                'mods' { Open-Folder (Join-Path $script:Root 'mods') }
                'logs' { Open-Folder (Join-Path $script:Root 'logs') }
                'launch' {
                    if (-not (Test-Path -LiteralPath $script:LauncherBox.Text.Trim() -PathType Leaf)) { throw 'Select a valid official launcher executable first.' }
                    Start-Process -FilePath $script:LauncherBox.Text.Trim()
                }
            }
        } catch { Show-Error $_.Exception.Message }
    }.GetNewClosure())
}

try { Refresh-View } catch { $script:StatusBox.Text = $_.Exception.Message }
[void][System.Windows.Forms.Application]::Run($form)
