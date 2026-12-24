# DeckX.Templates

Official `dotnet new` project templates for **DeckX Control Pad (DX8K)**.

## Install

```bash
dotnet new install DeckX.Templates
```

## Available Templates

| Command | Description |
| :--- | :--- |
| `dotnet new deckx-button -n MyPlugin` | **DeckX Button Plugin** (`IDeckXPlugin`) |
| `dotnet new deckx-canvas -n MyCanvas` | **DeckX Canvas Plugin** (480×272 SkiaSharp `IDeckXCanvasPlugin`) |
| `dotnet new deckx-browser -n MyBrowserPlugin` | **DeckX Browser Plugin** (Chrome/Edge bridge over sandboxed IPC) |
| `dotnet new deckx-browser-canvas -n MyBrowserCanvas` | **DeckX Browser Canvas Plugin** (Browser bridge 480×272 canvas) |
| `dotnet new deckx-clock -n MyClock` | **DeckX Clock Face** (`.deckxclock`) |
| `dotnet new deckx-overlay -n MyOverlay` | **DeckX Game Overlay** (`.deckxoverlay`) |

Every template automatically sets a unique manifest `"id"` (`com.deckx.<lowercase-name>`) and packages `releases/<ProjectName>.deckxplugin` (or `.deckxclock` / `.deckxoverlay`) on `dotnet build -c Release`.

## Keep Templates & Docs Up to Date

```bash
dotnet new update
```

Latest documentation: <https://developers.deckx.com.lk/>
