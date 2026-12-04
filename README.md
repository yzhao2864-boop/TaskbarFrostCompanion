# TaskbarFrostCompanion

Windows 11 / 10 **全自动动态氛围桌面壁纸 + 底部任务栏玻璃霜雪陪伴装饰**（C# / WPF 零第三方依赖单文件编译）。

设计思路：**桌面空白时给你一幅会随时间流动的风景壁纸与景深特效，打开任意应用时壁纸层自然退到应用窗口下方（或自动隐藏），只保留底部任务栏上的轻透装饰陪伴**——装完即走，不需要频繁手动操作。

## 核心亮点

- **全自动时间流动引擎（90 分钟一景 + 15 分钟天体推进）**
  - 按当地真实时间、90 分钟微时段、日期种子、二十四节气与实时天气，在 15 种主题与 4 套景致之间平滑交叉淡入淡出切换。
  - 太阳与蛾眉月按真实时钟轨道在空中缓行；`WinterFrost`、`RainRipples`、`CloudyMist`、`SpringBlossom`、`AutumnLeaves` 会随昼夜晨昏自动调节天光冷暖。
- **壁纸 · 天空 · 粒子 · 任务栏全套 1 对 1 配套**
  - **4 套动态地貌景致**：雪山木屋（`AlpineCabin`）、雪峰静湖（`LakesideReflection`）、水墨山亭（`PavilionHills`）、海岸灯塔（`CoastalLighthouse`），自带体积光束、湖面波纹月影、极光丝带、炊烟与旋转灯塔光束。
  - **15 种主题全套同步**：前景飘雪/樱瓣/萤火虫/孔明灯火星/细雨/光斑，顶部装饰与高空奇观（圣诞雪橇、流星雨、孔明灯、南归大雁、春燕风筝、云鲸、月亮船）随当前主题严格配套，并在白昼开放天空自动保持画面通透。
  - **任务栏底层视觉同步**：底栏霜冻冰晶、蝴蝶/光点/雪花与桌面小人圣诞车动作与当前主题实时一致。
- **零打扰双层窗口架构（兼容 Windows 11 24H2 / 26H2）**
  - **桌面壁纸层 (`DesktopWallpaperWindow`)**：挂载于 `Progman` 下层并贴紧桌面图标 (`SHELLDLL_DefView`) 之后，兼容 Win11 Raised Desktop；打开任何普通应用即自动被遮挡并暂停背景计算（也支持严格模式下直接隐藏）。
  - **任务栏覆盖层 (`FrostOverlayWindow`)**：独立无焦点穿透层置于任务栏区域，永远不妨碍鼠标点击或窗口切换。
- **极简免维护托盘菜单**
  - 仅保留状态提示、开关、`换一幅风景 (Next Look)`、`显示方式`、15 种风格锁定、氛围浓度、城市天气联动与开机自启。

## 编译与运行

无需 Visual Studio 或 NuGet，直接使用系统自带 .NET Framework 4.x 编译器打包为单文件 `TaskbarFrostEffect.exe`：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
Start-Process .\TaskbarFrostEffect.exe
```

## 目录结构

- `src/Program.cs`：入口、`VisualTheme`、`DesktopSceneVariant` 与二十四节气计算
- `src/OverlayController.cs`：托盘控制、`SmartAuto` 90 分钟轮换调度与 `wttr.in` 天气联动
- `src/DesktopWallpaperWindow.Core.cs`：Win11/10 `Progman`/`WorkerW` 挂载、交叉淡入淡出与窗口遮挡检测
- `src/DesktopWallpaperWindow.Backdrop.cs`：4 套风景绘制、实时天体轨道与动态大气光效
- `src/DesktopWallpaperWindow.SnowTale.cs`：15 主题配套粒子、顶部装饰与高空奇观动画
- `src/FrostOverlayWindow.*.cs`：任务栏冰晶光效与桌面小人动作引擎
- `build.ps1` / `build.bat`：单文件一键编译脚本

## 致谢与灵感

- 桌面全屏雪景氛围、远近景深与圣诞雪橇等灵感参考自 [zeyu-snowtale/SnowTale](https://github.com/zeyu-snowtale/SnowTale)。
