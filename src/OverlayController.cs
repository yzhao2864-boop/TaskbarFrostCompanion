using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace TaskbarFrostEffect
{
    public class OverlayController
    {
        private FrostOverlayWindow _window;
        private DesktopWallpaperWindow _desktopWindow;
        private NotifyIcon _trayIcon;
        private ToolStripMenuItem _toggleItem;
        private ToolStripMenuItem _desktopModeLayerItem;
        private ToolStripMenuItem _desktopModeStrictItem;
        private ToolStripMenuItem _desktopModeOffItem;
        private ToolStripMenuItem _backdropScenicItem;
        private ToolStripMenuItem _backdropOriginalItem;
        private ToolStripMenuItem _statusItem;
        private ToolStripMenuItem _solarWeatherItem;
        private ToolStripMenuItem _weatherOverrideItem;
        private ToolStripMenuItem _autoStartItem;
        private ToolStripMenuItem _subtleItem;
        private ToolStripMenuItem _standardItem;
        private ToolStripMenuItem _richItem;
        private readonly Dictionary<ThemeMode, ToolStripMenuItem> _modeItems = new Dictionary<ThemeMode, ToolStripMenuItem>();

        private DispatcherTimer _weatherTimer;
        private DispatcherTimer _scheduleTimer;
        private ThemeMode _themeMode = ThemeMode.SmartAuto;
        private WeatherInfo _latestWeather = new WeatherInfo { IsValid = false };
        private string _customCity = "Wuhan";
        private bool _weatherOverrideEnabled = true;
        private int _dailyRollOffset = 0;
        private int _lastCheckedDay = -1;
        private int _lastCheckedMicroSlot = -1;
        private readonly Random _rng = new Random();

        private const string AppName = "TaskbarFrostEffect";
        private const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private string ConfigPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "city.txt"); }
        }

        public void Start()
        {
            LoadCityConfig();
            _weatherOverrideEnabled = true;

            _window = new FrostOverlayWindow();
            _desktopWindow = new DesktopWallpaperWindow();
            SetupTrayIcon();
            ApplyResolvedTheme();
            _desktopWindow.Show();
            _window.Show();

            _scheduleTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromSeconds(60)
            };
            _scheduleTimer.Tick += (s, e) => ApplyResolvedTheme();
            _scheduleTimer.Start();

            _weatherTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMinutes(30)
            };
            _weatherTimer.Tick += (s, e) =>
            {
                if (_weatherOverrideEnabled) FetchWeatherAsync();
            };
            _weatherTimer.Start();

            FetchWeatherAsync();
        }

        private void LoadCityConfig()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string txt = File.ReadAllText(ConfigPath).Trim();
                    if (!string.IsNullOrEmpty(txt))
                    {
                        _customCity = txt;
                    }
                }
                else
                {
                    _customCity = "Wuhan";
                }
            }
            catch
            {
                _customCity = "Wuhan";
            }
        }

        private void SaveCityConfig(string city)
        {
            _customCity = (city ?? "").Trim();
            try
            {
                if (string.IsNullOrEmpty(_customCity))
                {
                    if (File.Exists(ConfigPath)) File.Delete(ConfigPath);
                }
                else
                {
                    File.WriteAllText(ConfigPath, _customCity);
                }
            }
            catch { }
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new NotifyIcon
            {
                Icon = CreateTrayIcon(),
                Text = "桌面底部栏百变节气特效",
                Visible = true
            };

            var menu = new ContextMenuStrip();

            _statusItem = new ToolStripMenuItem("当前：计算中...") { Enabled = false };
            _solarWeatherItem = new ToolStripMenuItem("节气：计算中...") { Enabled = false };
            menu.Items.Add(_statusItem);
            menu.Items.Add(_solarWeatherItem);
            menu.Items.Add(new ToolStripSeparator());

            _toggleItem = new ToolStripMenuItem("启用装饰特效 (Enabled)", null, (s, e) =>
            {
                bool next = !_window.IsEffectEnabled;
                _window.IsEffectEnabled = next;
                _toggleItem.Checked = next;
                if (next) _window.Show();
                else _window.Hide();
                if (_desktopWindow != null) _desktopWindow.SetEnabled(next);
            })
            { Checked = true };
            menu.Items.Add(_toggleItem);

            menu.Items.Add(new ToolStripMenuItem("换一幅风景 (Next Look)", null, (s, e) => NextDailyStyle()));

            var displayMenu = new ToolStripMenuItem("显示方式 (Display)");
            _desktopModeLayerItem = new ToolStripMenuItem("全屏桌面背景 + 底部栏（打开应用自动被盖住 · 推荐）", null, (s, e) => SetDesktopSceneMode(DesktopSceneMode.WallpaperLayer)) { Checked = true };
            _desktopModeStrictItem = new ToolStripMenuItem("仅纯桌面全屏（打开应用即隐藏背景）", null, (s, e) => SetDesktopSceneMode(DesktopSceneMode.StrictDesktopOnly));
            _desktopModeOffItem = new ToolStripMenuItem("仅保留底部任务栏效果", null, (s, e) => SetDesktopSceneMode(DesktopSceneMode.TaskbarOnly));
            displayMenu.DropDownItems.Add(_desktopModeLayerItem);
            displayMenu.DropDownItems.Add(_desktopModeStrictItem);
            displayMenu.DropDownItems.Add(_desktopModeOffItem);
            displayMenu.DropDownItems.Add(new ToolStripSeparator());
            _backdropScenicItem = new ToolStripMenuItem("背景：动态手绘风景（随时间自动变化）", null, (s, e) => SetDesktopBackdropStyle(DesktopBackdropStyle.ScenicSeasonal)) { Checked = true };
            _backdropOriginalItem = new ToolStripMenuItem("背景：保留原壁纸 + 叠加动态氛围", null, (s, e) => SetDesktopBackdropStyle(DesktopBackdropStyle.OriginalWallpaperOverlay));
            displayMenu.DropDownItems.Add(_backdropScenicItem);
            displayMenu.DropDownItems.Add(_backdropOriginalItem);
            menu.Items.Add(displayMenu);

            var themeMenu = new ToolStripMenuItem("风格锁定 (Theme)");
            AddThemeModeItem(themeMenu, ThemeMode.SmartAuto, "全自动随时间轮换（推荐 · 90分钟一景）");
            AddThemeModeItem(themeMenu, ThemeMode.SolarOnly, "跟随二十四节气锁定 (Solar Term)");
            themeMenu.DropDownItems.Add(new ToolStripSeparator());
            AddThemeModeItem(themeMenu, ThemeMode.DawnMist, "时段 · 拂晓晨曦 (Dawn Mist)");
            AddThemeModeItem(themeMenu, ThemeMode.MorningBreeze, "时段 · 上午清风 (Morning Breeze)");
            AddThemeModeItem(themeMenu, ThemeMode.AfternoonSun, "时段 · 午后暖阳 (Afternoon Sun)");
            AddThemeModeItem(themeMenu, ThemeMode.SunsetGlow, "时段 · 黄昏暮霞 (Sunset Glow)");
            AddThemeModeItem(themeMenu, ThemeMode.StarryNight, "时段 · 夜晚星河流星 (Starry Night)");
            AddThemeModeItem(themeMenu, ThemeMode.MidnightAurora, "时段 · 深夜极光 (Midnight Aurora)");
            themeMenu.DropDownItems.Add(new ToolStripSeparator());
            AddThemeModeItem(themeMenu, ThemeMode.CloudyMist, "百变 · 薄雾云澜 (Cloudy Mist)");
            AddThemeModeItem(themeMenu, ThemeMode.PrismShimmer, "百变 · 虹彩琉璃星芒 (Prism Shimmer)");
            AddThemeModeItem(themeMenu, ThemeMode.SakuraMoon, "百变 · 月影花雨 (Sakura Moon)");
            AddThemeModeItem(themeMenu, ThemeMode.EmberLantern, "百变 · 暖灯流萤 (Ember Lantern)");
            themeMenu.DropDownItems.Add(new ToolStripSeparator());
            AddThemeModeItem(themeMenu, ThemeMode.WinterFrost, "冬 · 冰晶星雪 (Winter Frost)");
            AddThemeModeItem(themeMenu, ThemeMode.SpringBlossom, "春 · 落樱微风 (Spring Blossom)");
            AddThemeModeItem(themeMenu, ThemeMode.SummerFireflies, "夏 · 萤火清波 (Summer Fireflies)");
            AddThemeModeItem(themeMenu, ThemeMode.AutumnLeaves, "秋 · 金叶霜华 (Autumn Leaves)");
            AddThemeModeItem(themeMenu, ThemeMode.RainRipples, "雨 · 细雨涟漪 (Rain Ripples)");
            menu.Items.Add(themeMenu);

            var intensityMenu = new ToolStripMenuItem("氛围浓度 (Intensity)");
            _subtleItem = new ToolStripMenuItem("轻柔 (Subtle)", null, (s, e) => SetIntensity(EffectIntensity.Subtle));
            _standardItem = new ToolStripMenuItem("精致 (Standard)", null, (s, e) => SetIntensity(EffectIntensity.Standard)) { Checked = true };
            _richItem = new ToolStripMenuItem("浓郁 (Rich)", null, (s, e) => SetIntensity(EffectIntensity.Rich));
            intensityMenu.DropDownItems.AddRange(new ToolStripItem[] { _subtleItem, _standardItem, _richItem });
            menu.Items.Add(intensityMenu);

            menu.Items.Add(new ToolStripSeparator());

            _weatherOverrideItem = new ToolStripMenuItem("天气实况联动 (Weather Sync)", null, (s, e) =>
            {
                _weatherOverrideEnabled = !_weatherOverrideEnabled;
                _weatherOverrideItem.Checked = _weatherOverrideEnabled;
                if (_weatherOverrideEnabled)
                {
                    FetchWeatherAsync();
                }
                else
                {
                    ApplyResolvedTheme();
                }
            })
            { Checked = _weatherOverrideEnabled };
            menu.Items.Add(_weatherOverrideItem);

            menu.Items.Add(new ToolStripMenuItem("设置天气城市 (Set City)...", null, (s, e) => PromptSetCity()));

            _autoStartItem = new ToolStripMenuItem("开机自启 (Auto-Start)", null, (s, e) => ToggleAutoStart())
            {
                Checked = IsAutoStartEnabled()
            };
            menu.Items.Add(_autoStartItem);

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("退出 (Exit)", null, (s, e) =>
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                if (_desktopWindow != null) _desktopWindow.DetachAndClose();
                _window.Close();
                System.Windows.Application.Current.Shutdown();
            }));

            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.DoubleClick += (s, e) =>
            {
                bool next = !_window.IsEffectEnabled;
                _window.IsEffectEnabled = next;
                _toggleItem.Checked = next;
                if (next) _window.Show();
                else _window.Hide();
                if (_desktopWindow != null) _desktopWindow.SetEnabled(next);
            };
        }

        private void AddThemeModeItem(ToolStripMenuItem parent, ThemeMode mode, string label)
        {
            var item = new ToolStripMenuItem(label, null, (s, e) => SetThemeMode(mode))
            {
                Checked = (mode == _themeMode)
            };
            _modeItems[mode] = item;
            parent.DropDownItems.Add(item);
        }

        private void SetThemeMode(ThemeMode mode)
        {
            _themeMode = mode;
            foreach (var kv in _modeItems)
            {
                kv.Value.Checked = (kv.Key == mode);
            }
            ApplyResolvedTheme();
        }

        private void NextDailyStyle()
        {
            _dailyRollOffset++;
            if (_themeMode != ThemeMode.SmartAuto)
            {
                SetThemeMode(ThemeMode.SmartAuto);
            }
            else
            {
                ApplyResolvedTheme();
            }
        }

        private void PreviewRandomTheme()
        {
            ThemeMode[] candidates =
            {
                ThemeMode.DawnMist, ThemeMode.MorningBreeze, ThemeMode.AfternoonSun,
                ThemeMode.SunsetGlow, ThemeMode.StarryNight, ThemeMode.MidnightAurora,
                ThemeMode.CloudyMist, ThemeMode.PrismShimmer, ThemeMode.SakuraMoon, ThemeMode.EmberLantern,
                ThemeMode.WinterFrost, ThemeMode.SpringBlossom, ThemeMode.SummerFireflies,
                ThemeMode.AutumnLeaves, ThemeMode.RainRipples
            };
            ThemeMode picked = candidates[_rng.Next(candidates.Length)];
            if (picked == _themeMode)
            {
                picked = candidates[(_rng.Next(candidates.Length - 1) + 1) % candidates.Length];
            }
            SetThemeMode(picked);
        }

        private void SetIntensity(EffectIntensity intensity)
        {
            _window.SetIntensity(intensity);
            if (_desktopWindow != null) _desktopWindow.SetIntensity(intensity);
            _subtleItem.Checked = intensity == EffectIntensity.Subtle;
            _standardItem.Checked = intensity == EffectIntensity.Standard;
            _richItem.Checked = intensity == EffectIntensity.Rich;
        }

        private void SetDesktopSceneMode(DesktopSceneMode mode)
        {
            if (_desktopWindow != null) _desktopWindow.SetSceneMode(mode);
            _desktopModeLayerItem.Checked = mode == DesktopSceneMode.WallpaperLayer;
            _desktopModeStrictItem.Checked = mode == DesktopSceneMode.StrictDesktopOnly;
            _desktopModeOffItem.Checked = mode == DesktopSceneMode.TaskbarOnly;
        }

        private void SetDesktopBackdropStyle(DesktopBackdropStyle style)
        {
            if (_desktopWindow != null) _desktopWindow.SetBackdropStyle(style);
            _backdropScenicItem.Checked = style == DesktopBackdropStyle.ScenicSeasonal;
            _backdropOriginalItem.Checked = style == DesktopBackdropStyle.OriginalWallpaperOverlay;
        }

        private void PromptSetCity()
        {
            using (var form = new Form())
            {
                form.Text = "设置天气城市 (例如 Wuhan / Beijing)";
                form.Width = 380;
                form.Height = 148;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.StartPosition = FormStartPosition.CenterScreen;

                var lbl = new Label { Left = 16, Top = 10, Width = 335, Text = "输入城市拼音或英文（留空则按IP自动定位）：" };
                var tb = new TextBox { Left = 16, Top = 34, Width = 330, Text = _customCity };
                var ok = new Button { Text = "确定", Left = 186, Top = 70, Width = 75, DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "取消", Left = 271, Top = 70, Width = 75, DialogResult = DialogResult.Cancel };
                form.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
                form.AcceptButton = ok;
                form.CancelButton = cancel;

                if (form.ShowDialog() == DialogResult.OK)
                {
                    SaveCityConfig(tb.Text);
                    _weatherOverrideEnabled = true;
                    _weatherOverrideItem.Checked = true;
                    FetchWeatherAsync();
                }
            }
        }

        private void FetchWeatherAsync()
        {
            string cityParam = string.IsNullOrEmpty(_customCity) ? "" : Uri.EscapeDataString(_customCity);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                WeatherInfo info = null;
                try
                {
                    string url = "https://wttr.in/" + cityParam + "?format=j1";
                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.Timeout = 6000;
                    req.UserAgent = "TaskbarFrostEffect/3.0";
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var reader = new StreamReader(resp.GetResponseStream()))
                    {
                        string json = reader.ReadToEnd();
                        info = ParseWttrJson(json);
                    }
                }
                catch
                {
                    info = new WeatherInfo { IsValid = false };
                }

                if (_window != null)
                {
                    _window.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _latestWeather = info ?? new WeatherInfo { IsValid = false };
                        ApplyResolvedTheme();
                    }));
                }
            });
        }

        private static WeatherInfo ParseWttrJson(string json)
        {
            var info = new WeatherInfo { UpdatedAt = DateTime.Now, IsValid = false };
            var codeMatch = Regex.Match(json, "\"weatherCode\"\\s*:\\s*\"(\\d+)\"");
            var tempMatch = Regex.Match(json, "\"temp_C\"\\s*:\\s*\"(-?\\d+)\"");
            var descMatch = Regex.Match(json, "\"weatherDesc\"\\s*:\\s*\\[\\s*\\{\\s*\"value\"\\s*:\\s*\"([^\"]+)\"");
            var areaMatch = Regex.Match(json, "\"areaName\"\\s*:\\s*\\[\\s*\\{\\s*\"value\"\\s*:\\s*\"([^\"]+)\"");

            if (codeMatch.Success)
            {
                info.Code = int.Parse(codeMatch.Groups[1].Value);
                info.TempC = tempMatch.Success ? tempMatch.Groups[1].Value : "?";
                info.Desc = descMatch.Success ? descMatch.Groups[1].Value : "";
                info.Area = areaMatch.Success ? areaMatch.Groups[1].Value : "";
                info.IsValid = true;
            }
            return info;
        }

        private static int GetTimeSlot(DateTime now, out string slotName)
        {
            double h = now.TimeOfDay.TotalHours;
            if (h >= 5.5 && h < 8.5) { slotName = "拂晓"; return 0; }
            if (h >= 8.5 && h < 11.5) { slotName = "上午"; return 1; }
            if (h >= 11.5 && h < 16.5) { slotName = "午后"; return 2; }
            if (h >= 16.5 && h < 19.5) { slotName = "黄昏"; return 3; }
            if (h >= 19.5 && h < 23.0) { slotName = "夜晚"; return 4; }
            slotName = "深夜";
            return 5;
        }

        private static VisualTheme GetLivingTimeAndSeasonTheme(DateTime now, int termIdx, int slot, int microSlot, int rollOffset)
        {
            bool isWinter = (termIdx >= 18 || termIdx <= 1);
            bool isSpring = (termIdx >= 2 && termIdx <= 7);
            bool isSummer = (termIdx >= 8 && termIdx <= 13);
            bool isAutumn = (termIdx >= 14 && termIdx <= 17);

            VisualTheme[] pool;
            switch (slot)
            {
                case 0:
                    pool = isWinter
                        ? new[] { VisualTheme.DawnMist, VisualTheme.WinterFrost, VisualTheme.CloudyMist, VisualTheme.MorningBreeze }
                        : isSpring
                        ? new[] { VisualTheme.DawnMist, VisualTheme.SpringBlossom, VisualTheme.MorningBreeze, VisualTheme.CloudyMist }
                        : new[] { VisualTheme.DawnMist, VisualTheme.MorningBreeze, VisualTheme.CloudyMist, VisualTheme.AfternoonSun };
                    break;
                case 1:
                    pool = isWinter
                        ? new[] { VisualTheme.WinterFrost, VisualTheme.MorningBreeze, VisualTheme.PrismShimmer, VisualTheme.CloudyMist }
                        : isSpring
                        ? new[] { VisualTheme.SpringBlossom, VisualTheme.MorningBreeze, VisualTheme.PrismShimmer, VisualTheme.CloudyMist }
                        : isAutumn
                        ? new[] { VisualTheme.AutumnLeaves, VisualTheme.MorningBreeze, VisualTheme.CloudyMist, VisualTheme.PrismShimmer }
                        : new[] { VisualTheme.MorningBreeze, VisualTheme.AfternoonSun, VisualTheme.PrismShimmer, VisualTheme.CloudyMist };
                    break;
                case 2:
                    pool = isWinter
                        ? new[] { VisualTheme.AfternoonSun, VisualTheme.WinterFrost, VisualTheme.PrismShimmer, VisualTheme.CloudyMist }
                        : isAutumn
                        ? new[] { VisualTheme.AutumnLeaves, VisualTheme.AfternoonSun, VisualTheme.CloudyMist, VisualTheme.PrismShimmer }
                        : isSpring
                        ? new[] { VisualTheme.SpringBlossom, VisualTheme.AfternoonSun, VisualTheme.MorningBreeze, VisualTheme.PrismShimmer }
                        : new[] { VisualTheme.AfternoonSun, VisualTheme.MorningBreeze, VisualTheme.PrismShimmer, VisualTheme.CloudyMist };
                    break;
                case 3:
                    pool = isAutumn
                        ? new[] { VisualTheme.AutumnLeaves, VisualTheme.SunsetGlow, VisualTheme.EmberLantern, VisualTheme.DawnMist }
                        : new[] { VisualTheme.SunsetGlow, VisualTheme.EmberLantern, VisualTheme.DawnMist, VisualTheme.AutumnLeaves };
                    break;
                case 4:
                    pool = isWinter
                        ? new[] { VisualTheme.StarryNight, VisualTheme.WinterFrost, VisualTheme.EmberLantern, VisualTheme.PrismShimmer }
                        : isSummer
                        ? new[] { VisualTheme.SummerFireflies, VisualTheme.StarryNight, VisualTheme.SakuraMoon, VisualTheme.EmberLantern }
                        : new[] { VisualTheme.StarryNight, VisualTheme.SakuraMoon, VisualTheme.EmberLantern, VisualTheme.PrismShimmer };
                    break;
                default:
                    pool = isWinter
                        ? new[] { VisualTheme.MidnightAurora, VisualTheme.StarryNight, VisualTheme.WinterFrost, VisualTheme.PrismShimmer }
                        : new[] { VisualTheme.MidnightAurora, VisualTheme.StarryNight, VisualTheme.SakuraMoon, VisualTheme.PrismShimmer };
                    break;
            }

            int idx = Math.Abs(now.Year * 41 + now.DayOfYear * 17 + microSlot * 5 + rollOffset) % pool.Length;
            return pool[idx];
        }

        private static DesktopSceneVariant ResolveSceneVariant(DateTime now, VisualTheme theme, int microSlot, int rollOffset)
        {
            DesktopSceneVariant[] pool;
            switch (theme)
            {
                case VisualTheme.WinterFrost:
                    pool = new[] { DesktopSceneVariant.AlpineCabin, DesktopSceneVariant.LakesideReflection };
                    break;
                case VisualTheme.MidnightAurora:
                    pool = new[] { DesktopSceneVariant.AlpineCabin, DesktopSceneVariant.LakesideReflection, DesktopSceneVariant.CoastalLighthouse };
                    break;
                case VisualTheme.StarryNight:
                    pool = new[] { DesktopSceneVariant.LakesideReflection, DesktopSceneVariant.CoastalLighthouse, DesktopSceneVariant.AlpineCabin };
                    break;
                case VisualTheme.PrismShimmer:
                    pool = new[] { DesktopSceneVariant.LakesideReflection, DesktopSceneVariant.AlpineCabin, DesktopSceneVariant.CoastalLighthouse };
                    break;
                case VisualTheme.DawnMist:
                    pool = new[] { DesktopSceneVariant.PavilionHills, DesktopSceneVariant.LakesideReflection, DesktopSceneVariant.CoastalLighthouse };
                    break;
                case VisualTheme.MorningBreeze:
                    pool = new[] { DesktopSceneVariant.CoastalLighthouse, DesktopSceneVariant.PavilionHills, DesktopSceneVariant.LakesideReflection };
                    break;
                case VisualTheme.AfternoonSun:
                    pool = new[] { DesktopSceneVariant.AlpineCabin, DesktopSceneVariant.CoastalLighthouse, DesktopSceneVariant.PavilionHills };
                    break;
                case VisualTheme.SunsetGlow:
                    pool = new[] { DesktopSceneVariant.CoastalLighthouse, DesktopSceneVariant.LakesideReflection, DesktopSceneVariant.PavilionHills };
                    break;
                case VisualTheme.CloudyMist:
                    pool = new[] { DesktopSceneVariant.PavilionHills, DesktopSceneVariant.LakesideReflection, DesktopSceneVariant.CoastalLighthouse };
                    break;
                case VisualTheme.SakuraMoon:
                case VisualTheme.SpringBlossom:
                    pool = new[] { DesktopSceneVariant.PavilionHills, DesktopSceneVariant.LakesideReflection };
                    break;
                case VisualTheme.SummerFireflies:
                    pool = new[] { DesktopSceneVariant.LakesideReflection, DesktopSceneVariant.PavilionHills };
                    break;
                case VisualTheme.AutumnLeaves:
                    pool = new[] { DesktopSceneVariant.PavilionHills, DesktopSceneVariant.AlpineCabin, DesktopSceneVariant.LakesideReflection };
                    break;
                case VisualTheme.EmberLantern:
                    pool = new[] { DesktopSceneVariant.PavilionHills, DesktopSceneVariant.AlpineCabin };
                    break;
                case VisualTheme.RainRipples:
                default:
                    pool = new[] { DesktopSceneVariant.LakesideReflection, DesktopSceneVariant.CoastalLighthouse, DesktopSceneVariant.PavilionHills };
                    break;
            }
            int idx = Math.Abs(now.Year * 11 + now.DayOfYear * 7 + microSlot + rollOffset) % pool.Length;
            return pool[idx];
        }

        private static string GetSceneVariantName(DesktopSceneVariant variant)
        {
            switch (variant)
            {
                case DesktopSceneVariant.LakesideReflection: return "雪峰静湖";
                case DesktopSceneVariant.PavilionHills: return "水墨山亭";
                case DesktopSceneVariant.CoastalLighthouse: return "海岸灯塔";
                case DesktopSceneVariant.AlpineCabin:
                default: return "雪山木屋";
            }
        }

        private void ApplyResolvedTheme()
        {
            DateTime now = DateTime.Now;
            string slotName;
            int slot = GetTimeSlot(now, out slotName);
            int microSlot = (int)(now.TimeOfDay.TotalMinutes / 90.0);

            if ((_lastCheckedDay != -1 && _lastCheckedDay != now.DayOfYear) ||
                (_lastCheckedMicroSlot != -1 && _lastCheckedMicroSlot != microSlot))
            {
                _dailyRollOffset = 0;
            }
            _lastCheckedDay = now.DayOfYear;
            _lastCheckedMicroSlot = microSlot;

            int daySeed = now.Year * 1000 + now.DayOfYear + microSlot * 29 + _dailyRollOffset * 17;
            int termIdx;
            string currentTerm = SolarTermHelper.GetCurrentSolarTerm(now, out termIdx);
            string nextTerm;
            int daysUntilNext;
            SolarTermHelper.GetNextSolarTerm(now, out nextTerm, out daysUntilNext);

            VisualTheme resolved;
            string reasonLabel;

            switch (_themeMode)
            {
                case ThemeMode.DawnMist: resolved = VisualTheme.DawnMist; reasonLabel = "锁定风格"; break;
                case ThemeMode.MorningBreeze: resolved = VisualTheme.MorningBreeze; reasonLabel = "锁定风格"; break;
                case ThemeMode.AfternoonSun: resolved = VisualTheme.AfternoonSun; reasonLabel = "锁定风格"; break;
                case ThemeMode.SunsetGlow: resolved = VisualTheme.SunsetGlow; reasonLabel = "锁定风格"; break;
                case ThemeMode.StarryNight: resolved = VisualTheme.StarryNight; reasonLabel = "锁定风格"; break;
                case ThemeMode.MidnightAurora: resolved = VisualTheme.MidnightAurora; reasonLabel = "锁定风格"; break;
                case ThemeMode.CloudyMist: resolved = VisualTheme.CloudyMist; reasonLabel = "锁定风格"; break;
                case ThemeMode.PrismShimmer: resolved = VisualTheme.PrismShimmer; reasonLabel = "锁定风格"; break;
                case ThemeMode.SakuraMoon: resolved = VisualTheme.SakuraMoon; reasonLabel = "锁定风格"; break;
                case ThemeMode.EmberLantern: resolved = VisualTheme.EmberLantern; reasonLabel = "锁定风格"; break;
                case ThemeMode.WinterFrost: resolved = VisualTheme.WinterFrost; reasonLabel = "锁定风格"; break;
                case ThemeMode.SpringBlossom: resolved = VisualTheme.SpringBlossom; reasonLabel = "锁定风格"; break;
                case ThemeMode.SummerFireflies: resolved = VisualTheme.SummerFireflies; reasonLabel = "锁定风格"; break;
                case ThemeMode.AutumnLeaves: resolved = VisualTheme.AutumnLeaves; reasonLabel = "锁定风格"; break;
                case ThemeMode.RainRipples: resolved = VisualTheme.RainRipples; reasonLabel = "锁定风格"; break;
                case ThemeMode.SolarOnly:
                    resolved = SolarTermHelper.GetThemeForSolarTerm(termIdx);
                    reasonLabel = "节气锁定·" + currentTerm;
                    break;
                case ThemeMode.SmartAuto:
                default:
                    string specialName;
                    int specialIdx;
                    string cityLabel = string.IsNullOrEmpty(_customCity) ? "天气" :
                        (_customCity.Equals("Wuhan", StringComparison.OrdinalIgnoreCase) ? "武汉" : _customCity);

                    if (SolarTermHelper.TryGetSpecialSolarTerm(now, out specialName, out specialIdx))
                    {
                        resolved = SolarTermHelper.GetThemeForSolarTerm(specialIdx);
                        reasonLabel = "节气限定·" + specialName;
                    }
                    else if (_weatherOverrideEnabled && _latestWeather != null && _latestWeather.IsValid && IsSnowCode(_latestWeather.Code))
                    {
                        resolved = VisualTheme.WinterFrost;
                        reasonLabel = cityLabel + "降雪·" + slotName;
                    }
                    else if (_weatherOverrideEnabled && _latestWeather != null && _latestWeather.IsValid && IsRainCode(_latestWeather.Code))
                    {
                        resolved = VisualTheme.RainRipples;
                        reasonLabel = cityLabel + "降雨·" + slotName;
                    }
                    else if (_weatherOverrideEnabled && _latestWeather != null && _latestWeather.IsValid && IsDenseFogCode(_latestWeather.Code))
                    {
                        resolved = VisualTheme.CloudyMist;
                        reasonLabel = cityLabel + "雾霭·" + slotName;
                    }
                    else
                    {
                        resolved = GetLivingTimeAndSeasonTheme(now, termIdx, slot, microSlot, _dailyRollOffset);
                        reasonLabel = (_dailyRollOffset > 0 ? "轻切换·" : "自动·") + currentTerm + "·" + slotName;
                    }
                    break;
            }

            DesktopSceneVariant sceneVariant = ResolveSceneVariant(now, resolved, microSlot, _dailyRollOffset);
            string themeDisplay = GetThemeDisplayName(resolved);
            string sceneDisplay = GetSceneVariantName(sceneVariant);

            if (_statusItem != null)
            {
                _statusItem.Text = string.Format("当前：{0} · {1}（{2}）", themeDisplay, sceneDisplay, reasonLabel);
            }

            if (_solarWeatherItem != null)
            {
                string solarPart = string.Format("节气：{0}（距{1} {2}天）", currentTerm, nextTerm, daysUntilNext);
                if (_weatherOverrideEnabled && _latestWeather != null && _latestWeather.IsValid)
                {
                    string area = string.IsNullOrEmpty(_latestWeather.Area) ? _customCity : _latestWeather.Area;
                    _solarWeatherItem.Text = string.Format("{0} | {1} {2}°C {3}", solarPart, area, _latestWeather.TempC, _latestWeather.Desc);
                }
                else
                {
                    _solarWeatherItem.Text = solarPart;
                }
            }

            if (_trayIcon != null)
            {
                string tip = "桌面装饰 · " + themeDisplay + " / " + sceneDisplay;
                _trayIcon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            }

            _window.SetTheme(resolved, termIdx, daySeed);
            if (_desktopWindow != null) _desktopWindow.SetTheme(resolved, termIdx, daySeed, sceneVariant);
        }

        private static string GetThemeDisplayName(VisualTheme t)
        {
            switch (t)
            {
                case VisualTheme.DawnMist: return "拂晓·晨曦";
                case VisualTheme.MorningBreeze: return "上午·清风";
                case VisualTheme.AfternoonSun: return "午后·暖阳流金";
                case VisualTheme.SunsetGlow: return "黄昏·暮霞";
                case VisualTheme.StarryNight: return "夜晚·星河流星";
                case VisualTheme.MidnightAurora: return "深夜·极光";
                case VisualTheme.CloudyMist: return "百变·薄雾云澜";
                case VisualTheme.PrismShimmer: return "百变·虹彩琉璃";
                case VisualTheme.SakuraMoon: return "百变·月影花雨";
                case VisualTheme.EmberLantern: return "百变·暖灯流萤";
                case VisualTheme.SpringBlossom: return "春·落樱微风";
                case VisualTheme.SummerFireflies: return "夏·萤火清波";
                case VisualTheme.AutumnLeaves: return "秋·金叶霜华";
                case VisualTheme.RainRipples: return "雨·细雨涟漪";
                default: return "冬·冰晶星雪";
            }
        }

        private static bool IsRainCode(int c)
        {
            return c == 176 || c == 200 || c == 263 || c == 266 ||
                   (c >= 293 && c <= 314) || (c >= 353 && c <= 359) || (c >= 386 && c <= 389);
        }

        private static bool IsSnowCode(int c)
        {
            return c == 179 || c == 182 || c == 185 || c == 227 || c == 230 ||
                   (c >= 317 && c <= 338) || (c >= 362 && c <= 377) || c == 392 || c == 395;
        }

        private static bool IsDenseFogCode(int c)
        {
            return c == 248 || c == 260;
        }

        private bool IsAutoStartEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunRegPath, false))
                    return key != null && key.GetValue(AppName) != null;
            }
            catch { return false; }
        }

        private void ToggleAutoStart()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
                {
                    if (key == null) return;
                    if (IsAutoStartEnabled())
                    {
                        key.DeleteValue(AppName, false);
                        _autoStartItem.Checked = false;
                    }
                    else
                    {
                        string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                        key.SetValue(AppName, "\"" + exePath + "\"");
                        _autoStartItem.Checked = true;
                    }
                }
            }
            catch { }
        }

        private Icon CreateTrayIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);
                using (var bgBrush = new SolidBrush(System.Drawing.Color.FromArgb(230, 20, 24, 34)))
                {
                    g.FillEllipse(bgBrush, 2, 2, 28, 28);
                }
                using (var pen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(245, 235, 245, 255), 2f))
                {
                    float cx = 16, cy = 16, r = 9;
                    for (int i = 0; i < 6; i++)
                    {
                        double angle = i * Math.PI / 3.0;
                        float x2 = cx + (float)(Math.Cos(angle) * r);
                        float y2 = cy + (float)(Math.Sin(angle) * r);
                        g.DrawLine(pen, cx, cy, x2, y2);
                    }
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }
}
