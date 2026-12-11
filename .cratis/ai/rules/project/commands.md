---
applyTo: "**/*"
---

## Commands

```bash
dotnet build
dotnet test
```

`.play` sources are canonical; the compiler verifies them. Screenplay is the
model-first language. The surrounding model-first tools (Studio, Stage, Scene,
Prologue) remain experimental.

### Fast local loop

The default build runs every analyzer. While iterating on a Debug build you can opt out of them, and run only
the specifications you touched:

```bash
dotnet build Source/DotNET/Screenplay.Specs -p:AffectedLoop=true
dotnet test Source/DotNET/Screenplay.Specs --no-build --filter "FullyQualifiedName~Printing"
```

`-p:AffectedLoop=true` turns off the analyzers and code-style enforcement in Debug builds. It is a local loop
only, never a gate: Release and CI ignore it, and a full-analyzer build of every project you touched, run
without it, is required before you push. The filter takes a namespace or class fragment; run the whole
project's specifications before pushing as well.

Measured on `Screenplay.Specs` (Debug net11.0, 12 cores, execution time only):

| Step | Full analyzers | `AffectedLoop=true` |
| --- | --- | --- |
| Incremental build after editing one `.cs` file in `Screenplay` | 95-105 s | 29-32 s |
| Spec run, one folder (`Printing`, 1,443 specs) against the whole project (19,464 specs) | 272 s whole | 9 s |
