# TWEAKS

The following values can be edited in `Profiles/<ProfileName>/options.json` (or `MasterOptions.json` in the application folder).  
**Note:** Manual JSON edits are applied on application start; invalid JSON syntax can cause settings to fall back to defaults.

## Display & Appearance
| Key | Values | Description |
| :--- | :--- | :--- |
| `EnableWin11Glass` | `true` / `false` | Enables Windows 11 Acrylic / BlurBehind glass styling. |
| `ThemeMode` | `"Auto"`, `"Light"`, `"Dark"` | Controls UI theme mode. |
| `Language` | `"Auto"`, `"ru"`, `"en"` | Sets UI localization language. |
| `GlassBlurStyle` | `"Acrylic"`, `"BlurBehind"` | Selects DWM glass blur style. |
| `GlassBrightness` | `0`–`100` | Adjusts glass background brightness. |
| `GlassTintStrength` | `0`–`100` | Adjusts accent/color tint strength on glass. |
| `GlassDialogOpacity` | `10`–`100` | Controls dialog window glass opacity. |
| `GlassCornerRadius` | `0`–`24` | Sets corner radius in pixels. |
| `EnableChameleonMode` | `true` / `false` | Auto-matches fence color to current desktop wallpaper. |
| `LaunchEffect` | `"Zoom"`, `"Bounce"`, `"FadeOut"`, `"SlideUp"`, `"Rotate"`, `"Agitate"`, `"GrowAndFly"`, `"Pulse"`, `"Elastic"`, `"Flip3D"`, `"Spiral"`, `"Shockwave"`, `"Matrix"`, `"Supernova"`, `"Teleport"` | Global icon launch animation effect. |
| `IconVisibilityEffect` | `"None"`, `"Glow"`, `"Shadow"`, `"Outline"`, `"AngelGlow"`, `"ColoredGlow"`, `"StrongShadow"` | Visual effect applied to fence icons. |
| `MaxDisplayNameLength` | `5`–`50` | Maximum character length for shortcut labels. |
| `DisableFenceScrollbars` | `true` / `false` | Hides scrollbars inside fences. |

## Portal & Workflow
| Key | Values | Description |
| :--- | :--- | :--- |
| `NoWildcardsOnPortalFilter` | `true` / `false` | Matches substring without requiring `*` wildcards. |
| `ShowPortalExtensions` | `true` / `false` | Shows file extensions inside Portal Fences. |
| `PortalBackgroundOpacity` | `0`–`100` | Watermark opacity on Portal Fences. |
| `ExportShortcutsOnFenceDeletion` | `true` / `false` | Moves shortcuts back to Desktop when deleting a fence. |
| `DeleteOriginalShortcutsOnDrop` | `true` / `false` | Deletes original desktop shortcut when dropped into a fence. |
| `DisableNoteAutoSave` | `true` / `false` | Disables automatic saving of Note Fences. |
| `AllowAutoReposition` | `true` / `false` | Allows automatic fence repositioning on screen resolution changes. |

## System & Diagnostics
| Key | Values | Description |
| :--- | :--- | :--- |
| `DisableSingleInstance` | `true` / `false` | Allows running multiple instances simultaneously. |
| `SuppressLaunchWarnings` | `true` / `false` | Suppresses error popups when a shortcut target is missing. |
| `DeletePreviousLogOnStart` | `true` / `false` | Clears `Desktop_Fences.log` on startup. |
| `EnableBackgroundValidationLogging` | `true` / `false` | Enables detailed logging for background target checks. |
