# AGENTS.md

Guidance for coding agents working in this repository. For what the program
does and how a person uses it, see [README.md](README.md); for running it under
systemd, [docs/systemd.md](docs/systemd.md).


## What this repository is

DNSServerCLI is the thin command-line host of an authoritative DNS server
(UDP, TCP, DoT, DoH, DNS over SSH, optional split-horizon forwarding) with a
web interface, a JSON API and a prompt. Almost all of the code lives in **git
submodules** under `libs/`; this repository mostly pins their commits
(gitlinks) and proves that they build and pass their tests together.

| path | what it holds |
|---|---|
| `DNSServerCLI/Program.cs` | the entry point: the name server's own switches, the usage text, the banner lines |
| `DNSServerCLI/DNSServerCLI.csproj` | `net11.0`, `runtime-async=on`, server GC; **AssemblyName `cloud.charging.open.DNSServer`** |
| `libs/DNSServer/` | the DNS server itself, its JSON API, its commands, its tests (`DNSServerTests`) and its web interface (`DNSServer/Frontend`, TypeScript + SCSS, webpack) |
| `libs/WWCP_Node/` | what every node program of the family shares: configuration, log, sign-in, SSH command line, certificate store, switches, banner |
| `libs/Hermod/` | HTTP, TLS, SSH and DNS on the wire |
| `libs/Norn/` | NTS / NTP |
| `libs/Styx/`, `libs/Urdr/` | basics, RFC 3161 time stamps |
| `libs/MetrologicalCBOR.NET/`, `libs/COSE.NET/`, `libs/TOTP.NET/` | what Styx, WWCP_Core and Hermod need beside them: CBOR with units, signatures, one-time passwords |
| `libs/WWCP_Core/` | only `WWCP_CoreData` is part of the solution |
| `Directory.Build.props` | stamps every assembly with its git repository and commit (`-dirty` if the tree has changes); that part is the same across the family's repositories. `MetrologicalCBORProject` above it is this repository's own: COSE.NET carries a MetrologicalCBOR.NET of its own, and the property has every project build the one in `libs/` instead. Keep it: two copies are two types that do not match |
| `.github/workflows/ci.yml` | every push: build, frontend checks, WWCP_Node and DNSServer tests, a real start (Debian) / `--help` (Windows) |
| `.github/workflows/nightly.yml` | all tests of all libraries at the pinned gitlinks, then again with every submodule at its tip |
| `.github/scripts/starts-and-answers.sh` | the start CI and the nightly make, asked over HTTP, SSH and `dig` |


## Where a change belongs

* A change to DNS behaviour, the API, the commands or the web interface goes
  into the **submodule's own repository** (usually `libs/DNSServer` or
  `libs/Hermod`), is committed and pushed there first, and only then is the
  gitlink advanced here.
* This repository changes for: new or changed command-line switches in
  `Program.cs`, the csproj, CI workflows and scripts, README / docs, and
  gitlink bumps.
* Submodules are checked out on `master`. Before editing one, `git fetch` and
  fast-forward it; upstream moves often, and others work in them concurrently.
  If upstream already made the same change, drop the local edit and take
  upstream's.


## Building and testing

Requires .NET 11 SDK and Node 22+ (CI uses 24.x). The .NET build runs
`npm ci` / `npm run build` for the frontend itself and embeds the bundle;
`-p:SkipFrontendBuild=true` skips that.

```
dotnet build DNSServerCLI.slnx
dotnet test  libs/DNSServer/DNSServerTests/DNSServerTests.csproj
dotnet test  libs/WWCP_Node/WWCP_Node_Tests/WWCP_Node_Tests.csproj
```

The frontend's own checks, in `libs/DNSServer/DNSServer/Frontend`:

```
npm run typecheck
npm run typecheck:test
npm test
```

What the nightly runs (everything, without tests that need the Internet):

```
dotnet test DNSServerCLI.slnx --filter "TestCategory!=LiveDNS&TestCategory!=External&TestCategory!=LiveNetwork"
```

The binary is `DNSServerCLI/bin/<Configuration>/net11.0/cloud.charging.open.DNSServer.dll`
(and the apphost `cloud.charging.open.DNSServer[.exe]`). CI, the nightly,
`docs/systemd.md` and the README refer to it by that name - keep them in
step if it ever changes.

Notes:

* The Hermod and WWCP_Node suites are large (thousands of tests, ~10 min each);
  run them in the background and run only the affected project's tests while
  iterating.
* Tests are NUnit. Integration tests that wait for a server-side effect must
  wait for it explicitly (e.g. `Settled.Until(...)` on a metric) rather than
  assume ordering - flaky nightly failures have come from exactly that.
* `WWCP_Core_Tests` is not part of this solution and does not build here (it
  needs a sibling `WWCP_POI` checkout); that is expected.


## Package updates

* NuGet: keep the versions consistent across all submodules (e.g. the NUnit
  test adapter is bumped in every test project together).
* npm (`libs/DNSServer/DNSServer/Frontend`): **TypeScript stays at 6.x**
  (ts-loader cannot use the TypeScript 7 compiler) and **`@types/node` stays at
  24.x** (matches the Node version in CI). Everything else may move to latest.


## Code style

* C#: file header with the AGPL-3.0 copyright block, `#region` per member,
  XML doc comments that explain *why*, named arguments aligned in columns,
  `String`/`UInt16`/`Boolean` type names as used around them. Follow the
  surrounding file rather than a general style guide.
* Comments in workflows, scripts and props files are explanatory prose; keep
  that tone when editing them.
* Scripts in the repository root and `.github/scripts` are bash/POSIX sh
  (they run on Linux and in Git Bash).


## Commits and pushing

* Commit subjects are long, descriptive sentences. A gitlink bump names each
  submodule with its new short hash, e.g.
  `... - DNSServer at 909d961, Hermod at cc8c0f51, Norn at 71853e9`.
* Never commit or push unless the maintainer asks for it.
* Every repository - this one and each submodule - has three remotes:
  `origin` (GitHub), `git1` and `git2`. Push to **all three**, submodules
  before this repository, so that no gitlink points to a commit a remote lacks.
* Do not commit `bin/`, `obj/`, `node_modules/` or the frontend's `dist/`.


## Commands for the maintainer

The maintainer runs commands in Windows PowerShell 5.1. Commands handed to
them must be valid there: no `&&` / `||`, no `$(...)`, Windows paths, and
`git -C "D:\..."` instead of `cd`.
