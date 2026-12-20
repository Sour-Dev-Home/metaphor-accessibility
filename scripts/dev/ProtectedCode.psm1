# The protection's sections of the game exe, which the Ghidra queries refuse to analyse (#2329, ADR 0010). Read from
# the exe's own section table, so a patch that moves them moves the refusal with them; scripts/dev/ghidra.ps1 reads the
# same exe whose hash names the project, which pins the map to the project's build.
#
# Protected: .text1, .xcode and .xtext by name, and every section from .text1's start on that the table marks as code
# (IMAGE_SCN_CNT_CODE) or executable (IMAGE_SCN_MEM_EXECUTE). On game build 548ddc95 those are .text1 itself and the
# small code-flagged sections after it (.sxdata, .link, .reloc and the rest), none of which the build analyses
# (section table read with Get-PeSections on 2026-12-20). The PE layout read here is Microsoft's "PE Format" page, as
# src/Metaphor.Core/ExeBytes.cs reads it through System.Reflection.PortableExecutable.

Set-StrictMode -Version Latest

$script:protectedNames = '.text1', '.xcode', '.xtext'
$script:codeFlags = 0x20 -bor 0x20000000

# The exe's image base and sections (Name, Start and End as RVAs, End exclusive, and Characteristics). Throws when the
# file isn't a PE32+ image with a section table inside the file.
function Get-PeSections([string] $Path) {
    # The headers only: the first 64 KB, not the whole exe (over 400 MB).
    $stream = [IO.File]::OpenRead($Path)
    try {
        $bytes = [byte[]]::new([Math]::Min($stream.Length, 0x10000))
        $read = 0
        while ($read -lt $bytes.Length) {
            $got = $stream.Read($bytes, $read, $bytes.Length - $read)
            if ($got -le 0) { break }
            $read += $got
        }
    }
    finally { $stream.Dispose() }
    function Read-U16([int] $At) { if ($At + 2 -gt $bytes.Length) { throw "$Path ends inside its headers" }; [BitConverter]::ToUInt16($bytes, $At) }
    function Read-U32([int] $At) { if ($At + 4 -gt $bytes.Length) { throw "$Path ends inside its headers" }; [BitConverter]::ToUInt32($bytes, $At) }
    if ($bytes.Length -lt 0x40 -or $bytes[0] -ne 0x4d -or $bytes[1] -ne 0x5a) { throw "$Path is not a PE image (no MZ header)" }
    $pe = [int](Read-U32 0x3c)
    if ($pe -lt 0 -or (Read-U32 $pe) -ne 0x4550) { throw "$Path is not a PE image (no PE signature)" }
    $count = Read-U16 ($pe + 6)
    $optionalSize = Read-U16 ($pe + 20)
    $optional = $pe + 24
    if ((Read-U16 $optional) -ne 0x20b) { throw "$Path is not a 64-bit PE image" }
    $imageBase = [uint64](Read-U32 ($optional + 24)) -bor ([uint64](Read-U32 ($optional + 28)) -shl 32)
    $table = $optional + $optionalSize
    if ($count -eq 0 -or $table + 40 * $count -gt $bytes.Length) { throw "$Path has no section table inside the file" }
    $sections = foreach ($i in 0..($count - 1)) {
        $at = $table + 40 * $i
        # The larger of the size in memory and in the file, so a loader that maps the file's padding still finds it
        # inside the section (.text1's file size is 0x40 more than its size in memory on build 548ddc95).
        $size = [Math]::Max((Read-U32 ($at + 8)), (Read-U32 ($at + 16)))
        $start = Read-U32 ($at + 12)
        [pscustomobject]@{
            Name            = [Text.Encoding]::ASCII.GetString($bytes, $at, 8).TrimEnd([char]0)
            Start           = [uint64]$start
            End             = [uint64]$start + $size
            Characteristics = [uint32](Read-U32 ($at + 36))
        }
    }
    [pscustomobject]@{ ImageBase = $imageBase; Sections = @($sections) }
}

