# Blazor WebAssembly packages: licence and pin

- **Source:** the packages' `.nuspec` files as NuGet restored them (`dotnet restore` with SDK 9.0.319, into the NuGet
  global packages folder), read locally: `microsoft.aspnetcore.components.webassembly/9.0.21/` and
  `microsoft.aspnetcore.components.webassembly.devserver/9.0.21/`. Each `.nupkg`'s SHA-256 with `sha256sum`.
- **Saved:** 2026-12-20
- **Game build:** none (a dev tool's dependency, not shipped in the mod)

For the guidance demo's browser host, `tools/Metaphor.GuidanceDemo.Web` (#2408): Blazor WebAssembly's JS interop
(`[JSInvokable]`) in place of `[JSExport]`, whose generated marshalling needed unsafe code (SYSLIB1075, reported on
#2408).

## The packages

Both nuspecs: authors "Microsoft", `<license type="expression">MIT</license>`,
`<licenseUrl>https://licenses.nuget.org/MIT</licenseUrl>`, `<projectUrl>https://asp.net/</projectUrl>`, copyright
"© Microsoft Corporation. All rights reserved.", repository `https://github.com/dotnet/aspnetcore` at commit
`b4d87e3b9131a019bc3b51df99ff69ac79bef459`.

- `Microsoft.AspNetCore.Components.WebAssembly` 9.0.21, `.nupkg` SHA-256
  `8a9300d8973302a3b5e2cb7e6dc0e75610d76456e65daa754d5ba427b630cbad`. Its dependencies are Microsoft's own, at the same
  version: `Microsoft.JSInterop.WebAssembly`, `Microsoft.AspNetCore.Components.Web`,
  `Microsoft.Extensions.Configuration.Binder`, `Microsoft.Extensions.Configuration.Json`,
  `Microsoft.Extensions.Logging`.
  The package carries a `THIRD-PARTY-NOTICES.txt`.
- `Microsoft.AspNetCore.Components.WebAssembly.DevServer` 9.0.21, `.nupkg` SHA-256
  `7895491b04c446f866ac3234a4ee8d8d687af125f200ad954650bd3c408bed1a`: the local server `dotnet run` starts; it is not
  part of the published bundle.

MIT is GPL-3.0-compatible (ADR 0005's rule for what we build on).
