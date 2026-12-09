param(
    [string]$PackageRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$GodotExe = 'D:\STEAM\steamapps\common\Godot Engine\godot.windows.opt.tools.64.exe'
)
$ErrorActionPreference = 'Stop'
$PackageRoot = [IO.Path]::GetFullPath($PackageRoot)
$projectPath = Join-Path $PackageRoot 'engine_test'
$importPath = Join-Path $projectPath 'imports'
$qaPath = Join-Path $PackageRoot 'qa'
$previewPath = Join-Path $PackageRoot 'previews'
foreach ($directory in @($projectPath, $importPath, $qaPath, $previewPath)) {
    [IO.Directory]::CreateDirectory($directory) | Out-Null
}
# Keep the Steam build's self-contained editor settings and shader cache inside
# this independent test project.  This local tool cache is NOT a pack dependency
# and should be excluded from distribution ZIPs.
$privateEnginePath = Join-Path $projectPath '.runtime'
[IO.Directory]::CreateDirectory($privateEnginePath) | Out-Null
[IO.File]::WriteAllText((Join-Path $privateEnginePath '.gdignore'), '')
[IO.File]::WriteAllText((Join-Path $privateEnginePath '._sc_'), '')
$engineCopy = Join-Path $privateEnginePath ([IO.Path]::GetFileName($GodotExe))
if (-not (Test-Path -LiteralPath $engineCopy)) {
    Copy-Item -LiteralPath $GodotExe -Destination $engineCopy
}
$steamLibrary = Join-Path (Split-Path -Parent $GodotExe) 'steam_api64.dll'
if (Test-Path -LiteralPath $steamLibrary) {
    Copy-Item -LiteralPath $steamLibrary -Destination (Join-Path $privateEnginePath 'steam_api64.dll') -Force
}
$GodotExe = $engineCopy
$userCachePath = Join-Path $privateEnginePath 'user_cache'
[IO.Directory]::CreateDirectory($userCachePath) | Out-Null
$launchOptions = @{ FilePath = $GodotExe; WindowStyle = 'Hidden'; PassThru = $true }
if ((Get-Command Start-Process).Parameters.ContainsKey('Environment')) {
    # Override only the child process environment, never the caller's profile.
    $launchOptions.Environment = @{ APPDATA = $userCachePath; LOCALAPPDATA = $userCachePath }
}
$sceneSource = Join-Path $PackageRoot 'exports\Chinese_Teahouse_Example.glb'
if (-not (Test-Path -LiteralPath $sceneSource)) { throw "Scene export is missing: $sceneSource" }
Copy-Item -LiteralPath $sceneSource -Destination (Join-Path $importPath 'Chinese_Teahouse_Example.glb') -Force
$sampleRecords = @()
foreach ($assetId in @('A02','A04','B06','B07','C01','C02','C09','D10','E01','E05')) {
    $models = @(Get-ChildItem -LiteralPath (Join-Path $PackageRoot 'exports\glb') -Filter ($assetId + '_*.glb') -File)
    if ($models.Count -ne 1) { throw "Expected one export for $assetId, found $($models.Count)." }
    Copy-Item -LiteralPath $models[0].FullName -Destination (Join-Path $importPath $models[0].Name) -Force
    $sampleRecords += @{ id = $assetId; path = ('res://imports/' + $models[0].Name); sha256 = (Get-FileHash -LiteralPath $models[0].FullName -Algorithm SHA256).Hash }
}
$imports = @{ scene = 'res://imports/Chinese_Teahouse_Example.glb'; scene_sha256 = (Get-FileHash -LiteralPath $sceneSource -Algorithm SHA256).Hash; samples = $sampleRecords }
[IO.File]::WriteAllText((Join-Path $projectPath 'sample_imports.json'), ($imports | ConvertTo-Json -Depth 6), [Text.UTF8Encoding]::new($false))
$importLog = Join-Path $qaPath 'godot_import.log'
$runtimeLog = Join-Path $qaPath 'godot_runtime.log'
$importArgs = @('--headless','--editor','--import','--path',('"' + $projectPath + '"'),'--log-file',('"' + $importLog + '"'))
$importProcess = Start-Process @launchOptions -ArgumentList $importArgs -Wait
if ($importProcess.ExitCode -ne 0) { throw "Godot import returned exit code $($importProcess.ExitCode). See $importLog" }
$runArgs = @('--path',('"' + $projectPath + '"'),'--rendering-method','gl_compatibility','--audio-driver','Dummy','--log-file',('"' + $runtimeLog + '"'))
$runProcess = Start-Process @launchOptions -ArgumentList $runArgs
if (-not $runProcess.WaitForExit(180000)) {
    Stop-Process -Id $runProcess.Id -Force
    throw 'The isolated Godot validation runtime exceeded 180 seconds.'
}
$runProcess.Refresh()
if ($runProcess.ExitCode -ne 0) { throw "Godot runtime returned exit code $($runProcess.ExitCode). See $runtimeLog" }
$reportPath = Join-Path $qaPath 'godot_validation.json'
if (-not (Test-Path -LiteralPath $reportPath)) { throw 'Godot did not write its validation report.' }
$report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
$hostDiagnostics = @(
    foreach ($logPath in @($importLog, $runtimeLog)) {
        if (Test-Path -LiteralPath $logPath) {
            Get-Content -LiteralPath $logPath | Where-Object { $_ -match '^ERROR:' }
        }
    }
) | Select-Object -Unique
$report | Add-Member -NotePropertyName host_startup_diagnostics -NotePropertyValue @($hostDiagnostics) -Force
$report | Add-Member -NotePropertyName validation_scope -NotePropertyValue 'Actual Windows GL Compatibility load, render, materials, bounds and ten samples; no gameplay, collision or navigation certification.' -Force
[IO.File]::WriteAllText($reportPath, ($report | ConvertTo-Json -Depth 20), [Text.UTF8Encoding]::new($false))
if (-not $report.completed) { throw ('Godot validation failed: ' + ($report.errors -join '; ')) }
if (-not (Test-Path -LiteralPath (Join-Path $previewPath '07_godot_runtime.png'))) { throw 'The actual graphical runtime screenshot was not produced.' }
Write-Output ('Godot validation passed: {0} scene meshes, {1} representative models, actual {2} screenshot.' -f $report.scene.mesh_instances, $report.samples.Count, $report.display_server)
