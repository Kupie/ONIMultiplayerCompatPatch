# Multiplayer Compat Patch 1.1.0

A Harmony mod for [ONI Together](https://github.com/Lyraedan/Oxygen_Not_Included_Together/releases/tag/v0.8.2).
Install any combination of the following mods on all peers.

| Mod | What the patch synchronizes |
| --- | --- |
| [Research Queue](https://steamcommunity.com/sharedfiles/filedetails/?id=1893887916) | Selection, Shift-clicks, cancellation, dependent removal and queue order |
| [Move This Here](https://steamcommunity.com/sharedfiles/filedetails/?id=2667816955) | Instant placement and hauling point removal |
| [Scaffolds](https://steamcommunity.com/sharedfiles/filedetails/?id=3103376569) | Instant placement, removal and self-destruct settings |
| [Signs, Tags and Ribbons](https://steamcommunity.com/sharedfiles/filedetails/?id=2883096049) | Sign variants |

## Install

Use the **same patch version and mod set on the host and every client**. The research
request format changed in 1.1.0. Remove any older duplicate installation before playing.

Place the following four files together under
`Documents\Klei\OxygenNotIncluded\mods\Local\MultiplayerCompatPatch\` and enable the mod in ONI.

- `MultiplayerCompatPatch.dll`
- `ONI_Together_API.dll`
- `mod.yaml`
- `mod_info.yaml`

The API DLL ships with the patch. ONI Together itself is installed separately.
Without Together, the compatibility hooks remain inactive.

## Build

Use the .NET SDK with the game installed. The project targets `netstandard2.1` and
accepts the game root through `ONIPath` or `ONI_INSTALL_DIR`.

```powershell
dotnet build MultiplayerCompatPatch.csproj -c Release -p:ONIPath="C:\Steam\steamapps\common\OxygenNotIncluded"
```

The four install files are in `bin/Release`. The default build uses
[ONI_Together_API 0.8.1](https://www.nuget.org/packages/ONI_Together_API/0.8.1).
To verify a locally built Together API, pass its packed DLL explicitly.

```powershell
$api = Resolve-Path "..\Oxygen_Not_Included_Together\ONI_Together_API\bin\Release\netstandard2.1\ONI_Together_API.dll"
dotnet build MultiplayerCompatPatch.csproj -c Release "-p:TogetherApiPath=$api" -o bin/LocalApi
```

## Research regression checks

With .NET 9 and the Together checkout alongside this repository, run

```powershell
dotnet run --project Tests/ResearchSync.csproj -c Release
```

Use `-p:TogetherRoot="C:\path\to\Oxygen_Not_Included_Together"` for another checkout.
See [verification notes](NOTES.md) for test coverage and the remaining in-game checks.
