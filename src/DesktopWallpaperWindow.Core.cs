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

        private const uint WM_PAINT = 0x000F;
        private const uint WM_ERASEBKGND = 0x0014;
        private const uint WM_MOUSEACTIVATE = 0x0021;
        private const uint WM_NCHITTEST = 0x0084;
        private const int HTTRANSPARENT = -1;
        private const int MA_NOACTIVATE = 3;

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

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowExW(
            uint exStyle, string lpClassName, string lpWindowName, uint style,
            int x, int y, int width, int height,
            IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

        [DllImport("user32.dll")]
        private static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool ValidateRect(IntPtr hWnd, IntPtr lpRect);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandleW(string lpModuleName);

        [DllImport("d3d11.dll")]
        private static extern int D3D11CreateDevice(
            IntPtr adapter, int driverType, IntPtr software, uint flags,
            IntPtr featureLevels, uint featureLevelsCount, uint sdkVersion,
            out IntPtr device, out int featureLevel, out IntPtr immediateContext);

        [DllImport("user32.dll")]
        private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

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

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern int GetDeviceCaps(IntPtr hdc, int nIndex);

        private const int LOGPIXELSX = 88;
        private const int LOGPIXELSY = 90;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SWAPDESC
        {
            public uint Width;
            public uint Height;
            public int Format;
            public int Stereo;
            public uint SampleCount;
            public uint SampleQuality;
            public uint BufferUsage;
            public uint BufferCount;
            public int Scaling;
            public int SwapEffect;
            public int AlphaMode;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TEX2DDESC
        {
            public uint Width;
            public uint Height;
            public uint MipLevels;
            public uint ArraySize;
            public int Format;
            public uint SampleCount;
            public uint SampleQuality;
            public int Usage;
            public uint BindFlags;
            public uint CPUAccessFlags;
            public uint MiscFlags;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSEXW
        {
            public uint cbSize;
            public uint style;
            public WndProcDelegate lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
            public IntPtr hIconSm;
        }

        private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        private static readonly WndProcDelegate _hostWndProc = HostWndProc;
        private static bool _hostClassRegistered = false;
        private static readonly Guid _iidTexture2D = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int QueryInterfaceFn(IntPtr self, ref Guid iid, out IntPtr obj);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int CreateTexture2DFn(IntPtr self, ref TEX2DDESC desc, IntPtr initialData, out IntPtr texture2D);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetAdapterFn(IntPtr self, out IntPtr adapter);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetParentFn(IntPtr self, ref Guid iid, out IntPtr parent);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int CreateSwapChainForHwndFn(
            IntPtr self, IntPtr device, IntPtr hwnd, ref SWAPDESC desc,
            IntPtr fullscreenDesc, IntPtr restrictToOutput, out IntPtr swapChain);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetBufferFn(IntPtr self, uint buffer, ref Guid iid, out IntPtr surface);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int PresentFn(IntPtr self, uint syncInterval, uint flags);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void CopyResourceFn(IntPtr self, IntPtr dstResource, IntPtr srcResource);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void UpdateSubresourceFn(
            IntPtr self, IntPtr dstResource, uint dstSubresource, IntPtr dstBox,
            IntPtr srcData, uint srcRowPitch, uint srcDepthPitch);

        private static Delegate ComSlot(IntPtr obj, int slot, Type delegateType)
        {
            IntPtr vtbl = Marshal.ReadIntPtr(obj);
            return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(vtbl, slot * IntPtr.Size), delegateType);
        }

        private static IntPtr HostWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case WM_ERASEBKGND:
                    return new IntPtr(1);
                case WM_PAINT:
                    ValidateRect(hWnd, IntPtr.Zero);
                    return IntPtr.Zero;
                case WM_NCHITTEST:
                    return new IntPtr(HTTRANSPARENT);
                case WM_MOUSEACTIVATE:
                    return new IntPtr(MA_NOACTIVATE);
                default:
                    return DefWindowProcW(hWnd, msg, wParam, lParam);
            }
        }

        private static void EnsureHostWindowClass()
        {
            if (_hostClassRegistered) return;
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf(typeof(WNDCLASSEXW)),
                style = 0,
                lpfnWndProc = _hostWndProc,
                cbClsExtra = 0,
                cbWndExtra = 0,
                hInstance = GetModuleHandleW(null),
                hIcon = IntPtr.Zero,
                hCursor = IntPtr.Zero,
                hbrBackground = IntPtr.Zero,
                lpszMenuName = null,
                lpszClassName = "TaskbarFrostD3DHost",
                hIconSm = IntPtr.Zero
            };
            RegisterClassExW(ref wc);
            _hostClassRegistered = true;
        }

        private readonly DrawingVisual _frameVisual = new DrawingVisual();
        private RenderTargetBitmap _frameRtb;
        private byte[] _framePixels;
        private GCHandle _pinnedPixels;
        private int _renderW = 0;
        private int _renderH = 0;

        private IntPtr _d3dDevice = IntPtr.Zero;
        private IntPtr _d3dContext = IntPtr.Zero;
        private IntPtr _dxgiSwapChain = IntPtr.Zero;
        private IntPtr _d3dUploadTex = IntPtr.Zero;
        private GetBufferFn _dxgiGetBuffer;
        private CopyResourceFn _d3dCopyResource;
        private UpdateSubresourceFn _d3dUpdateSubresource;
        private PresentFn _d3dPresent;
        private int _swapW = 0;
        private int _swapH = 0;
        private bool _isPresenting = false;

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
            AllowsTransparency = false;
            Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(14, 24, 46));
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = false;
            IsHitTestVisible = false;

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;

            _animTimer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(33)
            };
            _animTimer.Tick += OnAnimTick;

            _visTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(320)
            };
            _visTimer.Tick += OnVisTick;
        }

        public new void Show()
        {
            if (_isClosing) return;
            if (_myHwnd == IntPtr.Zero)
            {
                UpdateMetrics();
                EnsureHostWindowClass();
                uint exStyle = (uint)(WS_EX_NOREDIRECTIONBITMAP | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT);
                uint style = unchecked((uint)WS_POPUP);
                _myHwnd = CreateWindowExW(
                    exStyle, "TaskbarFrostD3DHost", "TaskbarFrostDesktopScene", style,
                    0, 0, _physW, _physH,
                    IntPtr.Zero, IntPtr.Zero, GetModuleHandleW(null), IntPtr.Zero);
                if (_myHwnd == IntPtr.Zero) return;

                InitAtmosphereAndParticles();
                AttachToDesktop();
                PresentFrame();
                EvaluateDesktopVisibility();

                _animTimer.Start();
                _visTimer.Start();
            }
            else
            {
                UpdateMetrics();
                AttachToDesktop();
                PresentFrame();
                EvaluateDesktopVisibility();
            }
        }

        private void EnsureRenderBuffer()
        {
            int targetW = Math.Max(320, Math.Min(_physW, Math.Min(1920, (int)Math.Round(_logicalW))));
            int rw = targetW;
            int rh = Math.Max(200, (int)Math.Round(rw * ((double)_physH / Math.Max(1, _physW))));
            if (_frameRtb != null && _renderW == rw && _renderH == rh && _pinnedPixels.IsAllocated)
            {
                return;
            }

            if (_pinnedPixels.IsAllocated)
            {
                _pinnedPixels.Free();
            }

            _renderW = rw;
            _renderH = rh;
            _framePixels = new byte[_renderW * _renderH * 4];
            _pinnedPixels = GCHandle.Alloc(_framePixels, GCHandleType.Pinned);

            double dpiX = _logicalW > 1.0 ? 96.0 * _renderW / _logicalW : 96.0;
            double dpiY = _logicalH > 1.0 ? 96.0 * _renderH / _logicalH : 96.0;
            _frameRtb = new RenderTargetBitmap(_renderW, _renderH, dpiX, dpiY, PixelFormats.Pbgra32);
        }

        private void ReleaseD3D()
        {
            _dxgiGetBuffer = null;
            _d3dCopyResource = null;
            _d3dUpdateSubresource = null;
            _d3dPresent = null;
            _swapW = 0;
            _swapH = 0;

            if (_d3dUploadTex != IntPtr.Zero) { try { Marshal.Release(_d3dUploadTex); } catch { } _d3dUploadTex = IntPtr.Zero; }
            if (_dxgiSwapChain != IntPtr.Zero) { try { Marshal.Release(_dxgiSwapChain); } catch { } _dxgiSwapChain = IntPtr.Zero; }
            if (_d3dContext != IntPtr.Zero) { try { Marshal.Release(_d3dContext); } catch { } _d3dContext = IntPtr.Zero; }
            if (_d3dDevice != IntPtr.Zero) { try { Marshal.Release(_d3dDevice); } catch { } _d3dDevice = IntPtr.Zero; }
        }

        private bool EnsureD3DSwapChain()
        {
            if (_myHwnd == IntPtr.Zero || _renderW <= 0 || _renderH <= 0) return false;
            if (_dxgiSwapChain != IntPtr.Zero && _d3dUploadTex != IntPtr.Zero && _swapW == _renderW && _swapH == _renderH)
            {
                return true;
            }

            ReleaseD3D();

            IntPtr dxgi = IntPtr.Zero, adap = IntPtr.Zero, fac = IntPtr.Zero;
            try
            {
                int level;
                int hr = D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out _d3dDevice, out level, out _d3dContext);
                if (hr < 0)
                {
                    hr = D3D11CreateDevice(IntPtr.Zero, 5, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out _d3dDevice, out level, out _d3dContext);
                }
                if (hr < 0 || _d3dDevice == IntPtr.Zero || _d3dContext == IntPtr.Zero)
                {
                    ReleaseD3D();
                    return false;
                }

                Guid iidDxgiDevice = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
                Guid iidFactory2 = new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0");

                hr = ((QueryInterfaceFn)ComSlot(_d3dDevice, 0, typeof(QueryInterfaceFn)))(_d3dDevice, ref iidDxgiDevice, out dxgi);
                if (hr < 0 || dxgi == IntPtr.Zero) { ReleaseD3D(); return false; }

                hr = ((GetAdapterFn)ComSlot(dxgi, 7, typeof(GetAdapterFn)))(dxgi, out adap);
                if (hr < 0 || adap == IntPtr.Zero) { ReleaseD3D(); return false; }

                hr = ((GetParentFn)ComSlot(adap, 6, typeof(GetParentFn)))(adap, ref iidFactory2, out fac);
                if (hr < 0 || fac == IntPtr.Zero) { ReleaseD3D(); return false; }

                var desc = new SWAPDESC
                {
                    Width = (uint)_renderW,
                    Height = (uint)_renderH,
                    Format = 87,
                    Stereo = 0,
                    SampleCount = 1,
                    SampleQuality = 0,
                    BufferUsage = 0x20,
                    BufferCount = 3,
                    Scaling = 0,
                    SwapEffect = 4,
                    AlphaMode = 0,
                    Flags = 0
                };

                var createSwap = (CreateSwapChainForHwndFn)ComSlot(fac, 15, typeof(CreateSwapChainForHwndFn));
                hr = createSwap(fac, _d3dDevice, _myHwnd, ref desc, IntPtr.Zero, IntPtr.Zero, out _dxgiSwapChain);
                if (hr < 0 || _dxgiSwapChain == IntPtr.Zero)
                {
                    desc.SwapEffect = 3;
                    hr = createSwap(fac, _d3dDevice, _myHwnd, ref desc, IntPtr.Zero, IntPtr.Zero, out _dxgiSwapChain);
                }
                if (hr < 0 || _dxgiSwapChain == IntPtr.Zero) { ReleaseD3D(); return false; }

                var texDesc = new TEX2DDESC
                {
                    Width = (uint)_renderW,
                    Height = (uint)_renderH,
                    MipLevels = 1,
                    ArraySize = 1,
                    Format = 87,
                    SampleCount = 1,
                    SampleQuality = 0,
                    Usage = 0,
                    BindFlags = 0x08,
                    CPUAccessFlags = 0,
                    MiscFlags = 0
                };
                hr = ((CreateTexture2DFn)ComSlot(_d3dDevice, 5, typeof(CreateTexture2DFn)))(
                    _d3dDevice, ref texDesc, IntPtr.Zero, out _d3dUploadTex);
                if (hr < 0 || _d3dUploadTex == IntPtr.Zero) { ReleaseD3D(); return false; }

                _dxgiGetBuffer = (GetBufferFn)ComSlot(_dxgiSwapChain, 9, typeof(GetBufferFn));
                _d3dCopyResource = (CopyResourceFn)ComSlot(_d3dContext, 47, typeof(CopyResourceFn));
                _d3dUpdateSubresource = (UpdateSubresourceFn)ComSlot(_d3dContext, 48, typeof(UpdateSubresourceFn));
                _d3dPresent = (PresentFn)ComSlot(_dxgiSwapChain, 8, typeof(PresentFn));
                _swapW = _renderW;
                _swapH = _renderH;
                return true;
            }
            catch
            {
                ReleaseD3D();
                return false;
            }
            finally
            {
                if (fac != IntPtr.Zero) { try { Marshal.Release(fac); } catch { } }
                if (adap != IntPtr.Zero) { try { Marshal.Release(adap); } catch { } }
                if (dxgi != IntPtr.Zero) { try { Marshal.Release(dxgi); } catch { } }
            }
        }

        private void PresentFrame()
        {
            if (_isClosing || _isPresenting || _myHwnd == IntPtr.Zero || _logicalW < 10.0 || _logicalH < 10.0) return;

            _isPresenting = true;
            try
            {
                EnsureRenderBuffer();
                if (_frameRtb == null || !EnsureD3DSwapChain()) return;

                using (DrawingContext dc = _frameVisual.RenderOpen())
                {
                    RenderScene(dc, _logicalW, _logicalH);
                }
                _frameRtb.Clear();
                _frameRtb.Render(_frameVisual);
                _frameRtb.CopyPixels(_framePixels, _renderW * 4, 0);

                _d3dUpdateSubresource(
                    _d3dContext, _d3dUploadTex, 0, IntPtr.Zero,
                    _pinnedPixels.AddrOfPinnedObject(), (uint)(_renderW * 4), 0);

                IntPtr backBuf = IntPtr.Zero;
                Guid iidTex = _iidTexture2D;
                int hrBuf = _dxgiGetBuffer(_dxgiSwapChain, 0, ref iidTex, out backBuf);
                if (hrBuf >= 0 && backBuf != IntPtr.Zero)
                {
                    try
                    {
                        _d3dCopyResource(_d3dContext, backBuf, _d3dUploadTex);
                    }
                    finally
                    {
                        Marshal.Release(backBuf);
                    }
                }

                int hr = _d3dPresent(_dxgiSwapChain, 1, 0);
                if (hr == unchecked((int)0x887A0005) || hr == unchecked((int)0x887A0007))
                {
                    ReleaseD3D();
                }
            }
            finally
            {
                _isPresenting = false;
            }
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
            IntPtr screenDc = GetDC(IntPtr.Zero);
            if (screenDc != IntPtr.Zero)
            {
                try
                {
                    int dpiX = GetDeviceCaps(screenDc, LOGPIXELSX);
                    int dpiY = GetDeviceCaps(screenDc, LOGPIXELSY);
                    _dpiScaleX = dpiX > 0 ? dpiX / 96.0 : 1.0;
                    _dpiScaleY = dpiY > 0 ? dpiY / 96.0 : 1.0;
                }
                finally
                {
                    ReleaseDC(IntPtr.Zero, screenDc);
                }
            }
            if (_dpiScaleX <= 0.01) _dpiScaleX = 1.0;
            if (_dpiScaleY <= 0.01) _dpiScaleY = 1.0;

            _physW = Math.Max(640, GetSystemMetrics(SM_CXSCREEN));
            _physH = Math.Max(480, GetSystemMetrics(SM_CYSCREEN));
            _logicalW = _physW / _dpiScaleX;
            _logicalH = _physH / _dpiScaleY;

            EnsureRenderBuffer();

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
            SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, SMTO_NORMAL, 1000, out msgRes);
            SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(0x1), SMTO_NORMAL, 1000, out msgRes);

            if (_isRaisedDesktop)
            {
                _shellDefView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
                _workerW = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);

                if (GetParent(_myHwnd) != progman)
                {
                    SetParent(_myHwnd, progman);
                }

                POINT origin = new POINT();
                ClientToScreen(progman, ref origin);

                IntPtr insertAfter = (_shellDefView != IntPtr.Zero) ? _shellDefView : HWND_BOTTOM;
                SetWindowPos(_myHwnd, insertAfter, -origin.X, -origin.Y, _physW, _physH, SWP_NOACTIVATE | SWP_SHOWWINDOW);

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

                IntPtr parentTarget = (workerTarget != IntPtr.Zero) ? workerTarget : progman;
                if (GetParent(_myHwnd) != parentTarget)
                {
                    SetParent(_myHwnd, parentTarget);
                }
                POINT origin = new POINT();
                ClientToScreen(parentTarget, ref origin);
                SetWindowPos(_myHwnd, IntPtr.Zero, -origin.X, -origin.Y, _physW, _physH, SWP_NOZORDER | SWP_NOACTIVATE | SWP_SHOWWINDOW);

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
            PresentFrame();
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
                    POINT origin = new POINT();
                    ClientToScreen(curProgman, ref origin);
                    SetWindowPos(_myHwnd, afterMe, -origin.X, -origin.Y, _physW, _physH, SWP_NOACTIVATE);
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
                        POINT origin = new POINT();
                        if (_attachedProgman != IntPtr.Zero) ClientToScreen(_attachedProgman, ref origin);
                        SetWindowPos(_myHwnd, _shellDefView, -origin.X, -origin.Y, _physW, _physH, SWP_NOACTIVATE);
                    }
                    PresentFrame();
                }
            }
            else
            {
                if (IsWindowVisible(_myHwnd))
                {
                    ShowWindow(_myHwnd, SW_HIDE);
                }
            }

            bool wasVisible = _isDesktopCurrentlyVisible;
            _isDesktopCurrentlyVisible = shouldAnimate;
            if (shouldAnimate)
            {
                if (!wasVisible)
                {
                    PresentFrame();
                }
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
                PresentFrame();
            }
        }

        public void SetIntensity(EffectIntensity intensity)
        {
            _intensity = intensity;
            RebalanceParticlesForTheme();
            PresentFrame();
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
                PresentFrame();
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
            PresentFrame();
        }

        public void SetSideTreesEnabled(bool enabled)
        {
            _sideTreesEnabled = enabled;
            PresentFrame();
        }

        public void TriggerSkyEventNow()
        {
            SpawnSkyEvent(true);
            EvaluateDesktopVisibility();
            PresentFrame();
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

            ReleaseD3D();

            if (!_isRaisedDesktop)
            {
                try { SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, null, SPIF_UPDATEINIFILE); } catch { }
            }

            if (_pinnedPixels.IsAllocated)
            {
                try { _pinnedPixels.Free(); } catch { }
            }

            if (_myHwnd != IntPtr.Zero)
            {
                try
                {
                    ShowWindow(_myHwnd, SW_HIDE);
                    SetParent(_myHwnd, IntPtr.Zero);
                    DestroyWindow(_myHwnd);
                }
                catch { }
                _myHwnd = IntPtr.Zero;
            }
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
