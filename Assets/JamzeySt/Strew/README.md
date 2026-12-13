# Strew – Prop Placement, Scatter Brush & Level Dressing

Version 1.0.0 · Unity 6.0 LTS or newer · Editor tool (works with any render pipeline)

## Quick start
1. **Tools > Strew > Strew Window** (it also opens once after import).
2. Press **New** in the palette strip at the bottom and drag prefabs, or a whole folder, from the Project window onto it.
3. Pick a prefab, open the **Place** tab and click in the Scene view. Shift+Wheel rotates, Ctrl+Wheel scales.
4. Open **Paint** and drag across the ground to scatter the palette. Shift+Drag erases.
5. Use **Line**, **Stamp**, **Array**, **Drop** (End), **Arrange** and **Swap** for the rest. Every action is one Undo.

## Demo scenes
`Demo/Scenes/Strew_Showcase` shows every feature; `Strew_Demo_01_Place` … `Strew_Demo_09_Swap` cover one tab each.
Opening a demo scene sets up the Strew window for it. Press Play to fly around: 1–9 stations, right mouse + WASD.

## Good to know
- Settings are stored in `UserSettings/JamzeySt.Strew.asset`, never in Assets.
- New palettes, presets and stamps go to `Assets/Strew Generated`, so updates never overwrite your work.
- Optional: the Splines package lets the Line tab follow a Spline Container.
- No third-party content.

The full manual is `Documentation/Strew Documentation.pdf` (also **Tools > Strew > Help > Documentation**).

## Support
jamzeyst@gmail.com – **Tools > Strew > Help > Email Support** fills in your Strew, Unity and pipeline versions.
