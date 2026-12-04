# TaskbarFrostCompanion · 桌面节气全景壁纸与任务栏漫游伴侣

A lightweight, **zero-dependency** Windows 10/11 **dual-layer** desktop seasonal companion written in pure C# WPF (.NET Framework 4.x built-in compiler — no Visual Studio or .NET SDK download required). Inspired by [SnowTale](https://github.com/zeyu-snowtale/SnowTale).

一款轻量、**零第三方依赖**的 Windows 10/11 **双层桌面节气伴侣**：当你回到桌面时，呈现完整全景动态壁纸与四季高空奇观；当你打开任意应用窗口时，桌面壁纸层自动退居窗口后方或隐藏，**只保留底部任务栏上的冰晶、季节景观与小人陪你办公**。

---

## ✨ Highlights / 核心特性

- **Dual-Layer Smart Architecture / 双层智能模式（桌面全景 ↔ 仅任务栏）**
  - **Desktop Wallpaper Layer (`桌面壁纸层` — Default)**: Sandwiched cleanly inside `Progman` / `WorkerW` **behind desktop icons** (`SHELLDLL_DefView`) with native **Windows 11 24H2 / 26H2 raised-desktop (`WS_EX_NOREDIRECTIONBITMAP`)** support. Any open application window naturally covers it and automatically pauses its render loop (~0% CPU while working), leaving only the bottom taskbar overlay visible.
  - **Strict Desktop-Only Mode (`仅纯桌面显示`)**: Automatically hides the fullscreen desktop layer whenever any visible application window is open, and restores it as soon as you return to an empty desktop (`Win+D` or minimize all).
  - **Scenic vs. Original Wallpaper (`动态全景` / `原壁纸+特效`)**: Enjoy 15 painterly layered mountain/cabin landscapes with curling chimney smoke & aurora ribbons, or keep your own Windows wallpaper topped with falling snow, string lights, reindeer sleighs, and growing side trees.
- **Full-Screen Desktop Animations (SnowTale-Inspired) / 桌面全景节气动画**
  - **Top-Edge String Lights & Garland**: 4-color glowing fairy bulbs, autumn paper lanterns, spring sakura vines, or rain windchimes.
  - **3-Layer Depth Atmospheric Particles**: Bokeh flakes + 6-point crystal snow (winter), fluttering cherry petals (spring), swirling maple leaves (autumn), angled rain droplets (rain), and glowing fireflies (summer).
  - **High-Altitude Sky Events**: Santa's sleigh with 3 galloping reindeer (Rudolph leading) dropping parachute gift boxes onto the side pine trees, migrating geese, kites, cloud-whales, and moon boats.
  - **Growing Side Seasonal Trees**: Left/right corner evergreens & seasonal trees that collect ornaments from passing sleigh drops and burst into celebratory sparkles.

- **15 Visual Themes + Full 24 Solar Terms / 15 种视觉主题 + 24 节气联动**
  - Automatic `SmartAuto` mode blends **24 Solar Terms** (seasonality), **daily variation** (`DaySeed`), and **live weather** (`wttr.in` rain / snow / fog overrides).
  - Manual lock for all 15 themes: `WinterFrost`, `RainRipples`, `SpringBlossom`, `SummerFireflies`, `AutumnLeaves`, `DawnMist`, `MorningBreeze`, `AfternoonSun`, `SunsetGlow`, `StarryNight`, `MidnightAurora`, `CloudyMist`, `PrismShimmer`, `SakuraMoon`, `EmberLantern`.
- **Frosted-Glass Hoarfrost Texture / 磨砂冰晶质感**
  - Delicate powdery micro-grain, subtle curved feather-plumes, calm wavy top rim with subtle contrast halo (clearly visible over both light browser pages and dark apps), dynamic glass shimmer sweep, and twinkling crystal specks.
- **30+ Miniature Seasonal Props / 30+ 种随季节变化的微型地面景观**
  - **Winter (10 types)**: Snow mounds (can grow mini snowmen), scarfed snowmen, snow-capped pine trees with twinkling lights, glowing winter street lamps, wrapped gift boxes, snowy logs, tiny glowing igloos, trail signposts, flickering campfires, candy canes.
  - **Rain / Autumn / Spring / Summer (6 types each)**: Reflective puddles with ripples & bobbing paper boats, mushrooms, frog on lilypad, wooden park benches, mini pumpkins, spinning pinwheels, flower sprouts, and glowing firefly jars.
