<#
.SYNOPSIS
    Creates or updates every label the agent workflows use.

.DESCRIPTION
    The agent workflows in .github/workflows are started by labels, and they
    move labels to show where a run is. A workflow can create the labels it
    puts on, but no workflow can create the label that starts it, so a fresh
    copy of this repository needs this script run once.

    It is safe to run again: a label that exists gets the colour and
    description below, and nothing else on it changes. It needs the GitHub
    CLI (gh), signed in with an account that can manage labels.

    Keep this list in step with the workflows. Every `gh label create` in
    .github/workflows should have a line here, with the same colour and
    description.

.PARAMETER Repo
    The repository as OWNER/NAME. Leave it out to use the repository of the
    folder you run it from.

.PARAMETER DryRun
    Print what would be created or updated, and change nothing.

.EXAMPLE
    ./.github/setup-labels.ps1

.EXAMPLE
    ./.github/setup-labels.ps1 -Repo clearwater1968/ePostIt -DryRun
#>
[CmdletBinding()]
param(
    [string] $Repo,
    [switch] $DryRun
)

$ErrorActionPreference = 'Stop'

# Name, colour, description. Who puts each label on is in docs/agents/README.md.
$labels = @(
    # Triggers: a person adds them to start an agent.
    @{ Name = 'agent:explore';     Color = '5319E7'; Description = 'The factory explores this ticket' }
    @{ Name = 'agent:implement';   Color = '5319E7'; Description = 'Hand this issue to the implementer agent' }
    @{ Name = 'agent:review';      Color = '5319E7'; Description = 'Ask the review workflow to read this pull request' }
    # States: the workflows add and remove them.
    @{ Name = 'agent:in-progress'; Color = 'FBCA04'; Description = 'An agent is working on this right now' }
    @{ Name = 'agent:blocked';     Color = 'B60205'; Description = 'An agent run failed here. Its comment says how to retry' }
    @{ Name = 'needs-a-human';     Color = 'D93F0B'; Description = 'The factory stopped here' }
)

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
    throw 'The GitHub CLI (gh) is not installed. Get it from https://cli.github.com.'
}

if (-not $Repo) {
    $Repo = gh repo view --json nameWithOwner --jq .nameWithOwner
    if ($LASTEXITCODE -ne 0 -or -not $Repo) {
        throw 'Could not tell which repository this is. Run it inside the repository, or pass -Repo OWNER/NAME.'
    }
}

$existing = gh label list --repo $Repo --limit 500 --json name --jq '.[].name'
if ($LASTEXITCODE -ne 0) {
    throw "Could not read the labels of $Repo. Is gh signed in (gh auth status)?"
}

Write-Host "Labels for $Repo$(if ($DryRun) { ' (dry run: nothing changes)' })"
$failed = 0
foreach ($label in $labels) {
    $action = if ($existing -contains $label.Name) { 'update' } else { 'create' }
    Write-Host ("  {0,-6} {1,-18} #{2}  {3}" -f $action, $label.Name, $label.Color, $label.Description)
    if ($DryRun) { continue }

    # --force: create it, or update the colour and description if it exists.
    gh label create $label.Name --repo $Repo --color $label.Color --description $label.Description --force | Out-Null
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "Could not $action $($label.Name)."
        $failed++
    }
}

if ($failed -gt 0) {
    throw "$failed label(s) failed. See the warnings above."
}
Write-Host $(if ($DryRun) { 'Dry run done.' } else { 'Done.' })
