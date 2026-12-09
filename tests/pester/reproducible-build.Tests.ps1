# reads: src/Metaphor.Hooks/Metaphor.Hooks.csproj Directory.* global.json .editorconfig
# Only the project file and the build-wide files (#1607): msbuild evaluates one property; nothing compiles.
# Tests that a local Release build maps the checkout's path out of its outputs (#600): Directory.Build.props turns on
# ContinuousIntegrationBuild for Release outside CI too, so build-release.sh's rebuild at another path matches.
# Evaluates the property with the pinned SDK; no build, no network.

BeforeAll {
    $script:project = (Resolve-Path "$PSScriptRoot/../../src/Metaphor.Hooks/Metaphor.Hooks.csproj").Path

    function Get-CiBuild([string] $Configuration) {
        $saved = $env:GITHUB_ACTIONS
        Remove-Item Env:GITHUB_ACTIONS -ErrorAction Ignore
        try {
            $value = & dotnet msbuild $script:project -nologo "-p:Configuration=$Configuration" `
                -getProperty:ContinuousIntegrationBuild
            if ($LASTEXITCODE -ne 0) { throw "dotnet msbuild failed: $value" }
            "$value".Trim()
        } finally {
            if ($null -ne $saved) { $env:GITHUB_ACTIONS = $saved }
        }
    }
}

Describe 'ContinuousIntegrationBuild outside CI' {
    It 'is on for a Release build, so the package does not carry the checkout path' {
        Get-CiBuild 'Release' | Should -Be 'true'
    }

    It 'stays off for a Debug build, so a local debugging build keeps its source paths' {
        Get-CiBuild 'Debug' | Should -Not -Be 'true'
    }
}
