[CmdletBinding()]
param(
    [Parameter(Mandatory)][string[]]$Resultados,
    [string]$Informe
)

$ErrorActionPreference = 'Stop'
$tasks = @('buscar', 'reparar', 'retomar')
$orders = @{ A = 0; B = 0 }
$trials = @{}

function Median($values) {
    $sorted = @($values | Sort-Object)
    if ($sorted.Count -eq 0) { return $null }
    $middle = [int][Math]::Floor($sorted.Count / 2)
    if ($sorted.Count % 2 -eq 1) { return $sorted[$middle] }
    return ($sorted[$middle - 1] + $sorted[$middle]) / 2.0
}

foreach ($path in $Resultados) {
    $report = Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($report.Schema -ne 1 -or $report.Prueba -notmatch '^[a-f0-9]{32}$' -or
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
    $trials[$report.Prueba] = $record
    $orders[$report.Primero]++
}

$comparisons = foreach ($task in $tasks) {
    $pairs = @(
        foreach ($trial in $trials.Values) {
            if ($trial.ContainsKey("A-$task") -and $trial.ContainsKey("B-$task")) {
                [pscustomobject]@{ A = $trial["A-$task"]; B = $trial["B-$task"] }
            }
        }
    )
    $completed = @($pairs | Where-Object { $_.A.Resultado -eq 'completada' -and $_.B.Resultado -eq 'completada' })
    $withHelp = @($pairs | Where-Object { $null -ne $_.A.Ayuda -and $null -ne $_.B.Ayuda })
    $withErrors = @($pairs | Where-Object { $null -ne $_.A.Errores -and $null -ne $_.B.Errores })
    [ordered]@{
        Tarea = $task
        ParesRegistrados = $pairs.Count
        CompletadasWindows = @($pairs | Where-Object { $_.A.Resultado -eq 'completada' }).Count
        CompletadasArcade = @($pairs | Where-Object { $_.B.Resultado -eq 'completada' }).Count
        ParesCompletados = $completed.Count
        MedianaWindowsMs = Median ($completed | ForEach-Object { [long]$_.A.Milisegundos })
        MedianaArcadeMs = Median ($completed | ForEach-Object { [long]$_.B.Milisegundos })
        MedianaDiferenciaArcadeMenosWindowsMs = Median ($completed | ForEach-Object { [long]$_.B.Milisegundos - [long]$_.A.Milisegundos })
        ParesConDatoDeAyuda = $withHelp.Count
        ConAyudaWindows = @($withHelp | Where-Object { $_.A.Ayuda }).Count
        ConAyudaArcade = @($withHelp | Where-Object { $_.B.Ayuda }).Count
        ParesConDatoDeErrores = $withErrors.Count
        MedianaErroresWindows = Median ($withErrors | ForEach-Object { [int]$_.A.Errores })
        MedianaErroresArcade = Median ($withErrors | ForEach-Object { [int]$_.B.Errores })
    }
}

$summary = [ordered]@{
    Schema = 1
    Informes = $trials.Count
    WindowsPrimero = $orders.A
    ArcadePrimero = $orders.B
    Comparaciones = @($comparisons)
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
