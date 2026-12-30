# Windows PowerShell 5.1 or later. Run as the current user.
$ErrorActionPreference = 'Stop'
$folder = Join-Path $env:LOCALAPPDATA 'LumaFolders'
$exe = Join-Path $folder 'Luma.exe'
if (Get-Process -Name Luma -ErrorAction SilentlyContinue) {
    throw 'Сначала закройте Luma через меню в области уведомлений.'
}
& (Join-Path $PSScriptRoot 'build.cmd')
if ($LASTEXITCODE -ne 0) { throw 'Ошибка сборки.' }
New-Item -ItemType Directory -Force -Path $folder | Out-Null
if (Test-Path -LiteralPath $exe) {
    Copy-Item -LiteralPath $exe -Destination "$exe.bak" -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'bin\Luma.exe') -Destination $exe -Force
$classes = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Software\Classes')
$clsid = '{7A472908-6F5E-4426-8D47-2746C7306BBC}'
$server = $classes.CreateSubKey("CLSID\$clsid\LocalServer32")
$server.SetValue('', ('"{0}" --server' -f $exe))
$server.Close()
foreach ($type in 'lnkfile', 'InternetShortcut') {
    $verb = $classes.CreateSubKey("$type\shell\LumaCollect")
    $verb.SetValue('', 'Создать папку Luma из выделенного')
    $verb.SetValue('Icon', "$exe,0")
    $verb.SetValue('MultiSelectModel', 'Player')
    $drop = $verb.CreateSubKey('DropTarget')
    $drop.SetValue('CLSID', $clsid)
    $drop.Close()
    $verb.Close()
}
$background = $classes.CreateSubKey('DesktopBackground\Shell\LumaFolders')
$background.SetValue('', 'Создать папку Luma')
$background.SetValue('Icon', "$exe,0")
$command = $background.CreateSubKey('command')
$command.SetValue('', ('"{0}" --new' -f $exe))
$command.Close()
$background.Close()
$classes.Close()
$shell = New-Object -ComObject WScript.Shell
$start = [Environment]::GetFolderPath('Programs')
$shortcut = $shell.CreateShortcut((Join-Path $start 'Luma Folders.lnk'))
$shortcut.TargetPath = $exe
$shortcut.WorkingDirectory = $folder
$shortcut.IconLocation = "$exe,0"
$shortcut.Save()
Start-Process -FilePath $exe -WorkingDirectory $folder
