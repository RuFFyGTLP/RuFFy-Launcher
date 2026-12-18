[CmdletBinding()]
param(
    [Parameter(Mandatory)][string[]]$Resultados,
    [string]$Informe
)

$ErrorActionPreference = 'Stop'
$tasks = @('buscar', 'reparar', 'retomar')
$orders = @{ A = 0; B = 0 }
$trials = @{}
$contexts = [Collections.Generic.List[object]]::new()
$profiles = @('VariasTiendas', 'Emulacion', 'Salon')
$interests = @('UsoPropio', 'SoporteInstalacion', 'PilotoEquipo')

function Median($values) {
    $sorted = @($values | Sort-Object)
    if ($sorted.Count -eq 0) { return $null }
    $middle = [int][Math]::Floor($sorted.Count / 2)
    if ($sorted.Count % 2 -eq 1) { return $sorted[$middle] }
    return ($sorted[$middle - 1] + $sorted[$middle]) / 2.0
}

foreach ($path in $Resultados) {
    $report = Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json
    if (($report.Schema -notin 1, 2) -or $report.Prueba -notmatch '^[a-f0-9]{32}$' -or
        $report.Primero -cnotin 'A', 'B' -or $null -eq $report.Tareas) {
        throw "Informe de piloto inválido en '$path'."
    }
    if ($trials.ContainsKey($report.Prueba)) { throw "Informe de piloto duplicado en '$path'." }

    $record = @{}
    foreach ($row in $report.Tareas) {
        $key = "$($row.Recorrido)-$($row.Tarea)"
        if ($row.Recorrido -cnotin 'A','B' -or $row.Tarea -cnotin $tasks -or
            $row.Resultado -cnotin 'completada','abandonada' -or $row.Milisegundos -isnot [ValueType] -or
            "$($row.Milisegundos)" -notmatch '^\d{1,12}$' -or
            ($null -ne $row.Ayuda -and $row.Ayuda -isnot [bool]) -or
            ($null -ne $row.Errores -and ($row.Errores -isnot [ValueType] -or "$($row.Errores)" -notmatch '^(?:[0-9]{1,2}|100)$')) -or
            $record.ContainsKey($key)) {
            throw "Tarea de piloto inválida o duplicada en '$path'."
        }
        $record[$key] = $row
    }
    if ($report.Schema -eq 2 -and $null -ne $report.Contexto) {
        $context = $report.Contexto
        if ($context -isnot [pscustomobject]) { throw "Contexto de piloto inválido en '$path'." }
        foreach ($field in ($profiles + $interests + 'ProblemaReciente')) {
            if ($null -ne $context.$field -and $context.$field -isnot [bool]) {
                throw "Respuesta de contexto inválida en '$path'."
            }
        }
        $seconds = $context.SegundosAyudaArcade
        if ($null -ne $seconds -and ($seconds -isnot [ValueType] -or
            "$seconds" -notmatch '^\d{1,5}$' -or $seconds -gt 14400)) {
            throw "Tiempo de soporte inválido en '$path'."
        }
        $contexts.Add($context)
    }
    $trials[$report.Prueba] = [pscustomobject]@{ Primero = $report.Primero; Tareas = $record }
    $orders[$report.Primero]++
}

