[CmdletBinding()]
param([string]$Executable = (Join-Path $PSScriptRoot '..\RuFFy Arcade.exe'))

$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -eq 'Core') {
    $desktopPowerShell = Join-Path ([Environment]::SystemDirectory) 'WindowsPowerShell\v1.0\powershell.exe'
    $absoluteExecutable = (Resolve-Path -LiteralPath $Executable).ProviderPath
    & $desktopPowerShell -NoLogo -NoProfile -File $PSCommandPath -Executable $absoluteExecutable
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
    return
}
$root = Join-Path ([IO.Path]::GetTempPath()) ('RuFFy-Metadata-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($root)
$binary = Join-Path $root 'RuFFy Arcade.exe'
[IO.File]::Copy((Resolve-Path -LiteralPath $Executable).ProviderPath, $binary)
$assembly = [Reflection.Assembly]::LoadFile($binary)
$program = $assembly.GetType('Program', $true)
$entryType = $assembly.GetType('Entry', $true)
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$program.GetField('Home', $flags).SetValue($null, $root)
$source = $program.GetMethod('DescribeMetadataOrigins', $flags)
$applyManual = $program.GetMethod('ApplyManualMetadata', $flags)
$applyOffline = $program.GetMethod('ApplyOfflineMetadata', $flags)
$readOffline = $program.GetMethod('ReadOfflineMetadata', $flags)

function New-Entry([string]$Id, [string]$Title, [string]$Platform, [string]$Genre) {
    $instance = [Activator]::CreateInstance($entryType, $true)
    $instance.id = $Id
    $instance.title = $Title
    $instance.system = $Platform
    $instance.genre = $Genre
    return $instance
}

function Origin-Map($Game) {
    $result = @{}
    foreach ($row in $source.Invoke($null, [object[]]@($Game.PSObject.BaseObject))) {
        $result[$row.Field] = $row
    }
    return $result
}

function New-Entries {
    $entries = [Array]::CreateInstance($entryType, 2)
    $entries.SetValue((New-Entry 'demo-id' 'Mismo título' 'PC' ''), 0)
    $entries.SetValue((New-Entry 'another-id' 'No relacionada' 'PC' 'Propio'), 1)
    return ,$entries
}

$offline = Join-Path $root 'Metadatos-externos-locales.json'
$manual = Join-Path $root 'Metadatos-manuales.json'
[IO.File]::WriteAllText($offline,
    '{"Version":1,"Source":"Catálogo de ensayo","Games":[{"Id":"demo-id","Genre":"Acción","Aliases":["Alias importado"],"Series":"Saga","ReleaseYear":1999},{"Id":"otro-id","Genre":"Ajeno"}]}')
[IO.File]::WriteAllText($manual,
    '{"demo-id":{"Title":"Mismo título","Genre":"Acción","Platform":"PC","Aliases":["Alias manual"],"Hidden":false}}')
$manualHash = (Get-FileHash -LiteralPath $manual).Hash
$entries = New-Entries
$applyOffline.Invoke($null, [object[]]@(,$entries))
$mid = Origin-Map $entries[0]
if ($mid['Género'].Origin -notlike 'Paquete local*' -or $mid['Plataforma'].Origin -ne 'Catálogo local de Arcade') { throw 'El paquete no dejó procedencia por campo.' }
if ($entries[1].genre -ne 'Propio') { throw 'Se modificó una ficha que no coincidía por ID.' }
$applyManual.Invoke($null, [object[]]@(,$entries))
$trace = Origin-Map $entries[0]
foreach ($field in 'Título','Género','Plataforma','Visibilidad') {
    if ($trace[$field].Origin -ne 'Edición manual') { throw ('Se perdió la edición manual cuando coincidía el valor en ' + $field) }
}
if ($trace['Saga'].Origin -notlike 'Paquete local*' -or $trace['Alias'].Origin -ne 'Edición manual y alias de origen') {
    throw 'La procedencia de los campos combinados o heredados es incorrecta.'
}

# Una selección nueva del catálogo tiene ID estable y obtiene los datos guardados al recargarse.
$fresh = New-Entries
$fresh[0].title = 'Título nuevo de proveedor'
$fresh[0].genre = 'Otro género'
$applyOffline.Invoke($null, [object[]]@(,$fresh))
if ($fresh[0].genre -ne 'Otro género') { throw 'El paquete sustituyó un campo original.' }
$applyManual.Invoke($null, [object[]]@(,$fresh))
if ($fresh[0].title -ne 'Mismo título' -or $fresh[0].genre -ne 'Acción' -or (Get-FileHash -LiteralPath $manual).Hash -ne $manualHash) {
    throw 'La recarga no conservó la configuración manual.'
}

foreach ($invalid in @(
    '{"Version":1,"Source":"X","Games":[{"Id":"a","Executable":"x.exe"}]}',
    '{"Version":1,"Source":"X","Games":[{"Id":"a"},{"Id":"A"}]}',
    '{"Version":1,"Source":"X","Games":[{"Id":"a","ReleaseYear":1.5}]}'
)) {
    $reason = $null
    try { [void]$readOffline.Invoke($null, [object[]]@($invalid)) } catch { $reason = $_.Exception.InnerException }
    if ($reason -isnot [IO.InvalidDataException]) { throw 'No se rechazó un paquete inválido.' }
}

Add-Type -AssemblyName System.Drawing
$cover = Join-Path $root 'Portadas'
[void][IO.Directory]::CreateDirectory($cover)
$image = New-Object Drawing.Bitmap(100, 150)
try { $image.Save((Join-Path $cover 'demo-id.jpg'), [Drawing.Imaging.ImageFormat]::Jpeg) } finally { $image.Dispose() }
$manualCover = $program.GetMethod('ManualCoverPath', $flags).Invoke($null, [object[]]@($entries[0].PSObject.BaseObject))
[void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($manualCover))
[IO.File]::WriteAllText($manualCover, 'Imagen dañada de prueba')
if ((Origin-Map $entries[0])['Portada'].Origin -ne 'Portadas locales de Arcade') { throw 'La imagen dañada ocultó la procedencia de la portada válida.' }
[IO.File]::Copy((Join-Path $cover 'demo-id.jpg'), $manualCover, $true)
if ((Origin-Map $entries[0])['Portada'].Origin -ne 'Imagen elegida por el usuario') { throw 'La portada manual no conservó su procedencia.' }

[IO.File]::WriteAllText((Join-Path $root 'Catalogo.json'),
    '[{"id":"demo-id","title":"Catálogo local","system":"PC","genre":"Estrategia"}]')
[IO.File]::WriteAllText((Join-Path $root 'Juegos-manuales.json'),
    '[{"id":"manual-metadatos-fixture","title":"Ficha creada manualmente","system":"PC","genre":"Puzle"}]')
[IO.File]::WriteAllText((Join-Path $root 'Steam-biblioteca-local.json'), '[{"appid":3987217651,"name":"Fixture Steam"}]')
[IO.File]::WriteAllText((Join-Path $root 'Galaxy-bibliotecas-locales.json'),
    '{"cacheUtc":"2026-01-01","games":[{"key":"epic_ruffieldfixture","group":"epic","title":"Fixture Epic"}]}')
$library = $program.GetMethod('ReadLibrary', $flags).Invoke($null, @())
$paths = @(
    @('demo-id', 'Título', 'Edición manual'),
    @('manual-metadatos-fixture', 'Género', 'Ficha manual de Arcade'),
    @('owned-steam-3987217651', 'Título', 'Biblioteca Steam importada'),
    @('owned-steam-3987217651', 'Plataforma', 'Derivada del origen · Biblioteca Steam importada'),
    @('galaxy-epic_ruffieldfixture', 'Título', 'Caché GOG Galaxy · Epic Games')
)
foreach ($case in $paths) {
    $game = $library | Where-Object id -eq $case[0] | Select-Object -First 1
    if ($null -eq $game) { throw ('Falta la ficha de prueba ' + $case[0]) }
    if ((Origin-Map $game)[$case[1]].Origin -ne $case[2]) { throw ('Procedencia incorrecta para ' + $case[0] + ' / ' + $case[1]) }
}

[pscustomobject]@{
    Verified = 'Prioridad manual, igualdad de valores, recarga, ID exacto, rechazo de formatos y procedencia Steam, Galaxy, local y portadas.'
    Fixture = $root
}
