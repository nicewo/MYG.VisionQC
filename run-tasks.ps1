# MYG.VisionQC task loop — runs tasks/T*.md one by one with Claude Code CLI.
# Usage:  .\run-tasks.ps1            (all pending tasks)
#         .\run-tasks.ps1 -Only T18  (single task)
#         .\run-tasks.ps1 -DryRun    (just list)
param([string]$Only = "", [switch]$DryRun, [int]$DefaultTurns = 30)

$ErrorActionPreference = "Continue"
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$OutputEncoding = [System.Text.Encoding]::UTF8
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force "tasks\done", "logs" | Out-Null
if (-not (Test-Path ".git")) { git init -q; git add -A; git commit -qm "Plan: spec + tasks" }

$allowed = "Read,Edit,Write,Glob,Grep,Bash(dotnet:*),Bash(mkdir:*),Bash(git status:*),Bash(git diff:*)"

# Returns $true if the agent finished normally, $false if it hit the turn limit.
function Invoke-Claude([string]$prompt, [string]$model, [int]$turns, [string]$log) {
    "`n===== $(Get-Date -Format s) model=$model turns=$turns =====" | Out-File $log -Append -Encoding utf8
    $out = $prompt | claude -p --model $model --max-turns $turns --permission-mode acceptEdits --allowedTools $allowed 2>&1 | Out-String
    $out | Out-File $log -Append -Encoding utf8
    ($out -split "`n" | Where-Object { $_.Trim() } | Select-Object -Last 4) | ForEach-Object { Write-Host "    $_" }
    return -not ($out -match "Reached max turns")
}

function Test-Build {
    $sln = if (Test-Path "MYG.VisionQC.slnx") { "MYG.VisionQC.slnx" } elseif (Test-Path "MYG.VisionQC.sln") { "MYG.VisionQC.sln" } else { $null }
    if (-not $sln) { return @{ Ok = $false; Out = "solution file missing" } }
    $out = dotnet build $sln -v q --nologo 2>&1 | Out-String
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
    $text  = Get-Content $t.FullName -Raw -Encoding utf8
    $model = if ($text -match '(?m)^model:\s*(\w+)') { $Matches[1] } else { "haiku" }
    $turns = if ($text -match '(?m)^max_turns:\s*(\d+)') { [int]$Matches[1] } else { $DefaultTurns }
    $log   = "logs\$($t.BaseName).log"
    $taskPath = $t.FullName -replace '\\','/'
    Write-Host "`n>>> $($t.BaseName)  [$model, $turns turns]" -ForegroundColor Cyan
    if ($DryRun) { continue }

    $sw = [Diagnostics.Stopwatch]::StartNew()
    $finished = Invoke-Claude $text $model $turns $log

    # Turn limit hit -> one continuation run (same model) that resumes from the current diff.
    if (-not $finished) {
        Write-Host "    max turns reached -> continuing" -ForegroundColor Yellow
        $cont = "Continue task file $taskPath. It was interrupted by the turn limit. Run 'git status' and 'git diff --stat' first, do NOT redo finished parts, complete only what is missing, then build. Task:`n$text"
        $finished = Invoke-Claude $cont $model $turns $log
    }

    $r = Test-Build
    if (-not $r.Ok) {
        $fixModel = if ($model -eq "haiku") { "sonnet" } else { "opus" }
        Write-Host "    build/test failed -> repair with $fixModel" -ForegroundColor Yellow
        $tail = ($r.Out -split "`n" | Select-Object -Last 60) -join "`n"
        $fix = "Task $taskPath was just implemented but build/tests fail. Fix ONLY what is needed. Errors:`n$tail"
        [void](Invoke-Claude $fix $fixModel 20 $log)
        $r = Test-Build
    }

    if (-not $r.Ok -or -not $finished) {
        $why = if (-not $r.Ok) { "build/test failing" } else { "task still incomplete (max turns twice)" }
        Write-Host "    STOPPED: $why. Task stays in tasks\. See $log" -ForegroundColor Red
        if (-not $r.Ok) { ($r.Out -split "`n" | Select-Object -Last 30) -join "`n" | Write-Host }
        git add -A | Out-Null; git commit -qm "WIP $($t.BaseName) ($why)" | Out-Null
        exit 1
    }

    Move-Item $t.FullName "tasks\done\" -Force
    git add -A | Out-Null
    git commit -qm "$($t.BaseName) ($model)" | Out-Null
    Write-Host ("    OK in {0:n0}s" -f $sw.Elapsed.TotalSeconds) -ForegroundColor Green
}
Write-Host "`nAll tasks finished. Push with: git push" -ForegroundColor Green
