# Contributing

Thanks for your interest in Spout2.NET.

## Building

```sh
git clone --recursive https://github.com/Agash/Spout2.NET
cd Spout2.NET
dotnet build Spout2.NET.slnx
dotnet run eng/BuildSpoutPeer.cs
dotnet test --solution Spout2.NET.slnx
```

The build targets .NET 11 and treats warnings as errors.

## How it is built

`Protocol/` holds what Spout applications share: the registry of senders and its records, the access lock, the
frame counter, the frame sync and the data buffer, on .NET's named kernel objects and Win32's shared memory.
`Direct3D/` holds the shared textures and the copies on Direct3D 11 and 12, `OpenGL/` the same for OpenGL, and
the public types sit on top.

The Spout SDK in `external/Spout2` is the reference: a change to the protocol starts from its source.

`generate/Generate.cs` writes the Windows bindings with ClangSharp from the Windows SDK's headers. List what you
call in `generate/Bindings.cs` and run it; it needs LLVM and the Windows SDK, and the versions are at its top. A
finding in a generated file is fixed in the generator.

```sh
dotnet run generate/Generate.cs
```

## Memory safety

C# 15's memory safety rules are on. A member that takes a pointer is `unsafe` and says in `<safety>` what its
caller owes, and a type that calls such members says in a `SAFETY` comment why its calls are sound. The
`IDE0380` pragmas are there because that rule looks only at a member's body; they go once an SDK ships Roslyn
5.13 (dotnet/roslyn#85842).

## Tests

The tests run on the first GPU, and on Windows' software rasterizer where there is none. `SharingTests` holds
what every graphics API has to do and runs once for each. Its interop tests, and those in `SpoutSendersTests`,
start the Spout SDK in another process (`tests/SpoutPeer`) and fail when it is not built. What needs two GPUs or
OpenGL is inconclusive without them.

- Prefer the purpose-built MSTest assertions (`Assert.HasCount`, `Assert.Contains`,
  `Assert.AreSequenceEqual`) over hand-rolled equality checks; the analyzers point you at them.
- No `Thread.Sleep`. Use `TaskCompletionSource`, channels, or a fake clock.
- New behaviour needs a test. Bug fixes need a test that fails before the fix.

## Native AOT

```sh
dotnet publish samples/Spout2.NET.Smoke -c Release
```

## House rules

- **Warnings are errors.** `TreatWarningsAsErrors` is on. Fix the diagnostic rather than suppressing
  it; a `NoWarn` or `#pragma` needs a comment saying why the rule genuinely does not apply.
- **Nullable reference types are enabled** everywhere. No `!` without a reason.
- **Public API carries XML documentation.**
- **The package is trim- and AOT-clean.** `IsAotCompatible` is set, so the trim and AOT analyzers run
  on every build. Native AOT is also proven by publishing and running the smoke sample.

## Commits and pull requests

Commit messages follow [Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/):

```
fix(receiver): follow a sender that changes its size
```

Keep the subject under 50 characters and in the imperative mood. Add a body only when the reason for
the change would not be obvious to the next reader: explain *why*, not *what*.

One logical change per commit. Rebase rather than merge when updating a branch.

## Code of conduct

This project follows the [Contributor Covenant](CODE_OF_CONDUCT.md). By participating you are
expected to uphold it.

## Reporting security issues

Please do not open a public issue. See [SECURITY.md](SECURITY.md).

## License

By contributing you agree that your contributions are licensed under the MIT License.
