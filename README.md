# Rimworld CustomLanguageWorker mod

This project was created from the following template: https://github.com/Rimworld-Mods/Template.

## Setup
### Windows
1. Download and install latest [.NET Core SDK](https://dotnet.microsoft.com/download/dotnet-core). This step can be skipped if you already have required C# packages from Visual Studio IDE.
2. Install [C# extension](https://marketplace.visualstudio.com/items?itemName=ms-dotnettools.csharp).
3. Clone, pull or download this template into your local folder anywhere you want.
4. Copy `Local.props.example` to `Local.props` and put your actual path to RimWorld there. Also put the path in .vscode/settings.json.

### Linux
1. Linux `dotnet` setup may vary depending on how you install Rimworld and what distro is being used. Follow [Microsoft's instructions](https://learn.microsoft.com/en-us/dotnet/core/install/linux) to install `dotnet`.
2. Install [C# extension](https://marketplace.visualstudio.com/items?itemName=ms-dotnettools.csharp).
3. Clone, pull or download this template into your local folder anywhere you want.
4. Copy `Local.props.example` to `Local.props` and put your actual path to RimWorld there. Also put the path in .vscode/settings.json.

## Additional Notes
* By pressing `F5` key VS Code will perform 2 operations: build assembly file and launch Rimworld executable.
* Alternatively, build the assembly and run "Attach to RimWorld" to attach debugger to the running game
* Debugger works out of the box without any extra configurations.
* For XML only modders remove preLaunchTask line from `.vscode/launch.json` file.
* Modify `mod.csproj` and `About/About.xml` according to your needs.

## Companion Tools
* __Mod Generator Utility__ | [Jellypowered / Prepare New Mod](https://github.com/Jellypowered/PrepareNewMod)