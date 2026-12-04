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
        private ToolStripMenuItem _walkerItem;
        private ToolStripMenuItem _desktopModeLayerItem;
        private ToolStripMenuItem _desktopModeStrictItem;
        private ToolStripMenuItem _desktopModeOffItem;
        private ToolStripMenuItem _backdropScenicItem;
        private ToolStripMenuItem _backdropOriginalItem;
        private ToolStripMenuItem _topGarlandItem;
        private ToolStripMenuItem _sideTreesItem;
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
        private int _lastCheckedSlot = -1;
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

            _toggleItem = new ToolStripMenuItem("启用特效 (Enabled)", null, (s, e) =>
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

            _walkerItem = new ToolStripMenuItem("任务栏散步小人与圣诞雪橇 (Walker & Sleigh)", null, (s, e) =>
            {
                bool next = !_window.IsWalkerEnabled;
                _window.IsWalkerEnabled = next;
                _walkerItem.Checked = next;
            })
            { Checked = true };
            menu.Items.Add(_walkerItem);

            var desktopMenu = new ToolStripMenuItem("全屏桌面壁纸与动画 (Desktop Scene)");
            _desktopModeLayerItem = new ToolStripMenuItem("桌面壁纸层（打开应用自动被盖住 · 推荐）", null, (s, e) => SetDesktopSceneMode(DesktopSceneMode.WallpaperLayer)) { Checked = true };
            _desktopModeStrictItem = new ToolStripMenuItem("仅纯桌面显示（打开任意窗口即隐藏壁纸）", null, (s, e) => SetDesktopSceneMode(DesktopSceneMode.StrictDesktopOnly));
            _desktopModeOffItem = new ToolStripMenuItem("仅任务栏模式（关闭全屏桌面）", null, (s, e) => SetDesktopSceneMode(DesktopSceneMode.TaskbarOnly));
            desktopMenu.DropDownItems.Add(_desktopModeLayerItem);
            desktopMenu.DropDownItems.Add(_desktopModeStrictItem);
            desktopMenu.DropDownItems.Add(_desktopModeOffItem);
            desktopMenu.DropDownItems.Add(new ToolStripSeparator());
            _backdropScenicItem = new ToolStripMenuItem("背景：动态节气全景壁纸 (Scenic)", null, (s, e) => SetDesktopBackdropStyle(DesktopBackdropStyle.ScenicSeasonal)) { Checked = true };
            _backdropOriginalItem = new ToolStripMenuItem("背景：保留原壁纸 + 叠加动态特效 (Original + FX)", null, (s, e) => SetDesktopBackdropStyle(DesktopBackdropStyle.OriginalWallpaperOverlay));
            desktopMenu.DropDownItems.Add(_backdropScenicItem);
            desktopMenu.DropDownItems.Add(_backdropOriginalItem);
            desktopMenu.DropDownItems.Add(new ToolStripSeparator());
            _topGarlandItem = new ToolStripMenuItem("顶部季节彩灯 / 挂饰 (Top Lights)", null, (s, e) =>
            {
                bool next = !_topGarlandItem.Checked;
                _topGarlandItem.Checked = next;
                if (_desktopWindow != null) _desktopWindow.SetTopGarlandEnabled(next);
            }) { Checked = true };
            _sideTreesItem = new ToolStripMenuItem("桌面双侧成长季节树 (Side Trees)", null, (s, e) =>
            {
                bool next = !_sideTreesItem.Checked;
                _sideTreesItem.Checked = next;
                if (_desktopWindow != null) _desktopWindow.SetSideTreesEnabled(next);
            }) { Checked = true };
            desktopMenu.DropDownItems.Add(_topGarlandItem);
            desktopMenu.DropDownItems.Add(_sideTreesItem);
            desktopMenu.DropDownItems.Add(new ToolStripMenuItem("立即召唤高空奇观 (Summon Sky Event)", null, (s, e) =>
            {
                if (_desktopWindow != null) _desktopWindow.TriggerSkyEventNow();
            }));
            menu.Items.Add(desktopMenu);

            var themeMenu = new ToolStripMenuItem("主题模式 (15种风格)");
            AddThemeModeItem(themeMenu, ThemeMode.SmartAuto, "智能：时间轮换 + 节气 + 天气 (Smart)");
            AddThemeModeItem(themeMenu, ThemeMode.SolarOnly, "仅按节气 / 季节 (Solar Term)");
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

            menu.Items.Add(new ToolStripMenuItem("换一个今日风格 (Next Style)", null, (s, e) => NextDailyStyle()));
            menu.Items.Add(new ToolStripMenuItem("随机预览全部15种 (Random Preview)", null, (s, e) => PreviewRandomTheme()));

            var intensityMenu = new ToolStripMenuItem("特效强度 (Intensity)");
            _subtleItem = new ToolStripMenuItem("轻柔 (Subtle)", null, (s, e) => SetIntensity(EffectIntensity.Subtle));
            _standardItem = new ToolStripMenuItem("精致 (Antigravity风)", null, (s, e) => SetIntensity(EffectIntensity.Standard)) { Checked = true };
            _richItem = new ToolStripMenuItem("浓郁 (Rich)", null, (s, e) => SetIntensity(EffectIntensity.Rich));
            intensityMenu.DropDownItems.AddRange(new ToolStripItem[] { _subtleItem, _standardItem, _richItem });
            menu.Items.Add(intensityMenu);

            menu.Items.Add(new ToolStripSeparator());

            _weatherOverrideItem = new ToolStripMenuItem("启用天气联动 (Weather Override)", null, (s, e) =>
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
            menu.Items.Add(new ToolStripMenuItem("立即刷新天气与主题 (Refresh)", null, (s, e) =>
            {
                ApplyResolvedTheme();
                if (_weatherOverrideEnabled) FetchWeatherAsync();
            }));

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

        private static VisualTheme GetDailyVariedTimeTheme(DateTime now, int slot, int rollOffset)
        {
            VisualTheme[] pool;
            switch (slot)
            {
                case 0:
                    pool = new[] { VisualTheme.DawnMist, VisualTheme.MorningBreeze, VisualTheme.CloudyMist, VisualTheme.SpringBlossom };
                    break;
                case 1:
                    pool = new[] { VisualTheme.MorningBreeze, VisualTheme.PrismShimmer, VisualTheme.WinterFrost, VisualTheme.SpringBlossom };
                    break;
                case 2:
                    pool = new[] { VisualTheme.AfternoonSun, VisualTheme.PrismShimmer, VisualTheme.AutumnLeaves, VisualTheme.CloudyMist, VisualTheme.MorningBreeze };
                    break;
                case 3:
                    pool = new[] { VisualTheme.SunsetGlow, VisualTheme.EmberLantern, VisualTheme.AutumnLeaves, VisualTheme.DawnMist };
                    break;
                case 4:
                    pool = new[] { VisualTheme.StarryNight, VisualTheme.SakuraMoon, VisualTheme.SummerFireflies, VisualTheme.EmberLantern, VisualTheme.WinterFrost };
                    break;
                default:
                    pool = new[] { VisualTheme.MidnightAurora, VisualTheme.StarryNight, VisualTheme.CloudyMist, VisualTheme.SakuraMoon };
                    break;
            }

            int idx = Math.Abs(now.Year * 37 + now.DayOfYear * 13 + slot * 7 + rollOffset) % pool.Length;
            return pool[idx];
        }

        private void ApplyResolvedTheme()
        {
            DateTime now = DateTime.Now;
            string slotName;
            int slot = GetTimeSlot(now, out slotName);

            if ((_lastCheckedDay != -1 && _lastCheckedDay != now.DayOfYear) ||
                (_lastCheckedSlot != -1 && _lastCheckedSlot != slot))
            {
                _dailyRollOffset = 0;
            }
            _lastCheckedDay = now.DayOfYear;
            _lastCheckedSlot = slot;

            int daySeed = now.Year * 1000 + now.DayOfYear + _dailyRollOffset * 17;
            int termIdx;
            string currentTerm = SolarTermHelper.GetCurrentSolarTerm(now, out termIdx);
            string nextTerm;
            int daysUntilNext;
            SolarTermHelper.GetNextSolarTerm(now, out nextTerm, out daysUntilNext);

            VisualTheme resolved;
            string reasonLabel;

            switch (_themeMode)
            {
                case ThemeMode.DawnMist: resolved = VisualTheme.DawnMist; reasonLabel = "手动预览"; break;
                case ThemeMode.MorningBreeze: resolved = VisualTheme.MorningBreeze; reasonLabel = "手动预览"; break;
                case ThemeMode.AfternoonSun: resolved = VisualTheme.AfternoonSun; reasonLabel = "手动预览"; break;
                case ThemeMode.SunsetGlow: resolved = VisualTheme.SunsetGlow; reasonLabel = "手动预览"; break;
                case ThemeMode.StarryNight: resolved = VisualTheme.StarryNight; reasonLabel = "手动预览"; break;
                case ThemeMode.MidnightAurora: resolved = VisualTheme.MidnightAurora; reasonLabel = "手动预览"; break;
                case ThemeMode.CloudyMist: resolved = VisualTheme.CloudyMist; reasonLabel = "手动预览"; break;
                case ThemeMode.PrismShimmer: resolved = VisualTheme.PrismShimmer; reasonLabel = "手动预览"; break;
                case ThemeMode.SakuraMoon: resolved = VisualTheme.SakuraMoon; reasonLabel = "手动预览"; break;
                case ThemeMode.EmberLantern: resolved = VisualTheme.EmberLantern; reasonLabel = "手动预览"; break;
                case ThemeMode.WinterFrost: resolved = VisualTheme.WinterFrost; reasonLabel = "手动预览"; break;
                case ThemeMode.SpringBlossom: resolved = VisualTheme.SpringBlossom; reasonLabel = "手动预览"; break;
                case ThemeMode.SummerFireflies: resolved = VisualTheme.SummerFireflies; reasonLabel = "手动预览"; break;
                case ThemeMode.AutumnLeaves: resolved = VisualTheme.AutumnLeaves; reasonLabel = "手动预览"; break;
                case ThemeMode.RainRipples: resolved = VisualTheme.RainRipples; reasonLabel = "手动预览"; break;
                case ThemeMode.SolarOnly:
                    resolved = SolarTermHelper.GetThemeForSolarTerm(termIdx);
                    reasonLabel = "节气季节";
                    break;
                case ThemeMode.SmartAuto:
                default:
                    string specialName;
                    int specialIdx;
                    string cityLabel = string.IsNullOrEmpty(_customCity) ? "天气" :
                        (_customCity.Equals("Wuhan", StringComparison.OrdinalIgnoreCase) ? "武汉天气" : _customCity);

                    if (SolarTermHelper.TryGetSpecialSolarTerm(now, out specialName, out specialIdx))
                    {
                        resolved = SolarTermHelper.GetThemeForSolarTerm(specialIdx);
                        reasonLabel = "节气限定·" + specialName;
                    }
                    else if (_weatherOverrideEnabled && _latestWeather != null && _latestWeather.IsValid && IsSnowCode(_latestWeather.Code))
                    {
                        resolved = VisualTheme.WinterFrost;
                        reasonLabel = cityLabel + "·降雪";
                    }
                    else if (_weatherOverrideEnabled && _latestWeather != null && _latestWeather.IsValid && IsRainCode(_latestWeather.Code))
                    {
                        resolved = VisualTheme.RainRipples;
                        reasonLabel = cityLabel + "·降雨";
                    }
                    else if (_weatherOverrideEnabled && _latestWeather != null && _latestWeather.IsValid && IsDenseFogCode(_latestWeather.Code))
                    {
                        resolved = VisualTheme.CloudyMist;
                        reasonLabel = cityLabel + "·大雾";
                    }
                    else
                    {
                        if (_dailyRollOffset > 0)
                        {
                            resolved = GetDailyVariedTimeTheme(now, slot, _dailyRollOffset);
                            reasonLabel = "手动轮换·" + slotName;
                        }
                        else
                        {
                            resolved = SolarTermHelper.GetThemeForSolarTerm(termIdx);
                            reasonLabel = "当季·" + currentTerm + "·" + slotName;
                        }
                    }
                    break;
            }

            string themeDisplay = GetThemeDisplayName(resolved);

            if (_statusItem != null)
            {
                _statusItem.Text = string.Format("当前：{0}（{1}）", themeDisplay, reasonLabel);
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
                string tip = "底部栏特效 · " + themeDisplay + " (" + reasonLabel + ")";
                _trayIcon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            }

            _window.SetTheme(resolved, termIdx, daySeed);
            if (_desktopWindow != null) _desktopWindow.SetTheme(resolved, termIdx, daySeed);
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