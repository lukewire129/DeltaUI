<#
.SYNOPSIS
    Automated agent eval runner: agents build Nuri apps from prompt fixtures; compiler and process gates judge the result.

.DESCRIPTION
    Two modes:
      NuGet mode (default): scaffold from the dotnet new templates, optionally inject the repo skill.
      Repo mode (-FromRepo): clone this repository and ask the agent to build an app under apps/
      following AGENTS.md application mode, exactly like a user handing the repo to an agent.

    For each prompt in eval/prompts.json:
      1. prepare the workspace (scaffold or clone)
      2. run one coding agent headlessly with the prompt (claude / opencode / codex)
      3. gate: dotnet build -c Release must exit 0
      4. gate: the produced exe must stay alive for -RunSeconds (no startup crash)
      5. append a row to eval/results.csv and print a summary

.EXAMPLE
    pwsh eval/run-eval.ps1 -Agent claude
    pwsh eval/run-eval.ps1 -Agent opencode -NoSkill
    pwsh eval/run-eval.ps1 -Agent claude -FromRepo              # repo-handoff scenario
    pwsh eval/run-eval.ps1 -SkipAgent -Ids 1,5 -RunSeconds 3    # plumbing self-test
    pwsh eval/run-eval.ps1 -FromRepo -SkipAgent -Ids 1 -RunSeconds 3   # repo plumbing self-test (builds the HelloNuri seed)
#>
param(
    [ValidateSet('claude', 'opencode', 'codex')]
    [string]$Agent = 'claude',
    [string]$Ids = '',
    [switch]$NoSkill,
    [switch]$SkipAgent,
    [switch]$FromRepo,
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

$baseCondition = if ($NoSkill) { 'no-skill' } else { 'skill' }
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
        'claude'   { $exe = 'claude';   $agentArgs = @('-p', $Message, '--dangerously-skip-permissions') }
        'opencode' { $exe = 'opencode'; $agentArgs = @('run', $Message) }
        'codex'    { $exe = 'codex';    $agentArgs = @('exec', '--full-auto', $Message) }
    }

    $proc = Start-Process -FilePath $exe -ArgumentList $agentArgs -WorkingDirectory $WorkDir `
        -RedirectStandardOutput $LogFile -RedirectStandardError "$LogFile.err" `
        -NoNewWindow -PassThru
    if (-not $proc.WaitForExit($AgentTimeoutMinutes * 60000)) {
        $proc | Stop-Process -Force -ErrorAction SilentlyContinue
        return -1
    }
    return $proc.ExitCode
}

if (-not $FromRepo) { Ensure-Templates }

$nugetPreamble = 'Work only in the current directory. The project EvalApp is already scaffolded from the Nuri template. Implement the request inside this project, then verify with: dotnet build -c Release.'
$repoPreamble = 'Work only in the current directory, which is a clone of the Nuri repository. First read AGENTS.md (Work Modes: application mode), apps/README.md, and skills/nuri/SKILL.md. Create your application under apps/ with ProjectReference to the src renderer projects, and do not modify library sources. Verify with: dotnet build -c Release on your app project.'
$results = @()

foreach ($p in $prompts) {
    if ($FromRepo) {
        $condition = 'repo'
        $work = Join-Path $OutDir ("p{0}-repo" -f $p.id)
        if (Test-Path $work) { Remove-Item -Recurse -Force $work }
        $repoUrl = 'file:///' + ($repoRoot -replace '\\', '/')
        git -c protocol.file.allow=always clone --quiet --depth 1 -- $repoUrl $work
        if ($LASTEXITCODE -ne 0) { Write-Error "git clone failed for prompt $($p.id)"; exit 1 }
        $preamble = $repoPreamble
        Write-Host ("--- prompt {0} (repo mode) ---" -f $p.id) -ForegroundColor Cyan
    } else {
        $condition = $baseCondition
        $work = Join-Path $OutDir ("p{0}-{1}" -f $p.id, $condition)
        if (Test-Path $work) { Remove-Item -Recurse -Force $work }
        New-Item -ItemType Directory -Force -Path $work | Out-Null
        dotnet new $p.template -n EvalApp -o $work --nuriVersion $NuriVersion | Out-Null

        if (-not $NoSkill) {
            foreach ($skillRoot in @('.claude/skills', '.agents/skills')) {
                $dest = Join-Path $work ($skillRoot -replace '/', '\')
                New-Item -ItemType Directory -Force -Path (Join-Path $dest 'nuri') | Out-Null
                Copy-Item (Join-Path $repoRoot 'skills\nuri\*') (Join-Path $dest 'nuri') -Recurse -Force
            }
        }
        $preamble = $nugetPreamble
        Write-Host ("--- prompt {0} ({1}, {2}) ---" -f $p.id, $p.template, $condition) -ForegroundColor Cyan
    }

    $agentExit = 'skipped'
    $notes = ''
    if (-not $SkipAgent) {
        $message = "$preamble`n`n$($p.prompt)"
        $agentExit = Get-AgentExitCode -WorkDir $work -Message $message -LogFile (Join-Path $work 'agent.log')
        if ($agentExit -eq -1) { $notes = 'agent timeout' }
    }

    if ($FromRepo) {
        $appsDir = Join-Path $work 'apps'
        $projects = @(Get-ChildItem $appsDir -Recurse -Filter '*.csproj' -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -notmatch '\\HelloNuri\\' })
        if ($projects.Count -eq 0) {
            # plumbing mode or agent produced nothing: fall back to the tracked seed
            $projects = @(Get-ChildItem $appsDir -Recurse -Filter '*.csproj' -ErrorAction SilentlyContinue)
            if ($projects.Count -gt 0 -and -not $SkipAgent) { $notes = ($notes + ' no new app project').Trim() }
        }
    } else {
        $projects = @(Get-ChildItem $work -Filter '*.csproj' | Select-Object -First 1)
    }

    $build = 'fail'
    if ($projects.Count -gt 0) {
        $build = 'pass'
        foreach ($proj in $projects) {
            dotnet build $proj.FullName -c Release *> (Join-Path $work ("build-{0}.log" -f $proj.BaseName))
            if ($LASTEXITCODE -ne 0) {
                $build = 'fail'
                $notes = ($notes + ' build errors').Trim()
                break
            }
        }
    } else {
        $notes = ($notes + ' no project found').Trim()
    }

    $run = 'fail'
    if ($build -eq 'pass') {
        $proj = $projects[0]
        $binDir = Join-Path $proj.DirectoryName 'bin'
        $exe = Get-ChildItem $binDir -Recurse -Filter ($proj.BaseName + '.exe') -ErrorAction SilentlyContinue |
            Sort-Object { $_.FullName -notmatch '\\Release\\' } | Select-Object -First 1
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

    $template = if ($FromRepo) { 'repo' } else { $p.template }
    $row = [pscustomobject]@{
        date = (Get-Date -Format 's'); agent = $Agent; skill = $condition; promptId = $p.id
        template = $template; agentExit = $agentExit; build = $build; run = $run; notes = $notes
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
