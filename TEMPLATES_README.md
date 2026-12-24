# DeckX.Templates

Official `dotnet new` project templates for **DeckX Control Pad (DX8K)**.

## Install

```bash
dotnet new install DeckX.Templates
```

## Available Templates

| Command | Description |
| :--- | :--- |
| `dotnet new deckx-plugin -n MyPlugin` | Action Plugin (`IDeckXPlugin`) |
| `dotnet new deckx-canvas -n MyCanvas` | 480×272 SkiaSharp Canvas Plugin (`IDeckXCanvasPlugin`) |
| `dotnet new deckx-browser -n MyBrowserPlugin` | Browser Bridge Action Plugin (sandboxed IPC) |
| `dotnet new deckx-browser-canvas -n MyBrowserCanvas` | Browser Bridge Canvas Plugin (sandboxed IPC) |
| `dotnet new deckx-clock -n MyClock` | Standby Clock Face (`.deckxclock`) |
| `dotnet new deckx-overlay -n MyOverlay` | Game Overlay HUD (`.deckxoverlay`) |

## Keep Templates & Docs Up to Date

```bash
dotnet new update
```

Latest documentation: <https://developers.deckx.com.lk/>
