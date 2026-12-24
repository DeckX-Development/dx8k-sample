# DeckX.Templates

Official `dotnet new` project templates for **DeckX Control Pad (DX8K)**.

## Install

```bash
dotnet new install DeckX.Templates
```

## Available Templates

| Command | Description |
| :--- | :--- |
| `dotnet new deckx-action -n MyPlugin` | **DeckX Button Action** (`IDeckXPlugin`) |
| `dotnet new deckx-canvas -n MyCanvas` | **DeckX Touch Canvas** (480×272 SkiaSharp `IDeckXCanvasPlugin`) |
| `dotnet new deckx-browser -n MyBrowserPlugin` | **DeckX Browser Action** (Chrome/Edge bridge over sandboxed IPC) |
| `dotnet new deckx-browser-canvas -n MyBrowserCanvas` | **DeckX Browser Canvas** (Browser bridge 480×272 canvas) |
| `dotnet new deckx-clock -n MyClock` | **DeckX Standby Clock** (`.deckxclock`) |
| `dotnet new deckx-overlay -n MyOverlay` | **DeckX Game Overlay HUD** (`.deckxoverlay`) |

## Keep Templates & Docs Up to Date

```bash
dotnet new update
```

Latest documentation: <https://developers.deckx.com.lk/>
