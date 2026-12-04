using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace TaskbarFrostEffect
{
    public partial class DesktopWallpaperWindow : Window
    {
        private const int GWL_STYLE = -16;
        private const int GWL_EXSTYLE = -20;

        private const int WS_CHILD = 0x40000000;
        private const int WS_POPUP = unchecked((int)0x80000000);
        private const int WS_CAPTION = 0x00C00000;
        private const int WS_THICKFRAME = 0x00040000;

        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_NOREDIRECTIONBITMAP = 0x00200000;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        private const uint LWA_ALPHA = 0x00000002;
        private const uint SMTO_NORMAL = 0x0000;

        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;

        private const uint GW_HWNDNEXT = 2;
        private const uint GW_HWNDPREV = 3;

        private const int SW_HIDE = 0;
        private const int SW_SHOWNA = 8;

        private const int SM_CXSCREEN = 0;
        private const int SM_CYSCREEN = 1;

        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        private const int DWMWA_CLOAKED = 14;

        private const uint SPI_SETDESKWALLPAPER = 0x0014;
        private const uint SPIF_UPDATEINIFILE = 0x01;

        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr FindWindowEx(IntPtr parentHandle, IntPtr childAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam,
            uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

        [DllImport("user32.dll")]
        private static extern IntPtr GetParent(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, string pvParam, uint fWinIni);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        private sealed class DesktopSceneHost : FrameworkElement
        {
            private readonly DesktopWallpaperWindow _owner;

            public DesktopSceneHost(DesktopWallpaperWindow owner)
            {
                _owner = owner;
                IsHitTestVisible = false;
            }

            protected override void OnRender(DrawingContext dc)
            {
                _owner.RenderScene(dc, ActualWidth, ActualHeight);
            }
        }

        private readonly DesktopSceneHost _host;
        private readonly DispatcherTimer _animTimer;
        private readonly DispatcherTimer _visTimer;
        private readonly Random _rng = new Random();
        private readonly uint _ownPid;

        private IntPtr _myHwnd = IntPtr.Zero;
        private IntPtr _attachedProgman = IntPtr.Zero;
        private IntPtr _shellDefView = IntPtr.Zero;
        private IntPtr _workerW = IntPtr.Zero;
        private bool _isRaisedDesktop = false;
        private bool _isAttached = false;
        private bool _isClosing = false;

        private double _dpiScaleX = 1.0;
        private double _dpiScaleY = 1.0;
        private int _physW = 1440;
        private int _physH = 900;
        private double _logicalW = 1440.0;
        private double _logicalH = 900.0;
        private double _taskbarMarginBottom = 48.0;

        private double _time = 0.0;
        private double _windForce = 0.0;
        private double _windTarget = 2.0;
        private double _windChangeTimer = 0.0;
        private readonly Stopwatch _frameClock = Stopwatch.StartNew();
        private EffectIntensity _intensity = EffectIntensity.Standard;
        private VisualTheme _theme = VisualTheme.AfternoonSun;
        private int _solarTermIndex = 21;
        private int _daySeed = 2026338;
        private DesktopSceneVariant _sceneVariant = DesktopSceneVariant.AlpineCabin;
        private double _dayProgress = 0.5;
        private int _lastQuarterHour = -1;
        private System.Windows.Media.Imaging.RenderTargetBitmap _prevBackdropCache;
        private double _transitionAlpha = 1.0;

        private DesktopSceneMode _sceneMode = DesktopSceneMode.WallpaperLayer;
        private DesktopBackdropStyle _backdropStyle = DesktopBackdropStyle.ScenicSeasonal;
        private bool _isEnabled = true;
        private bool _topGarlandEnabled = true;
        private bool _sideTreesEnabled = true;
        private bool _isDesktopCurrentlyVisible = true;
        private bool _isDesktopCoveredByApp = false;
        private bool _hasAnyOpenApp = false;

        public DesktopWallpaperWindow()
        {
            _ownPid = (uint)Process.GetCurrentProcess().Id;
            DateTime now = DateTime.Now;
            _dayProgress = now.TimeOfDay.TotalHours / 24.0;
            _lastQuarterHour = now.Hour * 4 + now.Minute / 15;

            Title = "TaskbarFrostDesktopScene";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = false;
            IsHitTestVisible = false;

            _host = new DesktopSceneHost(this);
            Content = _host;

            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;

            _animTimer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(20)
            };
            _animTimer.Tick += OnAnimTick;

            _visTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(320)
            };
            _visTimer.Tick += OnVisTick;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            _myHwnd = new WindowInteropHelper(this).Handle;
            UpdateMetrics();
            InitAtmosphereAndParticles();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _myHwnd = new WindowInteropHelper(this).Handle;
            UpdateMetrics();
            AttachToDesktop();
            EvaluateDesktopVisibility();

            _animTimer.Start();
            _visTimer.Start();
            _host.InvalidateVisual();
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (_isClosing) return;
            Dispatcher.BeginInvoke(new Action(delegate
            {
                UpdateMetrics();
                InvalidateBackdropCache();
                AttachToDesktop();
                EvaluateDesktopVisibility();
            }));
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (_isClosing) return;
            if (e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.ConsoleConnect)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _frameClock.Restart();
                    UpdateMetrics();
                    AttachToDesktop();
                    EvaluateDesktopVisibility();
                }));
            }
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (_isClosing) return;
            if (e.Mode == PowerModes.Resume)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _frameClock.Restart();
                    UpdateMetrics();
                    AttachToDesktop();
                    EvaluateDesktopVisibility();
                }));
            }
        }

        private void UpdateMetrics()
        {
            var source = PresentationSource.FromVisual(this);
            if (source != null && source.CompositionTarget != null)
            {
                _dpiScaleX = source.CompositionTarget.TransformToDevice.M11;
                _dpiScaleY = source.CompositionTarget.TransformToDevice.M22;
            }
            if (_dpiScaleX <= 0.01) _dpiScaleX = 1.0;
            if (_dpiScaleY <= 0.01) _dpiScaleY = 1.0;

            _physW = Math.Max(640, GetSystemMetrics(SM_CXSCREEN));
            _physH = Math.Max(480, GetSystemMetrics(SM_CYSCREEN));
            _logicalW = _physW / _dpiScaleX;
            _logicalH = _physH / _dpiScaleY;

            Left = 0.0;
            Top = 0.0;
            Width = _logicalW;
            Height = _logicalH;

            IntPtr tray = FindWindow("Shell_TrayWnd", null);
            if (tray != IntPtr.Zero)
            {
                RECT trayRect;
                if (GetWindowRect(tray, out trayRect))
                {
                    int hPx = trayRect.Bottom - trayRect.Top;
                    if (hPx > 16 && hPx < 220)
                    {
                        _taskbarMarginBottom = hPx / _dpiScaleY;
                    }
                }
            }
        }

        private bool AttachToDesktop()
        {
            if (_myHwnd == IntPtr.Zero || _isClosing) return false;

            IntPtr progman = FindWindow("Progman", null);
            if (progman == IntPtr.Zero) return false;

            int progEx = GetWindowLong(progman, GWL_EXSTYLE);
            _isRaisedDesktop = (progEx & WS_EX_NOREDIRECTIONBITMAP) != 0;

            IntPtr msgRes;
            SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(0x1), SMTO_NORMAL, 1000, out msgRes);

            if (_isRaisedDesktop)
            {
                _shellDefView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
                _workerW = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);

                int style = GetWindowLong(_myHwnd, GWL_STYLE);
                style = (style & ~(WS_POPUP | WS_CAPTION | WS_THICKFRAME)) | WS_CHILD;
                SetWindowLong(_myHwnd, GWL_STYLE, style);

                int exStyle = GetWindowLong(_myHwnd, GWL_EXSTYLE);
                exStyle |= WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT;
                SetWindowLong(_myHwnd, GWL_EXSTYLE, exStyle);

                if (GetParent(_myHwnd) != progman)
                {
                    SetParent(_myHwnd, progman);
                }

                IntPtr insertAfter = (_shellDefView != IntPtr.Zero) ? _shellDefView : HWND_BOTTOM;
                SetWindowPos(_myHwnd, insertAfter, 0, 0, _physW, _physH, SWP_NOACTIVATE | SWP_SHOWWINDOW);

                if (_workerW != IntPtr.Zero)
                {
                    SetWindowPos(_workerW, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                }

                _attachedProgman = progman;
                _isAttached = true;
                return true;
            }
            else
            {
                IntPtr defParent = IntPtr.Zero;
                IntPtr workerTarget = IntPtr.Zero;
                EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
                {
                    IntPtr def = FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if (def != IntPtr.Zero)
                    {
                        defParent = hWnd;
                        workerTarget = FindWindowEx(IntPtr.Zero, hWnd, "WorkerW", null);
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);

                _shellDefView = defParent;
                _workerW = workerTarget;

                int exStyle = GetWindowLong(_myHwnd, GWL_EXSTYLE);
                exStyle |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT;
                SetWindowLong(_myHwnd, GWL_EXSTYLE, exStyle);

                IntPtr parentTarget = (workerTarget != IntPtr.Zero) ? workerTarget : progman;
                if (GetParent(_myHwnd) != parentTarget)
                {
                    SetParent(_myHwnd, parentTarget);
                }
                SetWindowPos(_myHwnd, IntPtr.Zero, 0, 0, _physW, _physH, SWP_NOZORDER | SWP_NOACTIVATE | SWP_SHOWWINDOW);

                _attachedProgman = progman;
                _isAttached = true;
                return true;
            }
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            if (_isClosing || !_isDesktopCurrentlyVisible)
            {
                _frameClock.Restart();
                return;
            }
            double dt = _frameClock.Elapsed.TotalSeconds;
            _frameClock.Restart();
            if (dt < 0.005) dt = 0.005;
            if (dt > 0.05) dt = 0.05;

            _time += dt;
            _windChangeTimer -= dt;
            if (_windChangeTimer <= 0.0)
            {
                _windChangeTimer = 3.5 + _rng.NextDouble() * 4.5;
                _windTarget = (_rng.NextDouble() - 0.35) * 18.0;
            }
            _windForce += (_windTarget - _windForce) * Math.Min(1.0, dt * 1.4);

            if (_transitionAlpha < 1.0)
            {
                _transitionAlpha = Math.Min(1.0, _transitionAlpha + dt * 0.35);
                if (_transitionAlpha >= 1.0)
                {
                    _prevBackdropCache = null;
                }
            }
            UpdateSceneSimulation(dt);
            _host.InvalidateVisual();
        }

        private void OnVisTick(object sender, EventArgs e)
        {
            if (_isClosing) return;

            DateTime now = DateTime.Now;
            int qh = now.Hour * 4 + now.Minute / 15;
            if (qh != _lastQuarterHour)
            {
                _lastQuarterHour = qh;
                _dayProgress = now.TimeOfDay.TotalHours / 24.0;
                if (_backdropCache != null && _backdropStyle == DesktopBackdropStyle.ScenicSeasonal)
                {
                    _prevBackdropCache = _backdropCache;
                    _transitionAlpha = 0.0;
                }
                InvalidateBackdropCache();
            }

            IntPtr curProgman = FindWindow("Progman", null);
            if (curProgman != IntPtr.Zero &&
                (curProgman != _attachedProgman ||
                 (_isRaisedDesktop && GetParent(_myHwnd) != curProgman) ||
                 (_shellDefView != IntPtr.Zero && !IsWindow(_shellDefView))))
            {
                AttachToDesktop();
            }
            else if (_isAttached && _isRaisedDesktop && curProgman != IntPtr.Zero)
            {
                _shellDefView = FindWindowEx(curProgman, IntPtr.Zero, "SHELLDLL_DefView", null);
                _workerW = FindWindowEx(curProgman, IntPtr.Zero, "WorkerW", null);
                if (_isDesktopCurrentlyVisible && !IsCorrectProgmanZOrder(_myHwnd, _shellDefView, _workerW))
                {
                    IntPtr afterMe = (_shellDefView != IntPtr.Zero) ? _shellDefView : HWND_BOTTOM;
                    if (_workerW != IntPtr.Zero)
                    {
                        SetWindowPos(_workerW, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                    }
                    SetWindowPos(_myHwnd, afterMe, 0, 0, _physW, _physH, SWP_NOACTIVATE);
                }
            }

            EvaluateDesktopVisibility();
        }

        private static bool IsCorrectProgmanZOrder(IntPtr sceneHwnd, IntPtr defView, IntPtr workerW)
        {
            if (sceneHwnd == IntPtr.Zero) return false;
            if (defView != IntPtr.Zero)
            {
                bool seenDefBeforeScene = false;
                IntPtr prev = GetWindow(sceneHwnd, GW_HWNDPREV);
                int guard = 0;
                while (prev != IntPtr.Zero && guard < 128)
                {
                    if (prev == defView)
                    {
                        seenDefBeforeScene = true;
                        break;
                    }
                    prev = GetWindow(prev, GW_HWNDPREV);
                    guard++;
                }
                if (!seenDefBeforeScene) return false;
            }
            if (workerW != IntPtr.Zero)
            {
                bool seenWorkerAfterScene = false;
                IntPtr next = GetWindow(sceneHwnd, GW_HWNDNEXT);
                int guard = 0;
                while (next != IntPtr.Zero && guard < 128)
                {
                    if (next == workerW)
                    {
                        seenWorkerAfterScene = true;
                        break;
                    }
                    next = GetWindow(next, GW_HWNDNEXT);
                    guard++;
                }
                if (!seenWorkerAfterScene) return false;
            }
            return true;
        }

        private void EvaluateDesktopVisibility()
        {
            if (_myHwnd == IntPtr.Zero || _isClosing) return;

            bool covered = false;
            bool anyOpen = false;
            bool forceDesktopVisible = false;

            IntPtr fg = GetForegroundWindow();
            if (fg != IntPtr.Zero)
            {
                StringBuilder fgSb = new StringBuilder(128);
                GetClassName(fg, fgSb, 128);
                string fgCls = fgSb.ToString();
                if (fgCls == "Progman" || fgCls == "WorkerW")
                {
                    forceDesktopVisible = true;
                }
            }

            double screenArea = Math.Max(1.0, (double)_physW * _physH);
            StringBuilder sb = new StringBuilder(128);

            if (!forceDesktopVisible)
            {
                EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
                {
                    if (hWnd == _myHwnd) return true;
                    if (!IsWindowVisible(hWnd) || IsIconic(hWnd)) return true;

                    uint pid;
                    GetWindowThreadProcessId(hWnd, out pid);
                    if (pid == _ownPid) return true;

                    int exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);
                    if ((exStyle & WS_EX_TOOLWINDOW) != 0) return true;
                    if ((exStyle & WS_EX_TRANSPARENT) != 0 && (exStyle & WS_EX_LAYERED) != 0) return true;

                    int cloaked = 0;
                    if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0)
                    {
                        return true;
                    }

                    sb.Length = 0;
                    GetClassName(hWnd, sb, 128);
                    string cls = sb.ToString();
                    if (IsIgnoredShellClass(cls)) return true;

                    sb.Length = 0;
                    GetWindowText(hWnd, sb, 128);
                    string winTitle = sb.ToString();
                    if (winTitle == "桌面口袋" || cls.IndexOf("桌面口袋", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }

                    RECT r;
                    if (DwmGetWindowAttribute(hWnd, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(RECT))) != 0)
                    {
                        if (!GetWindowRect(hWnd, out r)) return true;
                    }

                    int rw = r.Right - r.Left;
                    int rh = r.Bottom - r.Top;
                    if (rw < 260 || rh < 140) return true;

                    int ix = Math.Max(0, Math.Min(_physW, r.Right) - Math.Max(0, r.Left));
                    int iy = Math.Max(0, Math.Min(_physH, r.Bottom) - Math.Max(0, r.Top));
                    double intersectArea = (double)ix * iy;
                    if (intersectArea <= 0.0) return true;

                    anyOpen = true;
                    if (intersectArea / screenArea >= 0.85)
                    {
                        covered = true;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);
            }

            _hasAnyOpenApp = anyOpen;
            _isDesktopCoveredByApp = covered;

            bool shouldShowWindow = _isEnabled && _sceneMode != DesktopSceneMode.TaskbarOnly;
            if (_sceneMode == DesktopSceneMode.StrictDesktopOnly && _hasAnyOpenApp)
            {
                shouldShowWindow = false;
            }

            bool shouldAnimate = shouldShowWindow && !_isDesktopCoveredByApp;
            if (!shouldShowWindow) shouldAnimate = false;

            if (shouldShowWindow)
            {
                if (!IsWindowVisible(_myHwnd))
                {
                    ShowWindow(_myHwnd, SW_SHOWNA);
                    if (_isRaisedDesktop && _shellDefView != IntPtr.Zero)
                    {
                        SetWindowPos(_myHwnd, _shellDefView, 0, 0, _physW, _physH, SWP_NOACTIVATE);
                    }
                    _host.InvalidateVisual();
                }
            }
            else
            {
                if (IsWindowVisible(_myHwnd))
                {
                    ShowWindow(_myHwnd, SW_HIDE);
                }
            }

            _isDesktopCurrentlyVisible = shouldAnimate;
            if (shouldAnimate)
            {
                if (!_animTimer.IsEnabled) _animTimer.Start();
            }
            else
            {
                if (_animTimer.IsEnabled) _animTimer.Stop();
            }
        }

        private static bool IsIgnoredShellClass(string cls)
        {
            if (string.IsNullOrEmpty(cls)) return true;
            return cls == "Progman" ||
                   cls == "WorkerW" ||
                   cls == "Shell_TrayWnd" ||
                   cls == "Shell_SecondaryTrayWnd" ||
                   cls == "Windows.UI.Core.CoreWindow" ||
                   cls == "EdgeUiInputTopWndClass" ||
                   cls == "NotifyIconOverflowWindow" ||
                   cls == "TaskListThumbnailWnd" ||
                   cls == "ForegroundStaging" ||
                   cls == "Shell_InputSwitchTopLevelWindow" ||
                   cls == "Shell_InputSwitchDismissOverlay" ||
                   cls == "MultitaskingViewFrame" ||
                   cls == "ControlCenterWindow" ||
                   cls == "Windows.UI.Input.InputSite.WindowClass" ||
                   cls.StartsWith("XamlExplorerHostIslandWindow", StringComparison.Ordinal) ||
                   cls.StartsWith("TopLevelWindowForOverflow", StringComparison.Ordinal);
        }

        public void SetTheme(VisualTheme theme, int solarTermIndex, int daySeed, DesktopSceneVariant sceneVariant)
        {
            if (_theme != theme || _solarTermIndex != solarTermIndex || _daySeed != daySeed || _sceneVariant != sceneVariant)
            {
                if (_backdropCache != null && _time >= 4.0)
                {
                    _prevBackdropCache = _backdropCache;
                    _transitionAlpha = 0.0;
                }
                else
                {
                    _prevBackdropCache = null;
                    _transitionAlpha = 1.0;
                }
                _theme = theme;
                _solarTermIndex = solarTermIndex;
                _daySeed = daySeed;
                _sceneVariant = sceneVariant;
                _dayProgress = DateTime.Now.TimeOfDay.TotalHours / 24.0;
                InvalidateBackdropCache();
                RebalanceParticlesForTheme();
                ResetSkyEventForTheme();
                _host.InvalidateVisual();
            }
        }

        public void SetIntensity(EffectIntensity intensity)
        {
            _intensity = intensity;
            RebalanceParticlesForTheme();
            _host.InvalidateVisual();
        }

        public void SetSceneMode(DesktopSceneMode mode)
        {
            _sceneMode = mode;
            EvaluateDesktopVisibility();
        }

        public void SetBackdropStyle(DesktopBackdropStyle style)
        {
            if (_backdropStyle != style)
            {
                _backdropStyle = style;
                InvalidateBackdropCache();
                _host.InvalidateVisual();
            }
        }

        public void SetEnabled(bool enabled)
        {
            _isEnabled = enabled;
            EvaluateDesktopVisibility();
        }

        public void SetTopGarlandEnabled(bool enabled)
        {
            _topGarlandEnabled = enabled;
            _host.InvalidateVisual();
        }

        public void SetSideTreesEnabled(bool enabled)
        {
            _sideTreesEnabled = enabled;
            _host.InvalidateVisual();
        }

        public void TriggerSkyEventNow()
        {
            SpawnSkyEvent(true);
            EvaluateDesktopVisibility();
            _host.InvalidateVisual();
        }

        public void DetachAndClose()
        {
            if (_isClosing) return;
            _isClosing = true;

            try { _animTimer.Stop(); } catch { }
            try { _visTimer.Stop(); } catch { }
            try { SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged; } catch { }
            try { SystemEvents.SessionSwitch -= OnSessionSwitch; } catch { }
            try { SystemEvents.PowerModeChanged -= OnPowerModeChanged; } catch { }

            if (_myHwnd != IntPtr.Zero)
            {
                try
                {
                    ShowWindow(_myHwnd, SW_HIDE);
                    SetParent(_myHwnd, IntPtr.Zero);
                }
                catch { }
            }

            if (!_isRaisedDesktop)
            {
                try { SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, null, SPIF_UPDATEINIFILE); } catch { }
            }

            try { Close(); } catch { }
        }

        private void RenderScene(DrawingContext dc, double w, double h)
        {
            if (w < 10.0 || h < 10.0) return;

            EnsureBackdropCache(w, h);
            if (_transitionAlpha < 1.0 && _prevBackdropCache != null && _backdropCache != null)
            {
                double easedAlpha = _transitionAlpha * _transitionAlpha * (3.0 - 2.0 * _transitionAlpha);
                dc.DrawImage(_prevBackdropCache, new Rect(0.0, 0.0, w, h));
                dc.PushOpacity(easedAlpha);
                dc.DrawImage(_backdropCache, new Rect(0.0, 0.0, w, h));
                dc.Pop();
            }
            else if (_backdropCache != null)
            {
                dc.DrawImage(_backdropCache, new Rect(0.0, 0.0, w, h));
            }

            DrawLiveAtmosphere(dc, w, h);
            if (_sideTreesEnabled)
            {
                UpdateAndDrawSideTrees(dc, w, h);
            }
            UpdateAndDrawSkyEvent(dc, w, h);
            UpdateAndDrawDepthParticles(dc, w, h);
            if (_topGarlandEnabled)
            {
                DrawTopGarland(dc, w, h);
            }
        }

        private static byte ClampByte(int val)
        {
            return (byte)(val < 0 ? 0 : (val > 255 ? 255 : val));
        }
    }
}
