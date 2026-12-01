# 1. Build with the C# compiler that ships with Windows

Status: accepted (2026-12-01)

## Context

The program needs Core Audio (COM) and the System Media Transport Controls (WinRT). A modern .NET SDK
project would also need the Windows SDK projection package from NuGet, and every user who wants to
build from source would have to install an SDK first.

## Decision

Target .NET Framework 4.8 and compile with `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`,
referencing the WinRT metadata in `%WINDIR%\System32\WinMetadata`. No package manager, no SDK.

## Consequences

- Anyone on Windows 10 1809+ can rebuild the release in seconds and compare hashes.
- The language is limited to C# 5 (no string interpolation, no `?.`), checked with `/langversion:5`.
- `AsTask()` from `System.Runtime.WindowsRuntime` does not compile against the split `.winmd` files,
  so asynchronous WinRT calls wait on the `Completed` handler instead (`MediaSessions.Wait`).
- Tests use a small runner instead of a test framework.
