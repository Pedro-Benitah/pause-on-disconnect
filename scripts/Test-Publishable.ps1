#Requires -Version 5.1
<#
.SYNOPSIS
    Fails if tracked files or commit identities contain personal data: user-profile paths, e-mail
    addresses other than GitHub noreply ones, or committed logs and settings.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Set-Location (Join-Path $PSScriptRoot '..')

$problems = New-Object System.Collections.Generic.List[string]
$files = git ls-files
if ($LASTEXITCODE -ne 0) { throw 'git ls-files failed' }

$binary = '\.(ico|png|jpg|gif|exe|dll|zip)$'
$profilePath = '(?i)\b[a-z]:\\+users\\+(?!public\b)[^\\\s"''`<>]+'
$email = '[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}'
# GitHub noreply addresses only (noreply@github.com authors web-UI merges)
$allowedEmail = '(@users\.noreply\.github\.com|^noreply@github\.com)$'

foreach ($file in $files) {
    if ($file -match '\.(log|tmp)$' -or $file -match '(^|/)settings\.json$') {
        $problems.Add("$file : logs and personal settings must not be committed")
        continue
    }
    if ($file -match $binary) { continue }
    $lineNumber = 0
    foreach ($line in [IO.File]::ReadAllLines((Resolve-Path $file))) {
        $lineNumber++
        if ($line -match $profilePath) { $problems.Add("${file}:$lineNumber : user-profile path '$($Matches[0])'") }
        foreach ($m in [regex]::Matches($line, $email)) {
            if ($m.Value -notmatch $allowedEmail) { $problems.Add("${file}:$lineNumber : e-mail address '$($m.Value)'") }
        }
    }
}

$identities = git log --format='%ae%n%ce' | Sort-Object -Unique
foreach ($identity in $identities) {
    if ($identity -and $identity -notmatch $allowedEmail) {
        $problems.Add("commit identity '$identity' is not a GitHub noreply address")
    }
}

if ($problems.Count -gt 0) {
    $problems | ForEach-Object { Write-Host "  $_" }
    throw "$($problems.Count) publishing problem(s) found"
}
Write-Host "OK  $(@($files).Count) tracked files and $(@($identities).Count) commit identities are publishable"