# The protected sections of a Get-PeSections result. Without a .text1 only the named ones count.
function Get-ProtectedSections($Image) {
    $text1 = $Image.Sections | Where-Object Name -eq '.text1' | Select-Object -First 1
    @($Image.Sections | Where-Object {
            $_.Name -in $script:protectedNames -or
            ($text1 -and $_.Start -ge $text1.Start -and ($_.Characteristics -band $script:codeFlags) -ne 0)
        })
}

# The protected section holding an address, or $null. An address below the image base is an RVA, as
# tools/ghidra/MetaphorQuery.java reads its targets.
function Find-ProtectedSection($Image, $Protected, [uint64] $Address) {
    $rva = if ($Address -ge $Image.ImageBase) { $Address - $Image.ImageBase } else { $Address }
    $Protected | Where-Object { $rva -ge $_.Start -and $rva -lt $_.End } | Select-Object -First 1
}

# The number a query target names, or $null for a symbol name: 0x-hex or decimal, as MetaphorQuery.java parses it.
function ConvertTo-TargetAddress([string] $Target) {
    $value = [uint64]0
    if ($Target -match '^(?i)0x0*([0-9a-f]{1,16})$') { return [Convert]::ToUInt64($Matches[1], 16) }
    if ($Target -match '^0*[0-9]{1,19}$' -and [uint64]::TryParse($Target, [ref]$value)) { return $value }
    $null
}

# The section map MetaphorQuery.java reads (METAPHOR_PROTECTED_MAP): one line per protected section, name, start and
# end as hex RVAs (end exclusive), tab-separated, after a first line naming the image base.
function Format-ProtectedMap($Image, $Protected) {
    @("imagebase`t0x{0:x}" -f $Image.ImageBase) + @($Protected | ForEach-Object { "{0}`t0x{1:x}`t0x{2:x}" -f $_.Name, $_.Start, $_.End })
}

# The first protected address an answer reaches, as { Address (RVA); Section }, or $null. It reads what
# MetaphorQuery.java writes about the code it shows: the header's "@ <rva>" (the function answered), the "# covers"
# line (the addresses the output came from) and a disasm line's leading address.
function Find-ProtectedInAnswer($Image, $Protected, [string[]] $Lines) {
    foreach ($line in $Lines) {
        $ranges = @()
        if ($line -match '^# (decompile|disasm|callees of|callers of) .* @ (0x[0-9a-fA-F]+)') { $ranges += , @($Matches[2], $Matches[2]) }
        elseif ($line -match '^# covers (.*)$') {
            foreach ($range in $Matches[1] -split '\s+' | Where-Object { $_ }) {
                if ($range -match '^(0x[0-9a-fA-F]+)-(0x[0-9a-fA-F]+)$') { $ranges += , @($Matches[1], $Matches[2]) }
                else { $ranges += , @('0x0', '0xffffffffffffffff') }
            }
        }
        elseif ($line -match '^\s+(0x[0-9a-fA-F]+)\s') { $ranges += , @($Matches[1], $Matches[1]) }
        foreach ($range in $ranges) {
            $low = ConvertTo-TargetAddress $range[0]
            $high = ConvertTo-TargetAddress $range[1]
            foreach ($section in $Protected) {
                # The answer's range [low, high] (inclusive) meets the section's [Start, End).
                if ($low -lt $section.End -and $high -ge $section.Start) {
                    $at = [math]::Max([decimal]$low, [decimal]$section.Start)
                    return [pscustomobject]@{ Address = [uint64]$at; Section = $section }
                }
            }
        }
    }
    $null
}

Export-ModuleMember -Function Get-PeSections, Get-ProtectedSections, Find-ProtectedSection, ConvertTo-TargetAddress,
    Format-ProtectedMap, Find-ProtectedInAnswer
