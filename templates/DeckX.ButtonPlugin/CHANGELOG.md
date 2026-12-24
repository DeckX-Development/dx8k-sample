# Changelog

## [1.0.2] - 2026-12-20
- Updated `DeckX.Core` reference to `1.3.5`.
- Added continuous hold-repeat & release demonstration (`OnActionHeldAsync`, `OnActionHoldRepeatAsync`, `OnActionReleasedAsync`, `context.HoldRepeatCount`) on `sample.live_counter` (and fixed its action ID check from `sample.counter` to `sample.live_counter`).
- Restored animated GIF button sample (`sample.animated_gif` with `assets/sample_animation.gif` on Key #5) synced at **1 FPS** for lag-free DX8K hardware playback (tap toggles full-bleed `92x96` vs framed `50px` mode).
- Updated `DEVELOPER_GUIDE.md` and `README.md` with hold-repeat/release API docs and animated GIF button guidelines.

## [1.0.1] - 2026-12-15
- Removed animated GIF button sample (`sample.animated_gif` and `assets/sample_animation.gif`); button icons use static images (`PNG`, `JPG`, `BMP`, `ICO`, `WEBP`) and SVG vector paths.
- Updated `DEVELOPER_GUIDE.md` with current sample actions and static icon guidelines.

## [1.0.0] - 2026-12-04
- Initial release of DX8K Button Plugin Template.
- Added sample toggle, live ticker, URL launcher, and embedded settings view.