- **Multi-Level Interactive Companion (Above & Inside Taskbar) / 上下双层自由行动的小人**
  - **On the taskbar rim**: Strolls leaving footprints, drives 4-livery seasonal vehicles (**4-color Christmas Sleighs/Snowplows** in winter, paper boat in rain, cart/scooter in autumn/spring), tumbles off the screen edge (`EdgeTumbleFall`) or hangs on by its hands (`EdgeHangClimb`), peeks & climbs back up (`PeekUp` / `ClimbUp`), **parachutes down onto the taskbar (`ParachuteDrop`)**, rolls & throws snowballs, warms hands at lamps/campfires, sips steaming cocoa, makes snow angels, floats with a pastel balloon, does cartwheels & handstands, naps (`z`), dances (`♪`), and waves at your cursor.
  - **Inside the frosted taskbar**: Drops straight into the taskbar (`DropIntoTaskbar`), ice skates with ice shavings & mid-glide spins (`TaskbarIceSkate`), zooms across the taskbar floor in its sleigh (`TaskbarSleighZoom`), swings on a rope (`SwingRope`), shimmies along the rim (`ShimmyAlongRim`), peeks from the bottom edge (`TaskbarPeekBottom`), and springs right back onto the top!
  - Built-in anti-repetition director tracks recent actions so consecutive performances stay fresh.
- **Autonomous Seasonal Critter / 同行小萌宠**
  - Winter Robin (`雪地知更鸟`), Rainy Golden Duckling, Autumn Fluffy-Tailed Squirrel, Spring Pastel Butterfly, and Summer Firefly-Bird hopping, flying arcs across the frost band, and diving down into the taskbar.
- **Windows 11 Bulletproof Overlay / 稳定穿透与自动避让**
  - 100% click-through (`WS_EX_TRANSPARENT | WS_EX_NOACTIVATE`), system tray toggleable, auto-hides for true fullscreen videos/games, and protected by `SetWinEventHook` + `WM_WINDOWPOSCHANGING` hook so clicking the Windows 11 taskbar never buries the effect.

---

## 📁 Project Structure / 项目结构

```text
TaskbarFrostCompanion/
├── build.ps1                          # One-click PowerShell build script (uses built-in csc.exe)
├── build.bat                          # Convenience batch wrapper (bypasses execution policy)
├── LICENSE                            # MIT License
├── README.md
└── src/
    ├── Program.cs                           # Entry point, single-instance mutex, theme/desktop enums & solar terms
    ├── OverlayController.cs                 # Tray icon, dual-layer menu, weather fetching & theme scheduler
    ├── DesktopWallpaperWindow.Core.cs       # Win11 24H2/26H2 Progman child attachment & smart visibility monitor
    ├── DesktopWallpaperWindow.Backdrop.cs   # Cached scenic palettes / original wallpaper overlay + aurora/smoke
    ├── DesktopWallpaperWindow.SnowTale.cs   # 3-layer snow, top fairy lights, Santa sleigh drops & growing trees
    ├── FrostOverlayWindow.Core.cs           # Transparent topmost taskbar window, DPI handling & Z-order hooks
    ├── FrostOverlayWindow.Frost.cs          # Powdery hoarfrost grain, curved plumes, shimmer & wavy rim
    ├── FrostOverlayWindow.Particles.cs      # Rising stardust motes, rain droplets/ripples, petals & shooting stars
    ├── FrostOverlayWindow.Props.cs          # Seasonal ground props & burst particles
    ├── FrostOverlayWindow.Walker.cs         # Multi-level companion state machine, 4-livery sleigh & vector sprite
    └── FrostOverlayWindow.Critter.cs        # Autonomous seasonal companion critter
```

---

## 🚀 Quick Start / 快速开始

### Requirements / 环境要求
- Windows 10 or Windows 11 (`.NET Framework 4.x` is pre-installed on every Windows 10/11 system).

### Build & Run / 编译与运行
1. Clone or download this repository.
2. Run `build.bat` (or run PowerShell):
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1 -Launch
   ```
3. Right-click the snowflake icon in the **Windows System Tray** to:
- Toggle **Effect**, **Desktop Scene Mode** (`WallpaperLayer` / `StrictDesktopOnly` / `TaskbarOnly`), **Backdrop Style** (`Scenic` / `Original Wallpaper + FX`), **Top Lights**, **Side Trees**, or **Summon Sky Event**
   - Toggle **Walker & Sleigh (`任务栏散步小人与圣诞雪橇`)** independently
   - Switch **15 Themes**, **SmartAuto**, **SolarOnly**, or **Next Daily Style**
   - Adjust **Intensity**: `Subtle` (轻柔) / `Standard` (精致) / `Rich` (浓郁)
   - Set **Weather City** (stored in `city.txt`, e.g., `Wuhan`, `Beijing`, `Tokyo`)
   - Toggle **Auto-Start** (`HKCU\Software\Windows\CurrentVersion\Run`)

---

## 🙌 Acknowledgments & License

- Fullscreen desktop experience inspired by **[zeyu-snowtale/SnowTale](https://github.com/zeyu-snowtale/SnowTale)**.
- Licensed under the [MIT License](LICENSE).