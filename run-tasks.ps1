# MYG.VisionQC task loop — runs tasks/T*.md one by one with Claude Code CLI.
# Usage:  .\run-tasks.ps1            (all pending tasks)
#         .\run-tasks.ps1 -Only T05  (single task)
#         .\run-tasks.ps1 -DryRun    (just list)
param([string]$Only = "", [switch]$DryRun, [int]$DefaultTurns = 30)

$ErrorActionPreference = "Continue"
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$OutputEncoding = [System.Text.Encoding]::UTF8
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force "tasks\done", "logs" | Out-Null
if (-not (Test-Path ".git")) { git init -q; git add -A; git commit -qm "Plan: spec + tasks" }

$allowed = "Read,Edit,Write,Glob,Grep,Bash(dotnet:*),Bash(mkdir:*),Bash(git status:*),Bash(git diff:*)"

function Invoke-Claude([string]$prompt, [string]$model, [int]$turns, [string]$log) {
    "`n===== $(Get-Date -Format s) model=$model =====" | Add-Content $log
    $prompt | claude -p --model $model --max-turns $turns --permission-mode acceptEdits --allowedTools $allowed 2>&1 |
        Tee-Object -FilePath $log -Append | Select-Object -Last 5
}

function Test-Build {
    if (-not (Test-Path "MYG.VisionQC.sln")) { return @{ Ok = $false; Out = "MYG.VisionQC.sln missing" } }
    $out = dotnet build MYG.VisionQC.sln -v q --nologo 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0) { return @{ Ok = $false; Out = $out } }
    if (Test-Path "tests\MYG.VisionQC.Tests") {
        $out = dotnet test tests\MYG.VisionQC.Tests --no-build -v q --nologo 2>&1 | Out-String
        if ($LASTEXITCODE -ne 0) { return @{ Ok = $false; Out = $out } }
    }
    return @{ Ok = $true; Out = "" }
}

$tasks = Get-ChildItem "tasks\T*.md" | Sort-Object Name
if ($Only) { $tasks = $tasks | Where-Object { $_.BaseName -like "$Only*" } }

foreach ($t in $tasks) {
    $text  = Get-Content $t.FullName -Raw
    $model = if ($text -match '(?m)^model:\s*(\w+)') { $Matches[1] } else { "haiku" }
    $turns = if ($text -match '(?m)^max_turns:\s*(\d+)') { [int]$Matches[1] } else { $DefaultTurns }
    $log   = "logs\$($t.BaseName).log"
    Write-Host "`n>>> $($t.BaseName)  [$model, $turns turns]" -ForegroundColor Cyan
    if ($DryRun) { continue }

    $sw = [Diagnostics.Stopwatch]::StartNew()
    Invoke-Claude $text $model $turns $log
    $r = Test-Build

    # One automatic repair attempt with a stronger model, fed only the error tail.
    if (-not $r.Ok) {
        $fixModel = if ($model -eq "haiku") { "sonnet" } else { "opus" }
        Write-Host "    build/test failed -> repair with $fixModel" -ForegroundColor Yellow
        $tail = ($r.Out -split "`n" | Select-Object -Last 60) -join "`n"
        $fix = "Task $($t.BaseName) was just implemented but build/tests fail. Fix ONLY what is needed. Task file: $($t.FullName -replace '\\','/'). Errors:`n$tail"
        Invoke-Claude $fix $fixModel 20 $log
        $r = Test-Build
    }

    if (-not $r.Ok) {
        Write-Host "    STILL FAILING. Stopped. See $log" -ForegroundColor Red
        ($r.Out -split "`n" | Select-Object -Last 30) -join "`n" | Write-Host
        exit 1
    }

    git add -A | Out-Null
    git commit -qm "$($t.BaseName) ($model)" | Out-Null
    Move-Item $t.FullName "tasks\done\" -Force
    git add -A | Out-Null; git commit -qm "done: $($t.BaseName)" | Out-Null
    Write-Host ("    OK in {0:n0}s" -f $sw.Elapsed.TotalSeconds) -ForegroundColor Green
}
Write-Host "`nAll tasks finished." -ForegroundColor Green
