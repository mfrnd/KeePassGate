<#
.SYNOPSIS
    Checks the section anchors the design documents are referred to by.

.DESCRIPTION
    A reference to "the part of `DESIGN.md` about resolution" is a reference nobody can follow
    mechanically: it survives the section being renamed, moved or split without ever pointing
    anywhere different, and nothing anywhere reports that it has stopped being true. An anchor is
    the same reference with a handle on it. Every section of the documents that settle things
    carries a number, every number is unique and permanent, and one of them is a single grep away
    from the paragraph that defines it and from every place that leans on it.

    The routing document settles things as well, and is anchored differently. `openapi.yaml` has
    no headings and a key on every line, so a number there sits at the end of a comment line
    between keys, beside what it names, and only what something cites carries one. Numbering
    every operation, schema and response would put a handle on every line of the routing table
    for the sake of the few that are ever pointed at.

    The numbers are flat rather than hierarchical, and that is the whole point of them. A section
    numbered by where it sits has to be renumbered when something is inserted above it, which
    silently rewrites every reference that was correct the day before. A flat number is allocated
    once, above the highest one its document has used, and never changes and is never reused, so a
    reference is wrong only when somebody deletes what it points at, which is the case worth
    hearing about.

    Each document owns a hundred, so a number shows which document it is in before anything is
    looked up.

    This script checks that:

      - every section of an anchored Markdown document carries an anchor;
      - every anchor is inside its own document's hundred;
      - no anchor is defined twice, anywhere;
      - every reference resolves to an anchor that exists;
      - no new anchor takes a number at or below the highest the document has ever used.

    The working tree cannot show the last of those on its own, so it is asked of the history. A gap
    is not evidence of anything: a number is never reused after the section holding it is deleted,
    so gaps accumulate and are supposed to. A low number is wrong when it is new, and the ceiling
    it has to clear is the highest number the document has **ever** carried, not the highest it
    carries now. New means absent from the copy of the document in the commit it is compared with,
    below, so a deleted section's number put on another section is refused like any other, and a
    section restored under a heading it once had keeps its number. If there is no repository, no
    earlier commit, or no earlier copy of the document, nothing is reported, because those are
    states where nothing can be known rather than states where something is wrong. A shallow clone
    is named, and a git that fails is refused.

    The section sign is built from its code point rather than written down, because this file is
    UTF-8 without a mark and Windows PowerShell reads such a file as the system code page. A
    literal would work in the editor, work in the tests, and match nothing on somebody else's
    machine.

.PARAMETER Root
    The repository root. Everything is reported relative to it.
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)] [string] $Root
)

$ErrorActionPreference = 'Stop'

$sign = [char] 0x00A7

# The documents that settle things, each with the hundred it allocates from. A document is checked
# only if it is present: `API.md` arrived with the routes it describes, well after the other three,
# and a gate demanding it from the first commit would fail every commit before it.
# Keys are written with forward slashes, which `Join-Path` and git both take on every platform.
$routing = 'src/KeePassGate/Spec/openapi.yaml'
$blocks = [ordered] @{
    'DESIGN.md'  = 100
    'CA.md'      = 200
    'PAIRING.md' = 300
    'API.md'     = 400
    $routing     = 500
    'STORE.md'   = 600
}

# Returns the pattern of the lines a definition may sit on. A Markdown document defines an anchor at
# the end of a heading below the title, and every such heading has to carry one. The routing
# document defines an anchor at the end of a comment line, and a comment without one is only a
# comment. A `#` inside a block scalar is text a client reads rather than a comment, and the pattern
# cannot tell the two apart by itself: an indented line opening with `#` inside a description would
# be read as a site, which is one more reason a description holds no section sign at all.
function Get-Site([string] $document) {
    if ($document -eq $routing) {
        return '^\s*#'
    }

    return '^#{2,3} '
}

# All text files the repository has, as `RepositoryFiles.ps1` gets them from git.
$files = @(& (Join-Path $PSScriptRoot 'RepositoryFiles.ps1') -Root $Root)

$definition = " $sign(\d{3})`$"
$reference = "$sign(\d{3})"

$problems = @()

