# Reproduce the Windows Sample

The source targets .NET 10 WPF (Windows x64), with the SDK version used for verification 10.0.405 and reference/runtime packages 10.0.16. The pinned dependency hashes are in packages.sha512. sdk.sha512 describes the official Linux x64 SDK archive used for cross-build verification. Obtain the official SDK for your build platform from Microsoft. Download each package listed in packages.sha512 from official NuGet to feed/ at the repository root, checking the SHA-512 hash. NuGet.Config only uses the local feed.

```bash
dotnet publish Sample/Sample.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -p:IncludeSourceRevisionInInformationalVersion=false -o publish
dotnet run --project Tests/Checks.csproj -c Release
```

Tests are standalone producer-only boundary tests using synthetic temporary mailbox records. No Lua receiver or game process is required or distributed. No connection to a game server or translation service occurs. The earlier full private review additionally verified the native adapter and UI using isolated stubs; those private tests and receiver are intentionally absent from this public repository. A real Windows test of the revised Sample remains pending. The public candidate executable, when approved for publication, is rebuilt from the exact same producer source in the new public-only repository, excluding private Git metadata. It is not claimed byte-identical to the earlier private review binary. .NET license notices accompany the binary ZIP. Fresh online dependency vulnerability auditing is not claimed.
