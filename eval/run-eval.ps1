<#
.SYNOPSIS
    Automated agent eval runner: agents build Nuri apps from prompt fixtures; compiler and process gates judge the result.

.DESCRIPTION
    For each prompt in eval/prompts.json:
      1. scaffold a fresh app from the Nuri dotnet new templates
      2. optionally install the repo skill into the workspace (.claude/skills and .agents/skills)
      3. run one coding agent headlessly with the prompt (claude / opencode / codex)
      4. gate: dotnet build -c Release must exit 0
      5. gate: the produced exe must stay alive for -RunSeconds (no startup crash)
      6. append a row to eval/results.csv and print a summary

.EXAMPLE
    pwsh eval/run-eval.ps1 -Agent claude
    pwsh eval/run-eval.ps1 -Agent opencode -Ids 1,2 -NoSkill
    pwsh eval/run-eval.ps1 -SkipAgent -Ids 1,5 -RunSeconds 3   # plumbing self-test on untouched templates
#>
param(
    [ValidateSet('claude', 'opencode', 'codex')]
    [string]$Agent = 'claude',
    [string]$Ids = '',
    [switch]$NoSkill,
    [switch]$SkipAgent,
    [string]$NuriVersion = '0.3.0',
    [int]$RunSeconds = 10,
    [int]$AgentTimeoutMinutes = 20,
    [string]$OutDir = ''
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$prompts = Get-Content (Join-Path $PSScriptRoot 'prompts.json') -Raw | ConvertFrom-Json
$idList = if ($Ids) { @($Ids -split '[,;]' | ForEach-Object { [int]$_.Trim() }) } else { @() }
if ($idList.Count -gt 0) { $prompts = @($prompts | Where-Object { $idList -contains $_.id }) }
if (-not $prompts -or $prompts.Count -eq 0) { Write-Error 'No prompts selected.'; exit 1 }

if (-not $OutDir) {
    $OutDir = Join-Path ([System.IO.Path]::GetTempPath()) ("nuri-eval\" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
}
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$skillCondition = if ($NoSkill) { 'no-skill' } else { 'skill' }
$resultsFile = Join-Path $PSScriptRoot 'results.csv'
if (-not (Test-Path $resultsFile)) {
    'date,agent,skill,promptId,template,agentExit,build,run,notes' | Set-Content $resultsFile -Encoding utf8
}

function Ensure-Templates {
    $listed = dotnet new list nuri.wpf 2>$null | Out-String
    if ($listed -match 'nuri\.wpf') { return }

    Write-Host 'Nuri templates not installed; packing and installing from source...' -ForegroundColor Yellow
    $pkgDir = Join-Path $env:TEMP 'nuri-eval-packages'
    dotnet pack (Join-Path $repoRoot 'src/Nuri.Template/Nuri.Template.csproj') -c Release -o $pkgDir | Out-Null
    $pkg = Get-ChildItem $pkgDir -Filter 'Nuri.Templates.*.nupkg' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    dotnet new install $pkg.FullName | Out-Null
}

function Get-AgentExitCode {
    param([string]$WorkDir, [string]$Message, [string]$LogFile)

    switch ($Agent) {
        'claude'   { $exe = 'claude';   $args = @('-p', $Message, '--dangerously-skip-permissions') }
        'opencode' { $exe = 'opencode'; $args = @('run', $Message) }
        'codex'    { $exe = 'codex';    $args = @('exec', '--full-auto', $Message) }
    }

    $proc = Start-Process -FilePath $exe -ArgumentList $args -WorkingDirectory $WorkDir `
        -RedirectStandardOutput $LogFile -RedirectStandardError "$LogFile.err" `
        -NoNewWindow -PassThru
    if (-not $proc.WaitForExit($AgentTimeoutMinutes * 60000)) {
        $proc | Stop-Process -Force -ErrorAction SilentlyContinue
        return -1
    }
    return $proc.ExitCode
}

Ensure-Templates

$preamble = 'Work only in the current directory. The project EvalApp is already scaffolded from the Nuri template. Implement the request inside this project, then verify with: dotnet build -c Release.'
$results = @()

foreach ($p in $prompts) {
    $work = Join-Path $OutDir ("p{0}-{1}" -f $p.id, $skillCondition)
    if (Test-Path $work) { Remove-Item -Recurse -Force $work }
    New-Item -ItemType Directory -Force -Path $work | Out-Null

    Write-Host ("--- prompt {0} ({1}, {2}) ---" -f $p.id, $p.template, $skillCondition) -ForegroundColor Cyan
    dotnet new $p.template -n EvalApp -o $work --nuriVersion $NuriVersion | Out-Null

    if (-not $NoSkill) {
        foreach ($skillRoot in @('.claude/skills', '.agents/skills')) {
            $dest = Join-Path $work ($skillRoot -replace '/', '\')
            New-Item -ItemType Directory -Force -Path (Join-Path $dest 'nuri') | Out-Null
            Copy-Item (Join-Path $repoRoot 'skills\nuri\*') (Join-Path $dest 'nuri') -Recurse -Force
        }
    }

    $agentExit = 'skipped'
    $notes = ''
    if (-not $SkipAgent) {
        $message = "$preamble`n`n$($p.prompt)"
        $agentExit = Get-AgentExitCode -WorkDir $work -Message $message -LogFile (Join-Path $work 'agent.log')
        if ($agentExit -eq -1) { $notes = 'agent timeout' }
    }

    $csproj = Get-ChildItem $work -Filter '*.csproj' | Select-Object -First 1
    $build = 'fail'
    if ($csproj) {
        dotnet build $csproj.FullName -c Release *> (Join-Path $work 'build.log')
        if ($LASTEXITCODE -eq 0) { $build = 'pass' } else { $notes = ($notes + ' build errors').Trim() }
    }

    $run = 'fail'
    if ($build -eq 'pass') {
        $exe = Get-ChildItem (Join-Path $work 'bin') -Recurse -Filter 'EvalApp.exe' -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($exe) {
            $proc = Start-Process -FilePath $exe.FullName -PassThru
            $exitedEarly = $proc.WaitForExit($RunSeconds * 1000)
            if (-not $exitedEarly) {
                $run = 'pass'
                $proc | Stop-Process -Force -ErrorAction SilentlyContinue
            } else {
                $notes = ($notes + (" exited early code {0}" -f $proc.ExitCode)).Trim()
            }
        } else {
            $notes = ($notes + ' exe not found').Trim()
        }
    }

    $row = [pscustomobject]@{
        date = (Get-Date -Format 's'); agent = $Agent; skill = $skillCondition; promptId = $p.id
        template = $p.template; agentExit = $agentExit; build = $build; run = $run; notes = $notes
    }
    $results += $row
    $line = 'date={0},agent={1},skill={2},promptId={3},template={4},agentExit={5},build={6},run={7},notes={8}' -f `
        $row.date, $row.agent, $row.skill, $row.promptId, $row.template, $row.agentExit, $row.build, $row.run, ($row.notes -replace ',', ';')
    Add-Content $resultsFile $line -Encoding utf8
    Write-Host ("prompt {0}: build={1} run={2} {3}" -f $p.id, $build, $run, $notes)
}

Write-Host ''
Write-Host '=== Summary ===' -ForegroundColor Green
$results | Format-Table promptId, template, agentExit, build, run, notes -AutoSize
Write-Host ("Workspaces: {0}" -f $OutDir)
Write-Host ("Results appended to: {0}" -f $resultsFile)
