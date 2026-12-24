# DeckX Sample Templates (dx8k-sample)

Official developer project templates and guides for **DeckX Control Studio** and DeckX devices (.NET 8, Windows & Linux).

This repository powers the **`DeckX.Templates`** NuGet package (`dotnet new install DeckX.Templates`) and contains cross-platform templates for building plugins, canvas widgets, clock faces, and game overlays.

---

## 📦 Included Templates

| Template Folder | Short Name (`dotnet new`) | Type | Description | Deep Dive Guide |
| :--- | :--- | :--- | :--- | :--- |
| [**DeckX.ButtonPlugin**](./templates/DeckX.ButtonPlugin) | `deckx-button` | 🔲 **Button Plugin** | 8-Key hardware button plugin template demonstrating dynamic actions, two-way state toggles, click counters, custom borders, and live telemetry tickers. | [Developer Guide](./templates/DeckX.ButtonPlugin/DEVELOPER_GUIDE.md) |
| [**DeckX.CanvasPlugin**](./templates/DeckX.CanvasPlugin) | `deckx-canvas` | 🎨 **Canvas Plugin** | Full-canvas (480×272) SkiaSharp rendering plugin template for rich custom UI, graphics, and capacitive touch controls. | [Developer Guide](./templates/DeckX.CanvasPlugin/DEVELOPER_GUIDE.md) |
| [**DeckX.BrowserPlugin**](./templates/DeckX.BrowserPlugin) | `deckx-browser` | 🌐 **Browser Plugin** | 8-Key plugin template integrating with the DeckX Browser Bridge Chrome/Edge extension over sandboxed IPC. | [Developer Guide](./templates/DeckX.BrowserPlugin/DEVELOPER_GUIDE.md) |
| [**DeckX.BrowserCanvasPlugin**](./templates/DeckX.BrowserCanvasPlugin) | `deckx-browser-canvas` | 🖥️ **Browser Canvas** | Full-screen (480×272) interactive browser dashboard template using DeckX Browser Bridge. | [Developer Guide](./templates/DeckX.BrowserCanvasPlugin/DEVELOPER_GUIDE.md) |
| [**DeckX.ClockFace**](./templates/DeckX.ClockFace) | `deckx-clock` | ⏰ **Clock Face** | Custom standby/active digital & analog clock face template (`.deckxclock`) with Avalonia settings UI. | [Developer Guide](./templates/DeckX.ClockFace/DEVELOPER_GUIDE.md) |
| [**DeckX.GameOverlay**](./templates/DeckX.GameOverlay) | `deckx-overlay` | 🎮 **Game Overlay** | Full-screen in-game monitoring and hardware telemetry HUD overlay template (`.deckxoverlay`) with Avalonia settings UI. | [Developer Guide](./templates/DeckX.GameOverlay/DEVELOPER_GUIDE.md) |

---

## 🛠️ Prerequisites

- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) or later
- Visual Studio 2022 / VS Code / JetBrains Rider (or .NET CLI)
- [DeckX Control Studio](https://github.com/DeckX-Development/DeckX-Control-Studio)

---

## 🚀 Quick Start (Recommended: NuGet Templates)

1. Install the official templates once:
   ```bash
   dotnet new install DeckX.Templates
   ```
2. Create a new project with your own name:
   ```bash
   dotnet new deckx-button -n MyAwesomePlugin
   cd MyAwesomePlugin
   ```
   - Automatically sets `"id": "com.deckx.myawesomeplugin"` in `plugin.json` (or `clock.json` / `overlay.json`).
   - Automatically builds **`releases/MyAwesomePlugin.deckxplugin`** (or `.deckxclock` / `.deckxoverlay`) when you run `dotnet build -c Release`.

See [GETTING_STARTED_TEMPLATES.md](./GETTING_STARTED_TEMPLATES.md) for Visual Studio, CLI, and update instructions.