# Pass one: the definitions. An anchor is defined by sitting at the end of a heading, and nowhere
# else, so that what a number names is always a section and never a sentence about one. In the
# routing document the comment beside a key stands in for the heading, for the same reason.
$defined = @{}
$missing = @{}
$highest = @{}
foreach ($document in $blocks.Keys) {
    $path = Join-Path $Root $document
    if (-not (Test-Path $path)) {
        continue
    }

    $base = $blocks[$document]
    $highest[$document] = $base
    $missing[$document] = @()
    $site = Get-Site $document

    $number = 0
    foreach ($line in Get-Content -Path $path -Encoding UTF8) {
        $number++

        # Level one is the document's own title, and the one divider inside `DESIGN.md`. Neither is
        # a section anybody cites, and both would take a number that then has to mean something.
        if ($line -notmatch $site) {
            continue
        }

        # A comment in the routing document that ends in a number is a definition, so one ending in
        # a citation of another document is reported below as outside this document's block, which
        # is the right answer: a citation in a comment is written where it does not end the line.
        $anchor = [regex]::Match($line, $definition)
        if (-not $anchor.Success) {
            if ($document -ne $routing) {
                $missing[$document] += $number
            }

            continue
        }

        $value = [int] $anchor.Groups[1].Value
        if ($value -lt $base -or $value -gt ($base + 99)) {
            $problems += "${document}:${number}: section $value is outside this document's block, which is $base to $($base + 99)."
            continue
        }

        if ($defined.ContainsKey($value)) {
            $problems += "${document}:${number}: section $value is already defined at $($defined[$value])."
            continue
        }

        $defined[$value] = "${document}:${number}"
        if ($value -gt $highest[$document]) {
            $highest[$document] = $value
        }
    }
}

# Reported after the whole document has been read, so that the number to use is the one that is
# actually free rather than the one that was free when the first gap was found.
foreach ($document in $missing.Keys) {
    foreach ($line in $missing[$document]) {
        $next = $highest[$document] + 1
        $problems += "${document}:${line}: this section has no anchor. The next free number here is $next."
    }
}

# Pass one and a half: a number that fills a gap.
#
# Asked of the history rather than of the tree. A gap is legitimate and proves nothing on its own,
# and the ceiling a new number has to clear is the highest the document has ever carried, including
# numbers whose sections have since gone. `git log -p` over the one file collects every anchor ever
# added to it, which is one call per document.
#
# Compared against the commit when the document has been edited, and against the commit before it
# when it has not, so the same check answers both "before I commit this" and "did that commit do
# it".
#
# Every git call runs under `Continue`, and reads as UTF-8. A native command writing to stderr
# becomes a terminating error under `Stop`, and git warns about line endings whenever it touches a
# file; and a native command's output is decoded with the console's encoding, which on a system code
# page turns every section sign into two characters and makes the ceiling collapse to the document's
# base. Both of those were met while writing this. `BuildStepProbe.ps1` on
# `spikes/build-environment` reproduces the first.
#
# A shallow clone holds a part of that history, so the numbers are not held against it, and the
# output names that. Everywhere else a git call that fails stops the check, since an empty answer
# reads as a document with nothing to refuse.
$quietly = $ErrorActionPreference

