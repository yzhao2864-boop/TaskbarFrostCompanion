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
    public partial class FrostOverlayWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOPMOST = 0x00000008;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WM_WINDOWPOSCHANGING = 0x0046;
        private const uint GW_HWNDPREV = 3;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_NOOWNERZORDER = 0x0200;
        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        private const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
        private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        private const uint EVENT_SYSTEM_CAPTURESTART = 0x0008;
        private const uint EVENT_SYSTEM_CAPTUREEND = 0x0009;
        private const uint EVENT_OBJECT_SHOW = 0x8002;
        private const uint EVENT_OBJECT_REORDER = 0x8004;
        private static readonly IntPtr HWND_TOP = new IntPtr(0);
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);

        private delegate void WinEventDelegate(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(
            uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
            WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X, Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPOS
        {
            public IntPtr hwnd;
            public IntPtr hwndInsertAfter;
            public int x, y, cx, cy;
            public uint flags;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        private struct Particle
        {
            public double X;
            public double Y;
            public double Vx;
            public double Vy;
            public double Size;
            public double Alpha;
            public double Phase;
            public double TwinkleSpeed;
            public double Angle;
            public double Spin;
            public bool HasHalo;
            public bool InBar;
            public int Variant;
        }

        private struct ShootingStar
        {
            public double X;
            public double Y;
            public double Vx;
            public double Vy;
            public double Life;
            public double MaxLife;
            public double Cooldown;
            public bool Active;
        }

        private struct RainRipple
        {
            public double X;
            public double Life;
            public double MaxLife;
            public double MaxRadius;
            public bool Active;
        }

        private enum PropKind
        {
            SnowMound,
            Puddle,
            LeafPile,
            PetalPile,
            GrassTuft
        }

        private enum WalkerState
        {
            Walking,
            PlaySnow,
            HopOver,
            SplashPuddle,
            KickPile,
            BrushGrass,
            LookUp,
            SitRest,
            WaveCursor,
            DriveVehicle,
            EdgeTumbleFall,
            EdgeHangClimb,
            PeekUp,
            ClimbUp,
            RollSnowball,
            ThrowSnowball,
            WarmHands,
            DanceTwirl,
            SleepyNap,
            DropIntoTaskbar,
            TaskbarFloorWalk,
            TaskbarIceSkate,
            ShimmyAlongRim,
            JumpUpToTop,
            Cartwheel,
            FlyBalloon,
            SipCocoa,
            SnowAngel,
            Handstand,
            TaskbarSleighZoom,
            TaskbarPeekBottom,
            SwingRope,
            ParachuteDrop
        }

        private struct GroundProp
        {
            public double X;
            public double Width;
            public double Height;
            public PropKind Kind;
            public int Variant;
            public int Seed;
            public double Cooldown;
            public double ShakeTimer;
            public double RipplePhase;
            public double SnowmanProgress;
        }

        private struct ThrownBall
        {
            public bool Active;
            public double X, Y, Vx, Vy, Radius;
        }

        private struct PropBurst
        {
            public double X, Y, Vx, Vy, Size, Life, MaxLife, Angle, Spin;
            public int Kind;
            public int Variant;
        }

        private struct Footprint
        {
            public double X, Life, MaxLife;
        }

        private static readonly System.Windows.Media.Color[] DailyMoodTints =
        {
            System.Windows.Media.Color.FromRgb(235, 245, 255),
            System.Windows.Media.Color.FromRgb(255, 232, 215),
            System.Windows.Media.Color.FromRgb(220, 255, 242),
            System.Windows.Media.Color.FromRgb(242, 226, 255),
            System.Windows.Media.Color.FromRgb(255, 244, 208),
            System.Windows.Media.Color.FromRgb(215, 238, 255),
            System.Windows.Media.Color.FromRgb(255, 224, 238)
        };

        private readonly List<Particle> _particles = new List<Particle>();
        private readonly List<GroundProp> _groundProps = new List<GroundProp>();
        private readonly List<PropBurst> _propBursts = new List<PropBurst>();
        private readonly List<Footprint> _footprints = new List<Footprint>();
        private ShootingStar[] _shootingStars = new ShootingStar[2];
        private RainRipple[] _rainRipples = new RainRipple[8];
        private double _walkerX = 240.0;
        private double _walkerJumpY = 0.0;
        private double _walkerDir = 1.0;
        private double _walkerPhase = 0.0;
        private WalkerState _walkerState = WalkerState.Walking;
        private double _walkerStateTime = 0.0;
        private double _walkerStateDuration = 0.0;
        private int _walkerTargetPropIdx = -1;
        private double _walkerIdleCooldown = 9.0;
        private double _walkerCursorCooldown = 0.0;
        private double _walkerFootprintTimer = 0.0;
        private bool _walkerActionFired = false;
        private double _walkerFallY = 0.0;
        private double _walkerTiltDeg = 0.0;
        private double _walkerDriveCooldown = 6.5;
        private double _walkerDriveTrailTimer = 0.0;
        private bool _walkerInVehicle = false;
        private ThrownBall _thrownBall;
        private double _snowballRadius = 0.0;
        private bool _walkerOnBottomFloor = false;
        private double _walkerFloorTimer = 0.0;
        private double _walkerVerticalOffset = 0.0;
        private double _walkerClimbStartOffset = 7.5;
        private double _walkerSpecialCooldown = 5.5;
        private double _ropeAnchorX = 0.0;
        private int _snowplowLivery = 0;
        private readonly Queue<WalkerState> _recentActions = new Queue<WalkerState>();
        private readonly Random _rng = new Random();
        private readonly DispatcherTimer _animTimer;
        private readonly DispatcherTimer _layoutTimer;
        private readonly FrostCanvas _canvas;

        private BitmapSource _staticFrostLayer;
        private double _dpiScaleX = 1.0;
        private double _dpiScaleY = 1.0;
        private int _taskbarHeightPx = 48;
        private int _skyHeightPx = 68;
        private int _widthPx = 1440;
        private int _heightPx = 116;
        private int _trayLeftPx = 0;
        private int _trayTopPx = 852;
        private IntPtr _myHwnd = IntPtr.Zero;
        private IntPtr _cachedTrayHwnd = IntPtr.Zero;
        private bool _allowZOrderDemote = false;
        private int _zOrderBurstFrames = 0;
        private int _animFrameCount = 0;
        private WinEventDelegate _winEventProc;
        private readonly List<IntPtr> _winEventHooks = new List<IntPtr>();
        private double _time = 0.0;
        private EffectIntensity _intensity = EffectIntensity.Standard;
        private VisualTheme _theme = VisualTheme.AfternoonSun;
        private int _solarTermIndex = 21;
        private int _daySeed = 2026338;

        public bool IsEffectEnabled { get; set; }
        public bool IsWalkerEnabled { get; set; }

        private class FrostCanvas : FrameworkElement
        {
            private readonly FrostOverlayWindow _owner;
            public FrostCanvas(FrostOverlayWindow owner)
            {
                _owner = owner;
                IsHitTestVisible = false;
            }
            protected override void OnRender(DrawingContext dc)
            {
                _owner.RenderFrame(dc, ActualWidth, ActualHeight);
            }
        }

        public FrostOverlayWindow()
        {
            IsEffectEnabled = true;
            IsWalkerEnabled = true;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            IsHitTestVisible = false;
            ResizeMode = ResizeMode.NoResize;

            _canvas = new FrostCanvas(this);
            Content = _canvas;

            SourceInitialized += OnSourceInitialized;

            _animTimer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(33)
            };
            _animTimer.Tick += OnAnimTick;

            _layoutTimer = new DispatcherTimer(DispatcherPriority.Normal)
            {
                Interval = TimeSpan.FromMilliseconds(100)
            };
            _layoutTimer.Tick += OnLayoutTick;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            _myHwnd = new WindowInteropHelper(this).Handle;
            int exStyle = GetWindowLong(_myHwnd, GWL_EXSTYLE);
            SetWindowLong(_myHwnd, GWL_EXSTYLE, exStyle | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);

            var hwndSource = HwndSource.FromHwnd(_myHwnd);
            if (hwndSource != null)
            {
                hwndSource.AddHook(WndProc);
            }

            _winEventProc = OnWinEvent;
            uint flags = WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS;
            uint[,] ranges = new uint[,]
            {
                { EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND },
                { EVENT_SYSTEM_CAPTURESTART, EVENT_SYSTEM_CAPTUREEND },
                { EVENT_OBJECT_SHOW, EVENT_OBJECT_REORDER }
            };
            for (int i = 0; i < ranges.GetLength(0); i++)
            {
                IntPtr hHook = SetWinEventHook(ranges[i, 0], ranges[i, 1], IntPtr.Zero, _winEventProc, 0, 0, flags);
                if (hHook != IntPtr.Zero)
                {
                    _winEventHooks.Add(hHook);
                }
            }

            var source = PresentationSource.FromVisual(this);
            if (source != null && source.CompositionTarget != null)
            {
                _dpiScaleX = source.CompositionTarget.TransformToDevice.M11;
                _dpiScaleY = source.CompositionTarget.TransformToDevice.M22;
            }
            _skyHeightPx = (int)Math.Round(68.0 * _dpiScaleY);

            UpdateBoundsToTaskbar(forceRebuild: true);
            InitParticles();
            InitSpecialEffects();
            SystemEvents.DisplaySettingsChanged += OnOverlayDisplayOrSessionChanged;
            SystemEvents.SessionSwitch += OnOverlaySessionSwitch;
            SystemEvents.PowerModeChanged += OnOverlayPowerModeChanged;
            _animTimer.Start();
            _layoutTimer.Start();
        }

        private void OnOverlayDisplayOrSessionChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                UpdateBoundsToTaskbar(forceRebuild: true);
            }));
        }

        private void OnOverlaySessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.ConsoleConnect)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    UpdateBoundsToTaskbar(forceRebuild: true);
                }));
            }
        }

        private void OnOverlayPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    UpdateBoundsToTaskbar(forceRebuild: true);
                }));
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            try { SystemEvents.DisplaySettingsChanged -= OnOverlayDisplayOrSessionChanged; } catch { }
            try { SystemEvents.SessionSwitch -= OnOverlaySessionSwitch; } catch { }
            try { SystemEvents.PowerModeChanged -= OnOverlayPowerModeChanged; } catch { }
            for (int i = 0; i < _winEventHooks.Count; i++)
            {
                if (_winEventHooks[i] != IntPtr.Zero)
                {
                    try { UnhookWinEvent(_winEventHooks[i]); } catch { }
                }
            }
            _winEventHooks.Clear();
            base.OnClosed(e);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_WINDOWPOSCHANGING && Visibility == Visibility.Visible && !_allowZOrderDemote)
            {
                WINDOWPOS wp = (WINDOWPOS)Marshal.PtrToStructure(lParam, typeof(WINDOWPOS));
                if ((wp.flags & SWP_NOZORDER) == 0 && wp.hwndInsertAfter != HWND_TOPMOST && wp.hwndInsertAfter != HWND_TOP)
                {
                    wp.hwndInsertAfter = HWND_TOPMOST;
                    Marshal.StructureToPtr(wp, lParam, true);
                }
            }
            return IntPtr.Zero;
        }

        private void OnWinEvent(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (!IsEffectEnabled || Visibility != Visibility.Visible || _myHwnd == IntPtr.Zero) return;
            if ((eventType == EVENT_OBJECT_SHOW || eventType == EVENT_OBJECT_REORDER) && idObject != 0) return;

            if (eventType == EVENT_SYSTEM_FOREGROUND ||
                eventType == EVENT_SYSTEM_CAPTURESTART ||
                eventType == EVENT_SYSTEM_CAPTUREEND ||
                hwnd == _cachedTrayHwnd ||
                hwnd == IntPtr.Zero)
            {
                _zOrderBurstFrames = 10;
                IntPtr tray = _cachedTrayHwnd != IntPtr.Zero ? _cachedTrayHwnd : FindWindow("Shell_TrayWnd", null);
                if (tray != IntPtr.Zero)
                {
                    EnsureAboveTaskbar(tray);
                }
            }
        }

        public void SetIntensity(EffectIntensity intensity)
        {
            _intensity = intensity;
            RebuildStaticLayer();
            InitParticles();
        }

        public void SetTheme(VisualTheme theme, int solarTermIndex, int daySeed)
        {
            if (_theme == theme && _solarTermIndex == solarTermIndex && _daySeed == daySeed && _staticFrostLayer != null)
                return;

            _theme = theme;
            _solarTermIndex = solarTermIndex;
            _daySeed = daySeed;
            RebuildStaticLayer();
            InitParticles();
            InitSpecialEffects();
        }

        private void OnLayoutTick(object sender, EventArgs e)
        {
            if (!IsEffectEnabled) return;
            UpdateBoundsToTaskbar(forceRebuild: false);
        }

        private void UpdateBoundsToTaskbar(bool forceRebuild)
        {
            IntPtr trayHwnd = FindWindow("Shell_TrayWnd", null);
            _cachedTrayHwnd = trayHwnd;
            if (trayHwnd == IntPtr.Zero || !IsWindowVisible(trayHwnd))
            {
                if (Visibility == Visibility.Visible) Visibility = Visibility.Hidden;
                return;
            }

            RECT trayRect;
            if (!GetWindowRect(trayHwnd, out trayRect)) return;

            RECT monRect = GetMonitorBounds(trayHwnd);

            if (trayRect.Top >= monRect.Bottom - 4)
            {
                if (Visibility == Visibility.Visible) Visibility = Visibility.Hidden;
                return;
            }

            IntPtr fg = GetForegroundWindow();
            if (IsTrueFullscreenApp(fg, trayHwnd, monRect))
            {
                if (Visibility == Visibility.Visible) Visibility = Visibility.Hidden;
                return;
            }

            if (Visibility != Visibility.Visible) Visibility = Visibility.Visible;

            int tbWidth = trayRect.Right - trayRect.Left;
            int tbHeight = Math.Max(24, trayRect.Bottom - trayRect.Top);
            int totalH = tbHeight + _skyHeightPx;
            _trayLeftPx = trayRect.Left;
            _trayTopPx = trayRect.Top;

            double logicalLeft = trayRect.Left / _dpiScaleX;
            double logicalTop = (trayRect.Top - _skyHeightPx) / _dpiScaleY;
            double logicalWidth = tbWidth / _dpiScaleX;
            double logicalHeight = totalH / _dpiScaleY;

            if (Math.Abs(Left - logicalLeft) > 0.5) Left = logicalLeft;
            if (Math.Abs(Top - logicalTop) > 0.5) Top = logicalTop;
            if (Math.Abs(Width - logicalWidth) > 0.5) Width = logicalWidth;
            if (Math.Abs(Height - logicalHeight) > 0.5) Height = logicalHeight;

            if (forceRebuild || _widthPx != tbWidth || _taskbarHeightPx != tbHeight)
            {
                _widthPx = tbWidth;
                _taskbarHeightPx = tbHeight;
                _heightPx = totalH;
                RebuildStaticLayer();
                InitParticles();
                InitSpecialEffects();
            }

            EnsureAboveTaskbar(trayHwnd);
        }

        private static RECT GetMonitorBounds(IntPtr refHwnd)
        {
            IntPtr hMon = MonitorFromWindow(refHwnd, MONITOR_DEFAULTTONEAREST);
            if (hMon != IntPtr.Zero)
            {
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (GetMonitorInfo(hMon, ref mi))
                {
                    return mi.rcMonitor;
                }
            }
            var scr = Screen.PrimaryScreen.Bounds;
            return new RECT { Left = scr.Left, Top = scr.Top, Right = scr.Right, Bottom = scr.Bottom };
        }

        private bool IsTrueFullscreenApp(IntPtr fg, IntPtr trayHwnd, RECT monRect)
        {
            if (fg == IntPtr.Zero || fg == trayHwnd || fg == _myHwnd) return false;

            var sb = new System.Text.StringBuilder(256);
            GetClassName(fg, sb, sb.Capacity);
            string cls = sb.ToString();

            if (cls == "Progman" || cls == "WorkerW" ||
                cls == "NotifyIconOverflowWindow" || cls == "TaskListThumbnailWnd" ||
                cls == "Windows.UI.Core.CoreWindow" || cls == "MultitaskingViewFrame" ||
                cls == "ControlCenterWindow" ||
                cls.StartsWith("Shell_", StringComparison.Ordinal) ||
                cls.StartsWith("XamlExplorerHostIslandWindow", StringComparison.Ordinal) ||
                cls.StartsWith("TopLevelWindowForOverflow", StringComparison.Ordinal))
            {
                return false;
            }

            int exStyle = GetWindowLong(fg, GWL_EXSTYLE);
            if ((exStyle & (WS_EX_TRANSPARENT | WS_EX_LAYERED)) == (WS_EX_TRANSPARENT | WS_EX_LAYERED))
            {
                return false;
            }

            sb.Length = 0;
            GetWindowText(fg, sb, sb.Capacity);
            string fgTitle = sb.ToString();
            if (fgTitle == "桌面口袋" || cls.IndexOf("桌面口袋", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            RECT rect;
            if (DwmGetWindowAttribute(fg, DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf(typeof(RECT))) != 0)
            {
                if (!GetWindowRect(fg, out rect)) return false;
            }

            return rect.Left <= monRect.Left && rect.Top <= monRect.Top &&
                   rect.Right >= monRect.Right && rect.Bottom >= monRect.Bottom;
        }

        private static bool IsAboveWindow(IntPtr myHwnd, IntPtr otherHwnd)
        {
            if ((GetWindowLong(myHwnd, GWL_EXSTYLE) & WS_EX_TOPMOST) == 0)
            {
                return false;
            }

            IntPtr cur = GetWindow(myHwnd, GW_HWNDPREV);
            int guard = 0;
            while (cur != IntPtr.Zero && guard < 4096)
            {
                if (cur == otherHwnd) return false;
                cur = GetWindow(cur, GW_HWNDPREV);
                guard++;
            }
            return true;
        }

        private void EnsureAboveTaskbar(IntPtr trayHwnd)
        {
            if (Visibility != Visibility.Visible || _myHwnd == IntPtr.Zero || trayHwnd == IntPtr.Zero) return;
            if (IsAboveWindow(_myHwnd, trayHwnd)) return;

            SetWindowPos(_myHwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            if (IsAboveWindow(_myHwnd, trayHwnd)) return;

            SetWindowPos(_myHwnd, HWND_TOP, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            if (IsAboveWindow(_myHwnd, trayHwnd)) return;

            _allowZOrderDemote = true;
            try
            {
                SetWindowPos(_myHwnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                SetWindowPos(_myHwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
            finally
            {
                _allowZOrderDemote = false;
            }
            if (IsAboveWindow(_myHwnd, trayHwnd)) return;

            if ((GetWindowLong(_myHwnd, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0)
            {
                SetWindowPos(trayHwnd, _myHwnd, 0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
            }
        }

        private void InitSpecialEffects()
        {
            for (int i = 0; i < _shootingStars.Length; i++)
            {
                _shootingStars[i] = new ShootingStar
                {
                    Active = false,
                    Cooldown = 1.5 + i * 3.8 + _rng.NextDouble() * 3.0
                };
            }
            for (int i = 0; i < _rainRipples.Length; i++)
            {
                _rainRipples[i] = new RainRipple { Active = false };
            }
            InitGroundProps();
        }

        private void InitParticles()
        {
            _particles.Clear();
            int baseCount = _intensity == EffectIntensity.Subtle ? 32 :
                            _intensity == EffectIntensity.Standard ? 54 : 84;

            double dailyCountFactor = 0.92 + ((_daySeed % 4) * 0.04);
            baseCount = (int)(baseCount * dailyCountFactor);

            if (_theme == VisualTheme.AutumnLeaves) baseCount = (int)(baseCount * 0.65);
            else if (_theme == VisualTheme.SpringBlossom) baseCount = (int)(baseCount * 0.78);
            else if (_theme == VisualTheme.SakuraMoon) baseCount = (int)(baseCount * 0.85);
            else if (_theme == VisualTheme.RainRipples) baseCount = (int)(baseCount * 1.15);
            else if (_theme == VisualTheme.MidnightAurora) baseCount = (int)(baseCount * 0.60);
            else if (_theme == VisualTheme.MorningBreeze) baseCount = (int)(baseCount * 0.80);
            else if (_theme == VisualTheme.CloudyMist) baseCount = (int)(baseCount * 0.48);
            else if (_theme == VisualTheme.EmberLantern) baseCount = (int)(baseCount * 0.75);
            else if (_theme == VisualTheme.PrismShimmer) baseCount = (int)(baseCount * 0.80);

            for (int i = 0; i < baseCount; i++)
            {
                _particles.Add(SpawnParticle(randomY: true));
            }
        }

        private Particle SpawnParticle(bool randomY)
        {
            double sx = _dpiScaleX;
            double sy = _dpiScaleY;
            double speedFactor = (0.95 + ((_daySeed % 4) * 0.06)) * 0.95;
            bool inBar = _rng.NextDouble() < 0.15;
            double barEdgeOffset = inBar ? (8.0 * sy) : 0.0;

            if (_theme == VisualTheme.RainRipples)
            {
                return new Particle
                {
                    X = _rng.NextDouble() * (_widthPx + 80 * sx),
                    Y = randomY ? _rng.NextDouble() * _skyHeightPx : -12 * sy,
                    Vx = -1.5 * sx * speedFactor,
                    Vy = (4.6 + _rng.NextDouble() * 3.0) * sy * speedFactor,
                    Size = 7.0 + _rng.NextDouble() * 7.0,
                    Alpha = 0.44 + _rng.NextDouble() * 0.38,
                    Phase = _rng.NextDouble() * Math.PI * 2.0,
                    TwinkleSpeed = 1.5,
                    HasHalo = false,
                    InBar = false,
                    Variant = _rng.Next(2)
                };
            }

            if (_theme == VisualTheme.CloudyMist)
            {
                return new Particle
                {
                    X = randomY ? _rng.NextDouble() * _widthPx : -40 * sx,
                    Y = _skyHeightPx * (0.20 + _rng.NextDouble() * 0.75) + (inBar ? 8 * sy : 0),
                    Vx = (0.24 + _rng.NextDouble() * 0.36) * sx * speedFactor,
                    Vy = -(0.02 + _rng.NextDouble() * 0.06) * sy,
                    Size = 8.0 + _rng.NextDouble() * 12.0,
                    Alpha = 0.16 + _rng.NextDouble() * 0.12,
                    Phase = _rng.NextDouble() * Math.PI * 2.0,
                    TwinkleSpeed = 0.6 + _rng.NextDouble() * 0.8,
                    HasHalo = true,
                    InBar = inBar,
                    Variant = _rng.Next(2)
                };
            }

            if (_theme == VisualTheme.EmberLantern)
            {
                return new Particle
                {
                    X = _rng.NextDouble() * _widthPx,
                    Y = randomY ? _rng.NextDouble() * (_skyHeightPx + barEdgeOffset) : (_skyHeightPx + barEdgeOffset - 2),
                    Vx = (_rng.NextDouble() - 0.5) * 0.34 * sx,
                    Vy = -(0.28 + _rng.NextDouble() * 0.48) * sy * speedFactor,
                    Size = 2.8 + _rng.NextDouble() * 2.4,
                    Alpha = 0.65 + _rng.NextDouble() * 0.32,
                    Phase = _rng.NextDouble() * Math.PI * 2.0,
                    TwinkleSpeed = 1.1 + _rng.NextDouble() * 1.5,
                    HasHalo = true,
                    InBar = inBar,
                    Variant = _rng.Next(3)
                };
            }

            if (_theme == VisualTheme.PrismShimmer)
            {
                return new Particle
                {
                    X = _rng.NextDouble() * _widthPx,
                    Y = randomY ? _rng.NextDouble() * (_skyHeightPx + barEdgeOffset) : (_skyHeightPx + barEdgeOffset - 2),
                    Vx = (_rng.NextDouble() - 0.5) * 0.35 * sx,
                    Vy = -(0.24 + _rng.NextDouble() * 0.45) * sy * speedFactor,
                    Size = 3.2 + _rng.NextDouble() * 2.8,
                    Alpha = 0.68 + _rng.NextDouble() * 0.30,
                    Phase = _rng.NextDouble() * Math.PI * 2.0,
                    TwinkleSpeed = 1.6 + _rng.NextDouble() * 2.0,
                    Angle = _rng.NextDouble() * Math.PI * 0.5,
                    Spin = (_rng.NextDouble() - 0.5) * 0.025,
                    HasHalo = true,
                    InBar = inBar,
                    Variant = _rng.Next(4)
                };
            }

            if (_theme == VisualTheme.SpringBlossom || _theme == VisualTheme.AutumnLeaves || _theme == VisualTheme.SakuraMoon)
            {
                bool isLeaf = _theme == VisualTheme.AutumnLeaves;
                bool isMoonStar = (_theme == VisualTheme.SakuraMoon && _rng.NextDouble() < 0.40);
                return new Particle
                {
                    X = _rng.NextDouble() * _widthPx,
                    Y = randomY ? _rng.NextDouble() * (_skyHeightPx + barEdgeOffset) : (isMoonStar ? (_skyHeightPx + barEdgeOffset - 2) : -8 * sy),
                    Vx = isMoonStar ? (_rng.NextDouble() - 0.5) * 0.22 * sx : (isLeaf ? 0.28 : 0.46 + _rng.NextDouble() * 0.34) * sx * speedFactor,
                    Vy = isMoonStar ? -(0.22 + _rng.NextDouble() * 0.30) * sy * speedFactor : (0.38 + _rng.NextDouble() * 0.46) * sy * speedFactor,
                    Size = isMoonStar ? (2.2 + _rng.NextDouble() * 1.8) : ((isLeaf ? 5.0 : 4.5) + _rng.NextDouble() * 3.2),
                    Alpha = 0.68 + _rng.NextDouble() * 0.30,
                    Phase = _rng.NextDouble() * Math.PI * 2.0,
                    TwinkleSpeed = 1.1 + _rng.NextDouble() * 1.6,
                    Angle = _rng.NextDouble() * Math.PI * 2.0,
                    Spin = (_rng.NextDouble() - 0.5) * 0.055,
                    HasHalo = isMoonStar,
                    InBar = inBar,
                    Variant = isMoonStar ? 99 : _rng.Next(3)
                };
            }

            if (_theme == VisualTheme.MorningBreeze)
            {
                return new Particle
                {
                    X = randomY ? _rng.NextDouble() * _widthPx : -10 * sx,
                    Y = _rng.NextDouble() * (_skyHeightPx + barEdgeOffset - 4),
                    Vx = (0.78 + _rng.NextDouble() * 0.85) * sx * speedFactor,
                    Vy = -(0.06 + _rng.NextDouble() * 0.14) * sy,
                    Size = 2.0 + _rng.NextDouble() * 2.0,
                    Alpha = 0.62 + _rng.NextDouble() * 0.34,
                    Phase = _rng.NextDouble() * Math.PI * 2.0,
                    TwinkleSpeed = 1.2 + _rng.NextDouble() * 1.5,
                    HasHalo = true,
                    InBar = inBar,
                    Variant = _rng.Next(2)
                };
            }

            if (_theme == VisualTheme.SummerFireflies || _theme == VisualTheme.AfternoonSun ||
                _theme == VisualTheme.DawnMist || _theme == VisualTheme.SunsetGlow)
            {
                double sz = 2.8 + _rng.NextDouble() * 2.2;
                return new Particle
                {
                    X = _rng.NextDouble() * _widthPx,
                    Y = randomY ? _rng.NextDouble() * (_skyHeightPx + barEdgeOffset) : (_skyHeightPx + barEdgeOffset - 2),
                    Vx = (_rng.NextDouble() - 0.5) * 0.42 * sx,
                    Vy = -(0.24 + _rng.NextDouble() * 0.44) * sy * speedFactor,
                    Size = sz,
                    Alpha = 0.65 + _rng.NextDouble() * 0.32,
                    Phase = _rng.NextDouble() * Math.PI * 2.0,
                    TwinkleSpeed = 1.2 + _rng.NextDouble() * 1.9,
                    HasHalo = true,
                    InBar = inBar,
                    Variant = _rng.Next(3)
                };
            }

            if (_theme == VisualTheme.WinterFrost)
            {
                double pick = _rng.NextDouble();
                if (pick < 0.24)
                {
                    return new Particle
                    {
                        X = _rng.NextDouble() * _widthPx,
                        Y = randomY ? _rng.NextDouble() * (_skyHeightPx + barEdgeOffset) : (_skyHeightPx + barEdgeOffset - 2),
                        Vx = (_rng.NextDouble() - 0.5) * 0.24 * sx,
                        Vy = -(0.12 + _rng.NextDouble() * 0.24) * sy * speedFactor,
                        Size = 2.4 + _rng.NextDouble() * 1.5,
                        Alpha = 0.72 + _rng.NextDouble() * 0.26,
                        Phase = _rng.NextDouble() * Math.PI * 2.0,
                        TwinkleSpeed = 1.3 + _rng.NextDouble() * 1.9,
                        Angle = _rng.NextDouble() * Math.PI * 0.5,
                        Spin = (_rng.NextDouble() - 0.5) * 0.012,
                        HasHalo = true,
                        InBar = inBar,
                        Variant = 98
                    };
                }
                else if (pick < 0.42)
                {
                    return new Particle
                    {
                        X = _rng.NextDouble() * _widthPx,
                        Y = randomY ? _rng.NextDouble() * (_skyHeightPx + barEdgeOffset) : (_skyHeightPx + barEdgeOffset - 2),
                        Vx = (_rng.NextDouble() - 0.5) * 0.24 * sx,
                        Vy = -(0.12 + _rng.NextDouble() * 0.24) * sy * speedFactor,
                        Size = 3.0 + _rng.NextDouble() * 1.8,
                        Alpha = 0.36 + _rng.NextDouble() * 0.22,
                        Phase = _rng.NextDouble() * Math.PI * 2.0,
                        TwinkleSpeed = 1.3 + _rng.NextDouble() * 1.9,
                        Angle = 0,
                        Spin = 0,
                        HasHalo = false,
                        InBar = inBar,
                        Variant = 96
                    };
                }
                else
                {
                    return new Particle
                    {
                        X = _rng.NextDouble() * _widthPx,
                        Y = randomY ? _rng.NextDouble() * (_skyHeightPx + barEdgeOffset) : (_skyHeightPx + barEdgeOffset - 2),
                        Vx = (_rng.NextDouble() - 0.5) * 0.24 * sx,
                        Vy = -(0.12 + _rng.NextDouble() * 0.24) * sy * speedFactor,
                        Size = 1.1 + _rng.NextDouble() * 1.2,
                        Alpha = 0.65 + _rng.NextDouble() * 0.32,
                        Phase = _rng.NextDouble() * Math.PI * 2.0,
                        TwinkleSpeed = 1.3 + _rng.NextDouble() * 1.9,
                        Angle = 0,
                        Spin = 0,
                        HasHalo = true,
                        InBar = inBar,
                        Variant = _rng.Next(3)
                    };
                }
            }

            // StarryNight, MidnightAurora
            bool isFourStar = _rng.NextDouble() < 0.30;
            double size = isFourStar ? (3.2 + _rng.NextDouble() * 2.4) : (1.8 + _rng.NextDouble() * 1.4);

            return new Particle
            {
                X = _rng.NextDouble() * _widthPx,
                Y = randomY ? _rng.NextDouble() * (_skyHeightPx + barEdgeOffset) : (_skyHeightPx + barEdgeOffset - 2),
                Vx = (_rng.NextDouble() - 0.5) * 0.24 * sx,
                Vy = -(0.24 + _rng.NextDouble() * 0.48) * sy * speedFactor,
                Size = size,
                Alpha = _theme == VisualTheme.MidnightAurora ? (0.58 + _rng.NextDouble() * 0.34) : (0.64 + _rng.NextDouble() * 0.34),
                Phase = _rng.NextDouble() * Math.PI * 2.0,
                TwinkleSpeed = 1.0 + _rng.NextDouble() * 2.0,
                Angle = _rng.NextDouble() * Math.PI * 0.5,
                Spin = (_rng.NextDouble() - 0.5) * 0.02,
                HasHalo = true,
                InBar = inBar,
                Variant = isFourStar ? 98 : _rng.Next(3)
            };
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            if (!IsEffectEnabled || Visibility != Visibility.Visible) return;
            _animFrameCount++;
            if (_zOrderBurstFrames > 0)
            {
                _zOrderBurstFrames--;
                if (_cachedTrayHwnd != IntPtr.Zero) EnsureAboveTaskbar(_cachedTrayHwnd);
            }
            else if (_animFrameCount % 3 == 0 && _cachedTrayHwnd != IntPtr.Zero)
            {
                EnsureAboveTaskbar(_cachedTrayHwnd);
            }
            _time += 0.033;
            _canvas.InvalidateVisual();
        }

        internal void RenderFrame(DrawingContext dc, double logicalW, double logicalH)
        {
            if (!IsEffectEnabled || logicalW <= 0 || logicalH <= 0) return;

            double mult = _intensity == EffectIntensity.Subtle ? 0.62 :
                          _intensity == EffectIntensity.Standard ? 1.00 : 1.30;

            if (_staticFrostLayer != null)
            {
                dc.DrawImage(_staticFrostLayer, new Rect(0, 0, logicalW, logicalH));
            }

            double skyLogical = _skyHeightPx / _dpiScaleY;
            DrawTaskbarDynamicSheen(dc, logicalW, logicalH, skyLogical, mult);

            if (_theme == VisualTheme.MidnightAurora || _theme == VisualTheme.PrismShimmer)
            {
                DrawFlowingRibbons(dc, logicalW, skyLogical, mult);
            }

            DrawWavyTopRim(dc, logicalW, skyLogical, mult);
            if (IsWalkerEnabled)
            {
                UpdateAndDrawGroundProps(dc, logicalW, skyLogical, mult);
                UpdateAndDrawWalker(dc, logicalW, logicalH, skyLogical, mult);
                UpdateAndDrawCritter(dc, logicalW, logicalH, skyLogical, mult);
                UpdateAndDrawPropBursts(dc, skyLogical, logicalH, mult);
            }
            UpdateAndDrawParticles(dc, logicalW, skyLogical, mult);

            if (_theme == VisualTheme.StarryNight || _theme == VisualTheme.SakuraMoon || _theme == VisualTheme.MidnightAurora)
            {
                UpdateAndDrawShootingStars(dc, logicalW, skyLogical, mult);
            }
            if (_theme == VisualTheme.RainRipples)
            {
                UpdateAndDrawRainRipples(dc, skyLogical, mult);
            }
        }
    }
}
