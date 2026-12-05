[CmdletBinding()]
param(
    [string[]]$CapturePath,
    [string]$OutputPath,
    [string]$ModIdentifier = 'RealisticLiquidTransfer',
    [ValidateRange(1, 100)]
    [int]$TopCount = 15,
    [string]$UnityEditorPath = $env:UNITY_EDITOR
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$unityProjectPath = Join-Path $repositoryRoot 'unity-shader-project'
$generatedDirectory = Join-Path $unityProjectPath 'Assets\Editor\HeadlessLiquidProfilerReport'
$outputDirectory = Join-Path $repositoryRoot 'obj\unity-profiler-reports'
$sourcePath = Join-Path $PSScriptRoot 'UnityProfilerReportExporter.cs'

if ($null -eq $CapturePath -or $CapturePath.Count -eq 0 -or [string]::IsNullOrWhiteSpace($CapturePath[0])) {
    $captureDirectory = Join-Path $repositoryRoot 'obj\unity-profiler-captures'
    $capture = Get-ChildItem -LiteralPath $captureDirectory -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -match '\.data(?:\.raw)?$' } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    if (-not $capture) {
        throw "No Unity Profiler .data or .data.raw capture found in '$captureDirectory'. Pass -CapturePath with a saved capture."
    }

    $resolvedCapturePaths = @($capture.FullName)
}
else {
    $resolvedCapturePaths = @(
        foreach ($path in $CapturePath) {
            $resolvedPath = (Resolve-Path -LiteralPath $path -ErrorAction Stop).Path
            if (Test-Path -LiteralPath $resolvedPath -PathType Container) {
                throw "CapturePath must name a Unity Profiler .data file, not a directory: $resolvedPath"
            }

            $resolvedPath
        }
    )
}

foreach ($resolvedCapturePath in $resolvedCapturePaths) {
    if ($resolvedCapturePath -notmatch '(?i)\.data(?:\.raw)?$') {
        throw "CapturePath must be a Unity Profiler .data or .data.raw capture: $resolvedCapturePath"
    }
}
if (-not (Test-Path -LiteralPath $sourcePath -PathType Leaf)) {
    throw "Profiler report exporter source was not found: $sourcePath"
}

if ([string]::IsNullOrWhiteSpace($UnityEditorPath)) {
    $unityEditorCandidates = @(
        'D:\unity\Editor\Unity.exe',
        (Join-Path $env:ProgramFiles 'Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe')
    )
    $UnityEditorPath = $unityEditorCandidates |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
        Select-Object -First 1
}

if ([string]::IsNullOrWhiteSpace($UnityEditorPath) -or -not (
        Test-Path -LiteralPath $UnityEditorPath -PathType Leaf)) {
    throw 'Unity Editor was not found. Set UNITY_EDITOR or pass -UnityEditorPath.'
}

$unityCli = Get-Command 'unity' -ErrorAction Stop
if (Test-Path -LiteralPath $generatedDirectory) {
    throw "Temporary Unity source directory already exists; inspect it before running: $generatedDirectory"
}

New-Item -ItemType Directory -Path $generatedDirectory | Out-Null
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$generatedSource = Join-Path $generatedDirectory 'UnityProfilerReportExporter.cs'
$captureName = [System.IO.Path]::GetFileNameWithoutExtension($resolvedCapturePaths[0])
if ($resolvedCapturePaths.Count -gt 1) {
    $captureName += "-$($resolvedCapturePaths.Count)-segments"
}
if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $reportPath = Join-Path $outputDirectory "$captureName-$ModIdentifier-report.md"
}
else {
    $reportPath = [System.IO.Path]::GetFullPath($OutputPath)
}

$reportDirectory = Split-Path -Parent $reportPath
if ([string]::IsNullOrWhiteSpace($reportDirectory)) {
    $reportDirectory = (Get-Location).Path
}
if (-not (Test-Path -LiteralPath $reportDirectory -PathType Container)) {
    New-Item -ItemType Directory -Path $reportDirectory -Force | Out-Null
}
$reportBasePath = Join-Path $reportDirectory ([System.IO.Path]::GetFileNameWithoutExtension($reportPath))
$methodCsvPath = "$reportBasePath-methods.csv"
$frameCsvPath = "$reportBasePath-frames.csv"
$exportCsvPath = "$reportBasePath-export.csv"
$unityLogPath = "$reportBasePath-unity.log"
$temporaryExportPaths = [System.Collections.Generic.List[string]]::new()