function Read-Git {
    param([string[]] $Arguments, [switch] $MayFail)

    $spelling = [Console]::OutputEncoding
    Push-Location $Root
    try {
        $ErrorActionPreference = 'Continue'
        [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
        $answer = @(& git @Arguments 2>$null)
        $failed = $LASTEXITCODE -ne 0

        # `Invoke-Step` reads the exit code once this script returns, and a failure is answered here.
        $global:LASTEXITCODE = 0
    }
    finally {
        [Console]::OutputEncoding = $spelling
        $ErrorActionPreference = $quietly
        Pop-Location
    }

    if ($failed -and -not $MayFail) {
        throw "git $($Arguments -join ' ') failed, so nothing tells whether a section number was used before."
    }

    if (-not $failed) {
        $answer
    }
}

# Nothing at all where there is no repository or no commit yet.
$shallow = Read-Git 'rev-parse', '--is-shallow-repository', 'HEAD' -MayFail | Select-Object -First 1
if ($shallow -eq 'true') {
    Write-Host '  a shallow clone: no section number is held against the history.' -ForegroundColor Yellow
}

if ($shallow -eq 'false') {
    $compared = 0
    $read = 0
    foreach ($document in $blocks.Keys) {
        $path = Join-Path $Root $document
        if (-not (Test-Path $path)) {
            continue
        }

        # The same site as pass one, read off a line `git log -p` added.
        $site = Get-Site $document
        $addition = '^\+' + $site.Substring(1) + ".* $sign(\d{3})$"

        # An edit staged already counts as an edit.
        $baseline = if (Read-Git 'status', '--porcelain', '--', $document) {
            'HEAD'
        }
        else {
            @("$(Read-Git 'log', '-1', '--format=%P')" -split ' ')[0]
        }

        if (-not $baseline -or -not (Read-Git 'ls-tree', '--name-only', $baseline, '--', $document)) {
            continue
        }

        # The document as the baseline holds it, since a number is new when the baseline does not
        # define it, whether or not some earlier commit ever did.
        $held = Read-Git 'show', "${baseline}:$document"
        $history = Read-Git 'log', '-p', '--format=', $baseline, '--', $document

        # Every heading each number was ever added under, and the ceiling over all of them.
        $spent = @{}
        $ceiling = $blocks[$document]
        foreach ($line in $history) {
            $anchor = [regex]::Match($line, $addition)
            if (-not $anchor.Success) {
                continue
            }

            $value = [int] $anchor.Groups[1].Value
            if (-not $spent.ContainsKey($value)) {
                $spent[$value] = @{}
            }

            $spent[$value][$line.Substring(1)] = $true
            if ($value -gt $ceiling) {
                $ceiling = $value
            }
        }

        $compared++
        $read += $spent.Count

        $standing = @{}
        foreach ($line in $held) {
            if ($line -notmatch $site) {
                continue
            }

            $anchor = [regex]::Match($line, $definition)
            if ($anchor.Success) {
                $standing[[int] $anchor.Groups[1].Value] = $true
            }
        }

        # **New is what the baseline does not define**, so a number whose section was deleted is
        # new when it comes back, and is refused unless it comes back under a heading it was once
        # added with: that is the section restored, a revert among the ways, rather than the
        # number reused. A number never used at all, below the ceiling, is refused as before.
        $number = 0
        foreach ($line in Get-Content -Path $path -Encoding UTF8) {
            $number++
            if ($line -notmatch $site) {
                continue
            }

            $anchor = [regex]::Match($line, $definition)
            if (-not $anchor.Success) {
                continue
            }

            $value = [int] $anchor.Groups[1].Value
            if ($standing.ContainsKey($value) -or $value -gt $ceiling) {
                continue
            }

            if (-not $spent.ContainsKey($value)) {
                $problems += "${document}:${number}: section $value is new, and $ceiling is the highest this document has ever used. A number is taken above that and never reused, so the number here is $($ceiling + 1)."
            }
            elseif (-not $spent[$value].ContainsKey($line)) {
                $problems += "${document}:${number}: section $value was deleted and is back under another heading. A number is never reused, so a section restored keeps a heading it had, and a new section takes $($ceiling + 1)."
            }
        }
    }

    # A section sign decoded wrong matches no line of any document, and every number would pass.
    if ($compared -gt 0 -and $read -eq 0) {
        throw 'The history of the design documents shows no section number, so it could not be read.'
    }
}

# Pass two: the references. Everything that is not a definition is one, including the ones inside
# the anchored documents themselves, which cite each other more than anything else does.
$references = 0
foreach ($file in $files) {
    # A tool that looks for a token holds the token. This one explains the form in its own header,
    # and an explanation owes nobody a section.
    if ($file.FullName.EndsWith([IO.Path]::Combine('tools', 'Anchors.ps1'))) {
        continue
    }

    $relative = $file.FullName.Substring($Root.Length).TrimStart([IO.Path]::DirectorySeparatorChar)
    $key = $relative.Replace([IO.Path]::DirectorySeparatorChar, '/')
    $anchored = $blocks.Contains($key)
    $site = Get-Site $key

    $number = 0
    foreach ($line in Get-Content -Path $file.FullName -Encoding UTF8) {
        $number++
        if ($line.IndexOf($sign) -lt 0) {
            continue
        }

        # A definition is not a reference to itself.
        $body = if ($anchored -and $line -match $site) {
            [regex]::Replace($line, $definition, '')
        }
        else {
            $line
        }

        foreach ($hit in [regex]::Matches($body, $reference)) {
            $references++
            $value = [int] $hit.Groups[1].Value
            if (-not $defined.ContainsKey($value)) {
                $problems += "${relative}:${number}: section $value is not a section of any document."
            }
        }

        # A section sign with no number after it is somebody meaning to cite and not citing.
        if ([regex]::IsMatch($body, "$sign(?!\d{3})")) {
            $problems += "${relative}:${number}: a reference is the section sign followed by three digits."
        }
    }
}

if ($problems.Count -gt 0) {
    foreach ($problem in $problems) {
        Write-Host "  $problem" -ForegroundColor Red
    }

    throw "$($problems.Count) anchor problem(s)."
}

Write-Host "  $($defined.Count) anchors, $references references, all resolving."