$comparisons = foreach ($task in $tasks) {
    $pairs = @(
        foreach ($trial in $trials.Values) {
            if ($trial.Tareas.ContainsKey("A-$task") -and $trial.Tareas.ContainsKey("B-$task")) {
                [pscustomobject]@{ A = $trial.Tareas["A-$task"]; B = $trial.Tareas["B-$task"]; Primero = $trial.Primero }
            }
        }
    )
    $completed = @($pairs | Where-Object { $_.A.Resultado -eq 'completada' -and $_.B.Resultado -eq 'completada' })
    $withHelp = @($pairs | Where-Object { $null -ne $_.A.Ayuda -and $null -ne $_.B.Ayuda })
    $withErrors = @($pairs | Where-Object { $null -ne $_.A.Errores -and $null -ne $_.B.Errores })
    $byOrder = foreach ($first in 'A', 'B') {
        $group = @($pairs | Where-Object { $_.Primero -eq $first })
        $finished = @($completed | Where-Object { $_.Primero -eq $first })
        [ordered]@{
            Primero = if ($first -eq 'A') { 'Windows' } else { 'Arcade' }
            ParesRegistrados = $group.Count
            ParesCompletados = $finished.Count
            MedianaDiferenciaArcadeMenosWindowsMs = Median ($finished | ForEach-Object {
                [long]$_.B.Milisegundos - [long]$_.A.Milisegundos
            })
        }
    }
    [ordered]@{
        Tarea = $task
        ParesRegistrados = $pairs.Count
        CompletadasWindows = @($pairs | Where-Object { $_.A.Resultado -eq 'completada' }).Count
        CompletadasArcade = @($pairs | Where-Object { $_.B.Resultado -eq 'completada' }).Count
        ParesCompletados = $completed.Count
        MedianaWindowsMs = Median ($completed | ForEach-Object { [long]$_.A.Milisegundos })
        MedianaArcadeMs = Median ($completed | ForEach-Object { [long]$_.B.Milisegundos })
        MedianaDiferenciaArcadeMenosWindowsMs = Median ($completed | ForEach-Object { [long]$_.B.Milisegundos - [long]$_.A.Milisegundos })
        PorOrden = @($byOrder)
        ParesConDatoDeAyuda = $withHelp.Count
        ConAyudaWindows = @($withHelp | Where-Object { $_.A.Ayuda }).Count
        ConAyudaArcade = @($withHelp | Where-Object { $_.B.Ayuda }).Count
        ParesConDatoDeErrores = $withErrors.Count
        MedianaErroresWindows = Median ($withErrors | ForEach-Object { [int]$_.A.Errores })
        MedianaErroresArcade = Median ($withErrors | ForEach-Object { [int]$_.B.Errores })
    }
}

$profileSummary = foreach ($profile in $profiles) {
    $members = @($contexts | Where-Object { $_.$profile -eq $true })
    [ordered]@{
        Perfil = $profile
        Participantes = $members.Count
        RespondieronSobreElProblema = @($members | Where-Object { $null -ne $_.ProblemaReciente }).Count
        ConProblemaReciente = @($members | Where-Object { $_.ProblemaReciente -eq $true }).Count
    }
}
$interestSummary = foreach ($interest in $interests) {
    [ordered]@{
        Via = $interest
        Respuestas = @($contexts | Where-Object { $null -ne $_.$interest }).Count
        InteresDeclarado = @($contexts | Where-Object { $_.$interest -eq $true }).Count
    }
}
$supportTimes = @($contexts | Where-Object { $null -ne $_.SegundosAyudaArcade } |
    ForEach-Object { [int]$_.SegundosAyudaArcade })

$summary = [ordered]@{
    Schema = 2
    Informes = $trials.Count
    WindowsPrimero = $orders.A
    ArcadePrimero = $orders.B
    Comparaciones = @($comparisons)
    Perfiles = @($profileSummary)
    Interes = @($interestSummary)
    SoporteEnPiloto = [ordered]@{
        Mediciones = $supportTimes.Count
        MedianaSegundosAyudaArcade = Median $supportTimes
    }
}
$json = ConvertTo-Json -InputObject $summary -Depth 6
if ($Informe) {
    $output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Informe)
    $temp = $output + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
    try {
        [IO.File]::WriteAllText($temp, $json, [Text.UTF8Encoding]::new($false))
        [IO.File]::Move($temp, $output)
    }
    finally {
        if ([IO.File]::Exists($temp)) { [IO.File]::Delete($temp) }
    }
}
$json