try {
    Copy-Item -LiteralPath $sourcePath -Destination $generatedSource -Force
    $allRows = [System.Collections.Generic.List[object]]::new()
    $frameOffset = 0
    for ($captureIndex = 0; $captureIndex -lt $resolvedCapturePaths.Count; $captureIndex++) {
        $resolvedCapturePath = $resolvedCapturePaths[$captureIndex]
        $captureLogPath = if ($resolvedCapturePaths.Count -eq 1) {
            $unityLogPath
        }
        else {
            "$reportBasePath-segment-$('{0:D3}' -f ($captureIndex + 1))-unity.log"
        }
        $segmentExportPath = if ($resolvedCapturePaths.Count -eq 1) {
            $exportCsvPath
        }
        else {
            $temporaryExportPaths.Add(
                "$reportBasePath-segment-$('{0:D3}' -f ($captureIndex + 1))-export.csv")
            $temporaryExportPaths[$temporaryExportPaths.Count - 1]
        }
        $unityArguments = @(
            'run',
            $unityProjectPath,
            '--editor-path',
            $UnityEditorPath,
            '--timeout',
            '300',
            '--log-file',
            $captureLogPath,
            '--no-tail',
            '--',
            '-nographics',
            '-profiler-maxusedmemory',
            '2147483647',
            '-executeMethod',
            'RealisticLiquidTransfer.UnityProfilerReportExporter.Run',
            '-profileCapture',
            $resolvedCapturePath,
            '-profileCsv',
            $segmentExportPath,
            '-modIdentifier',
            $ModIdentifier
        )
        & $unityCli.Source @unityArguments
        if ($LASTEXITCODE -ne 0) {
            throw "Unity exited with code $LASTEXITCODE while reading '$resolvedCapturePath'. See: $captureLogPath"
        }
        if (-not (Test-Path -LiteralPath $segmentExportPath -PathType Leaf)) {
            throw "Unity did not export profiler rows for '$resolvedCapturePath'. See: $captureLogPath"
        }

        $segmentRows = @(Import-Csv -LiteralPath $segmentExportPath)
        if ($segmentRows.Count -eq 0) {
            throw "Unity profiler export is empty for '$resolvedCapturePath': $segmentExportPath"
        }
        $segmentFrameCount = [int](($segmentRows | Measure-Object -Property Frame -Maximum).Maximum) + 1
        foreach ($row in $segmentRows) {
            $allRows.Add([pscustomobject]@{
                Capture = [System.IO.Path]::GetFileName($resolvedCapturePath)
                Frame = [int]$row.Frame + $frameOffset
                Thread = [string]$row.Thread
                Method = [string]$row.Method
                CallPath = [string]$row.CallPath
                Calls = [string]$row.Calls
                TotalTimeMs = [string]$row.TotalTimeMs
                SelfTimeMs = [string]$row.SelfTimeMs
                AllocatedBytes = [string]$row.AllocatedBytes
            })
        }

        $frameOffset += $segmentFrameCount
    }

    $rows = @($allRows)
    if ($resolvedCapturePaths.Count -gt 1) {
        $rows | Export-Csv -LiteralPath $exportCsvPath -NoTypeInformation -Encoding UTF8
    }

    $invariantCulture = [System.Globalization.CultureInfo]::InvariantCulture
    $frameDetails = foreach ($group in ($rows | Group-Object -Property Frame, Thread, Method)) {
        $first = $group.Group[0]
        $calls = [double]0
        $totalRuntimeMs = [double]0
        $selfRuntimeMs = [double]0
        $allocationBytes = [double]0
        foreach ($row in $group.Group) {
            $calls += [double]::Parse([string]$row.Calls, $invariantCulture)
            $totalRuntimeMs += [double]::Parse([string]$row.TotalTimeMs, $invariantCulture)
            $selfRuntimeMs += [double]::Parse([string]$row.SelfTimeMs, $invariantCulture)
            $allocationBytes += [double]::Parse([string]$row.AllocatedBytes, $invariantCulture)
        }

        [pscustomobject]@{
            Capture = [string]$first.Capture
            Frame = [int]$first.Frame
            Thread = [string]$first.Thread
            Method = [string]$first.Method
            Calls = $calls
            TotalRuntimeMs = $totalRuntimeMs
            SelfRuntimeMs = $selfRuntimeMs
            TotalAllocationBytes = $allocationBytes
        }
    }

    $methodSummaries = foreach ($group in ($frameDetails | Group-Object -Property Method)) {
        $calls = [double](($group.Group | Measure-Object -Property Calls -Sum).Sum)
        $totalRuntimeMs = [double](($group.Group | Measure-Object -Property TotalRuntimeMs -Sum).Sum)
        $selfRuntimeMs = [double](($group.Group | Measure-Object -Property SelfRuntimeMs -Sum).Sum)
        $allocationBytes = [double](($group.Group | Measure-Object -Property TotalAllocationBytes -Sum).Sum)
        $threadNames = @($group.Group | ForEach-Object { $_.Thread } | Sort-Object -Unique)
        $frameMaxSelfMs = [double](($group.Group | Measure-Object -Property SelfRuntimeMs -Maximum).Maximum)

        [pscustomobject]@{
            Method = $group.Name
            Calls = $calls
            ThreadCount = $threadNames.Count
            TotalRuntimeMs = $totalRuntimeMs
            SelfRuntimeMs = $selfRuntimeMs
            AverageTotalUsPerCall = if ($calls -gt 0) { $totalRuntimeMs * 1000.0 / $calls } else { 0.0 }
            AverageSelfUsPerCall = if ($calls -gt 0) { $selfRuntimeMs * 1000.0 / $calls } else { 0.0 }
            MaxFrameSelfMs = $frameMaxSelfMs
            TotalAllocationBytes = $allocationBytes
            AllocationBytesPerCall = if ($calls -gt 0) { $allocationBytes / $calls } else { 0.0 }
        }
    }

    $methodColumns = @(
        'Method',
        'Calls',
        'ThreadCount',
        'SelfRuntimeMs',
        'TotalRuntimeMs',
        'MaxFrameSelfMs',
        'AverageSelfUsPerCall',
        'AverageTotalUsPerCall',
        'TotalAllocationBytes',
        'AllocationBytesPerCall'
    )
    $methodSummaries |
        Sort-Object -Property SelfRuntimeMs -Descending |
        Select-Object $methodColumns |
        Export-Csv -LiteralPath $methodCsvPath -NoTypeInformation -Encoding UTF8
    $frameDetails |
        Sort-Object -Property Frame, SelfRuntimeMs -Descending |
        Export-Csv -LiteralPath $frameCsvPath -NoTypeInformation -Encoding UTF8

    $totalModSelfRuntimeMs = [double](($methodSummaries | Measure-Object -Property SelfRuntimeMs -Sum).Sum)
    $topMethods = @($methodSummaries | Sort-Object -Property SelfRuntimeMs -Descending | Select-Object -First $TopCount)
    $frameCount = @($frameDetails | Select-Object -ExpandProperty Frame -Unique).Count
    $reportLines = [System.Collections.Generic.List[string]]::new()
    $reportLines.Add("# Unity Profiler report: $ModIdentifier")
    $reportLines.Add('')
    $reportLines.Add("- Capture(s): $($resolvedCapturePaths -join ', ')")
    $reportLines.Add("- Frames with matching samples: $frameCount")
    $reportLines.Add("- Matching method rows: $($rows.Count)")
    $reportLines.Add("- Unique methods: $($methodSummaries.Count)")
    $reportLines.Add("- Sum of exclusive self runtime: $($totalModSelfRuntimeMs.ToString('F3', $invariantCulture)) ms")
    $reportLines.Add("- Detailed files: ``$methodCsvPath`` and ``$frameCsvPath``")
    $reportLines.Add('')
    $reportLines.Add('## Hottest methods by self runtime')
    $reportLines.Add('')
    $reportLines.Add('| Rank | Method | Calls | Threads | Self ms | Share of mod self time | Inclusive ms | Max frame self ms | Avg self us/call | Allocated bytes |')
    $reportLines.Add('|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|')

    $rank = 0
    foreach ($method in $topMethods) {
        $rank++
        $share = if ($totalModSelfRuntimeMs -gt 0) {
            100.0 * $method.SelfRuntimeMs / $totalModSelfRuntimeMs
        }
        else {
            0.0
        }
        $safeMethodName = $method.Method.Replace('|', '\|')
        $reportLines.Add((
                "| $rank | $safeMethodName | $($method.Calls) | $($method.ThreadCount) | " +
                "$($method.SelfRuntimeMs.ToString('F3', $invariantCulture)) | " +
                "$($share.ToString('F2', $invariantCulture))% | " +
                "$($method.TotalRuntimeMs.ToString('F3', $invariantCulture)) | " +
                "$($method.MaxFrameSelfMs.ToString('F3', $invariantCulture)) | " +
                "$($method.AverageSelfUsPerCall.ToString('F3', $invariantCulture)) | " +
                "$($method.TotalAllocationBytes.ToString('F0', $invariantCulture)) |"
            ))
    }

    $reportLines.Add('')
    $reportLines.Add('## All methods')
    $reportLines.Add('')
    $reportLines.Add('Sorted by exclusive self runtime. Inclusive time and allocation totals can overlap between callers and callees.')
    $reportLines.Add('')
    $reportLines.Add('| Method | Calls | Self ms | Inclusive ms | Max frame self ms | Avg self us/call | Avg inclusive us/call | Allocation bytes | Bytes/call |')
    $reportLines.Add('|---|---:|---:|---:|---:|---:|---:|---:|---:|')

    foreach ($method in ($methodSummaries | Sort-Object -Property SelfRuntimeMs -Descending)) {
        $safeMethodName = $method.Method.Replace('|', '\|')
        $reportLines.Add((
                "| $safeMethodName | $($method.Calls) | " +
                "$($method.SelfRuntimeMs.ToString('F3', $invariantCulture)) | " +
                "$($method.TotalRuntimeMs.ToString('F3', $invariantCulture)) | " +
                "$($method.MaxFrameSelfMs.ToString('F3', $invariantCulture)) | " +
                "$($method.AverageSelfUsPerCall.ToString('F3', $invariantCulture)) | " +
                "$($method.AverageTotalUsPerCall.ToString('F3', $invariantCulture)) | " +
                "$($method.TotalAllocationBytes.ToString('F0', $invariantCulture)) | " +
                "$($method.AllocationBytesPerCall.ToString('F2', $invariantCulture)) |"
            ))
    }

    $reportLines.Add('')
    $reportLines.Add('## Reading this report')
    $reportLines.Add('')
    $reportLines.Add('- Deep Profile adds substantial overhead; use it to find hotspots, not as an absolute measure of normal runtime speed.')
    $reportLines.Add('- Self time is work in the method itself. Inclusive time includes child methods and overlaps between rows.')
    $reportLines.Add('- Max frame self time is the largest self-time value for the method in one captured frame.')
    $reportLines.Add('- Allocation values are GC allocation samples and can overlap between parent and child methods.')
    $reportLines.Add('- This report reads the Main Thread hierarchy, where the headless liquid simulation workload runs.')

    Set-Content -LiteralPath $reportPath -Value $reportLines -Encoding UTF8
    Write-Output "Report: $reportPath"
    Write-Output "Method details: $methodCsvPath"
    Write-Output "Per-frame details: $frameCsvPath"
}
finally {
    foreach ($temporaryExportPath in $temporaryExportPaths) {
        if (Test-Path -LiteralPath $temporaryExportPath -PathType Leaf) {
            Remove-Item -LiteralPath $temporaryExportPath -Force
        }
    }
    foreach ($path in @($generatedSource, "$generatedSource.meta")) {
        if (Test-Path -LiteralPath $path -PathType Leaf) {
            Remove-Item -LiteralPath $path -Force
        }
    }
    if (Test-Path -LiteralPath "$generatedDirectory.meta" -PathType Leaf) {
        Remove-Item -LiteralPath "$generatedDirectory.meta" -Force
    }
    if (Test-Path -LiteralPath $generatedDirectory -PathType Container) {
        if (@(Get-ChildItem -LiteralPath $generatedDirectory -Force).Count -eq 0) {
            Remove-Item -LiteralPath $generatedDirectory -Force
        }
    }
}
