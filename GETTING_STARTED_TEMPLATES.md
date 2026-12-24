# Getting Started with DeckX Templates (`DeckX.Templates`)

Build plugins, canvas dashboards, browser bridge extensions, clock faces, and game overlays for **DeckX Control Pad (DX8K)** in seconds using the official **`dotnet new`** template pack — no manual GitHub `.zip` downloads required.

> Latest documentation: <https://developers.deckx.com.lk/>

---

## Prerequisites

- **.NET 8.0 SDK** or later (`dotnet --version`) — **Visual Studio is NOT required!** You can use pure CLI + any text editor (VS Code, Notepad++, Cursor, Neovim, etc.).
- Optional: **Visual Studio 2022+** or **VS Code** with C# Dev Kit

---

## Quick Start: Pure CLI (No Visual Studio Needed)

Copy and run these 4 commands in PowerShell, Command Prompt, Bash, or Terminal:

```bash
# 1. Install DeckX templates once
dotnet new install DeckX.Templates

# 2. Create a new button plugin project
dotnet new deckx-button -n MyPlugin
cd MyPlugin

# 3. Edit SamplePlugin.cs and plugin.json in any editor (e.g., VS Code)
code .

# 4. Build & auto-package (.deckxplugin / .deckxclock / .deckxoverlay in releases/)
dotnet build -c Release
```

*(Need a canvas, browser bridge, clock face, or game overlay instead? Replace `deckx-button` with one of the short names in Section 2 below.)*

---

## 1. Install the Template Pack (One-Time)

```bash
dotnet new install DeckX.Templates
```

### Where is it installed?
Templates are stored in your global .NET template cache (not inside a project folder), so you can create new projects from anywhere:

- **Windows:** `C:\Users\<YourUsername>\.templateengine\packages\DeckX.Templates.<version>.nupkg`
- **Linux / macOS:** `~/.templateengine/packages/DeckX.Templates.<version>.nupkg`

To verify installation:

```bash
dotnet new list deckx
```

---

## 2. Create a New Project

Pick the template you need and run the command in the folder where you want your project created:

| Template Name | Command | Output Package |
| :--- | :--- | :--- |
| **DeckX Button Plugin** (`IDeckXPlugin`) | `dotnet new deckx-button -n MyPlugin` | `.deckxplugin` |
| **DeckX Canvas Plugin** (`IDeckXCanvasPlugin`) | `dotnet new deckx-canvas -n MyCanvas` | `.deckxplugin` |
| **DeckX Browser Plugin** (Browser Bridge) | `dotnet new deckx-browser -n MyBrowserPlugin` | `.deckxplugin` |
| **DeckX Browser Canvas Plugin** (Browser Bridge Canvas) | `dotnet new deckx-browser-canvas -n MyBrowserCanvas` | `.deckxplugin` |
| **DeckX Clock Face** (`IDeckXClockFace`) | `dotnet new deckx-clock -n MyClock` | `.deckxclock` |
| **DeckX Game Overlay** (`IDeckXGameOverlay`) | `dotnet new deckx-overlay -n MyOverlay` | `.deckxoverlay` |

### Using Visual Studio (GUI)
1. Open **Visual Studio** → **Create a new project**.
2. Search for **`DeckX`**.
3. Select any of the 6 templates (**DeckX Button Plugin**, **DeckX Canvas Plugin**, **DeckX Browser Plugin**, **DeckX Browser Canvas Plugin**, **DeckX Clock Face**, or **DeckX Game Overlay**) and click **Next**.

---

## 3. Customize Your Plugin

Open the generated project folder:

```bash
cd MyPlugin
```

Key files included in every template:
- **`plugin.json` / `clock.json` / `overlay.json`** — auto-generated unique `"id"` (`com.deckx.<lowercase-name>`, e.g., `com.deckx.myplugin`), name, version, actions, image/vector icons (`categoryIconPath` / `iconPath` / `iconGeometry`), and required permissions (`"network"`, `"process"`, `"browser"`).
- **Main C# file** (e.g., `SamplePlugin.cs`) — action triggers, hold/release hooks, live key updates, or SkiaSharp rendering.
- **`DEVELOPER_GUIDE.md`** — full API reference, **Out-of-Process Sandbox & OS-Level Security Rules**, localization, and packaging details.

---

## 4. Build & Package

```bash
dotnet build -c Release
```

The built-in `.csproj` auto-packer automatically generates your distributable package named after your project (e.g., `releases/MyPlugin.deckxplugin`, `releases/MyClock.deckxclock`, or `releases/MyOverlay.deckxoverlay`) inside the **`releases/`** folder.

---

## 5. Test Locally in DeckX Control Studio

Copy or import the built package into your user plugin folder:

- **Windows:** `%AppData%\DeckX\users\<userId>\devices\control_pad\dx8k\plugins\<your-plugin>`
- **Linux (native):** `~/.config/DeckX/users/<userId>/devices/control_pad/dx8k/plugins/<your-plugin>`
- **Linux (Flatpak):** `~/.var/app/lk.com.deckx.ControlStudio/config/DeckX/users/<userId>/devices/control_pad/dx8k/plugins/<your-plugin>`

> **Note:** Always store runtime data inside `_context.DataDirectory` using `_context.ResolveDataPath("file.json")`. DeckX runs plugins inside an isolated `DeckX.PluginHost` sandbox (Windows AppContainer / Low Integrity / Job Object, Linux `bubblewrap`).

---

## 6. Publish to the DeckX Store

Upload your `.deckxplugin`, `.deckxclock`, or `.deckxoverlay` file from `releases/` to the **DeckX Partner Portal**:

<https://deckx.com.lk/partners>

---

## 7. Keep Templates & SDK Up to Date

Whenever DeckX releases new templates, sandbox updates, or documentation:

```bash
# Update all installed DeckX templates & DEVELOPER_GUIDE.md
dotnet new update
```

Inside your plugin project, update the **`DeckX.Core`** NuGet SDK via Visual Studio **Manage NuGet Packages → Updates** or:

```bash
dotnet add package DeckX.Core
```

---

## Uninstall Templates

```bash
dotnet new uninstall DeckX.Templates
```
