using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace TaskbarFrostEffect
{
    public partial class DesktopWallpaperWindow : Window
    {
        private struct BackdropPalette
        {
            public System.Windows.Media.Color SkyTop;
            public System.Windows.Media.Color SkyMid;
            public System.Windows.Media.Color SkyLow;
            public System.Windows.Media.Color Horizon;
            public System.Windows.Media.Color FarMountain;
            public System.Windows.Media.Color MidMountain;
            public System.Windows.Media.Color NearHill;
            public System.Windows.Media.Color TreeShadow;
            public System.Windows.Media.Color GroundTop;
            public System.Windows.Media.Color GroundLow;
            public System.Windows.Media.Color CelestialCore;
            public System.Windows.Media.Color CelestialHalo;
            public System.Windows.Media.Color AccentGlow;
            public System.Windows.Media.Color AuroraA;
            public System.Windows.Media.Color AuroraB;
            public bool IsNight;
            public bool HasAurora;
            public bool HasSnowGround;
            public bool HasMoon;
        }

        private struct BgStar
        {
            public double XNorm;
            public double YNorm;
            public double Size;
            public double Phase;
            public double Speed;
            public int ColorIdx;
            public bool IsBright;
        }

        private struct SmokePuff
        {
            public double X;
            public double Y;
            public double Vx;
            public double Vy;
            public double Radius;
            public double Life;
            public double MaxLife;
        }

        private struct DriftingCloud
        {
            public double X;
            public double YNorm;
            public double Width;
            public double Height;
            public double Speed;
            public byte Alpha;
        }

        private struct WaterRipple
        {
            public double X;
            public double Y;
            public double Radius;
            public double MaxRadius;
            public double Life;
            public double MaxLife;
        }

        private RenderTargetBitmap _backdropCache;
        private VisualTheme _cachedBackdropTheme = (VisualTheme)(-1);
        private DesktopBackdropStyle _cachedBackdropStyle = (DesktopBackdropStyle)(-1);
        private DesktopSceneVariant _cachedSceneVariant = (DesktopSceneVariant)(-1);
        private int _cachedQuarterHour = -1;
        private int _cachedPixelW = 0;
        private int _cachedPixelH = 0;

        private readonly List<BgStar> _bgStars = new List<BgStar>();
        private readonly List<SmokePuff> _smokePuffs = new List<SmokePuff>();
        private readonly List<DriftingCloud> _clouds = new List<DriftingCloud>();
        private readonly List<WaterRipple> _waterRipples = new List<WaterRipple>();

        private double _smokeSpawnTimer = 0.0;
        private double _rippleSpawnTimer = 0.0;
        private double _cabinXCache = 0.0;
        private double _cabinChimneyYCache = 0.0;
        private double _landmarkXCache = 0.0;
        private double _landmarkYCache = 0.0;
        private double _celXCache = 0.0;
        private double _celYCache = 0.0;
        private double _waterTopYCache = 0.0;
        private bool _hasCabinLandmark = false;
        private BitmapSource _originalWallpaperBmp;
        private string _originalWallpaperKey;

        private void InvalidateBackdropCache()
        {
            _backdropCache = null;
            _cachedBackdropTheme = (VisualTheme)(-1);
        }

        private void InitBackgroundMotion()
        {
            _bgStars.Clear();
            for (int i = 0; i < 84; i++)
            {
                bool bright = (i % 7 == 0);
                _bgStars.Add(new BgStar
                {
                    XNorm = 0.02 + _rng.NextDouble() * 0.96,
                    YNorm = 0.03 + _rng.NextDouble() * 0.56,
                    Size = bright ? (1.6 + _rng.NextDouble() * 1.1) : (0.7 + _rng.NextDouble() * 1.1),
                    Phase = _rng.NextDouble() * Math.PI * 2.0,
                    Speed = 0.55 + _rng.NextDouble() * 1.35,
                    ColorIdx = i % 4,
                    IsBright = bright
                });
            }

            _clouds.Clear();
            for (int i = 0; i < 6; i++)
            {
                _clouds.Add(new DriftingCloud
                {
                    X = _rng.NextDouble() * Math.Max(800.0, _logicalW),
                    YNorm = 0.09 + i * 0.062 + _rng.NextDouble() * 0.03,
                    Width = 180.0 + _rng.NextDouble() * 190.0,
                    Height = 36.0 + _rng.NextDouble() * 24.0,
                    Speed = 3.2 + _rng.NextDouble() * 5.2,
                    Alpha = (byte)(24 + _rng.Next(24))
                });
            }
            _smokePuffs.Clear();
            _waterRipples.Clear();
        }

        private static System.Windows.Media.Color LerpColor(System.Windows.Media.Color a, System.Windows.Media.Color b, double t)
        {
            if (t <= 0.0) return a;
            if (t >= 1.0) return b;
            return System.Windows.Media.Color.FromArgb(
                ClampByte((int)Math.Round(a.A + (b.A - a.A) * t)),
                ClampByte((int)Math.Round(a.R + (b.R - a.R) * t)),
                ClampByte((int)Math.Round(a.G + (b.G - a.G) * t)),
                ClampByte((int)Math.Round(a.B + (b.B - a.B) * t)));
        }

        private BackdropPalette GetTimeAdjustedPalette(VisualTheme theme, double dayProgress)
        {
            BackdropPalette p = GetBackdropPalette(theme);
            double hour = dayProgress * 24.0;

            bool adaptsByClock =
                theme == VisualTheme.WinterFrost ||
                theme == VisualTheme.RainRipples ||
                theme == VisualTheme.CloudyMist ||
                theme == VisualTheme.SpringBlossom ||
                theme == VisualTheme.AutumnLeaves;

            if (!adaptsByClock)
            {
                return p;
            }

            if (theme == VisualTheme.WinterFrost)
            {
                if (hour >= 7.0 && hour < 16.5)
                {
                    p.SkyTop = System.Windows.Media.Color.FromRgb(82, 134, 188);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(138, 182, 222);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(196, 224, 244);
                    p.Horizon = System.Windows.Media.Color.FromRgb(234, 244, 252);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(118, 152, 190);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(84, 118, 158);
                    p.NearHill = System.Windows.Media.Color.FromRgb(64, 96, 132);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(42, 68, 98);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(240, 248, 255);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(196, 218, 240);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(255, 250, 232);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(115, 255, 240, 200);
                    p.IsNight = false;
                    p.HasAurora = false;
                    p.HasMoon = false;
                }
                else if ((hour >= 5.5 && hour < 7.0) || (hour >= 16.5 && hour < 18.8))
                {
                    p.SkyTop = System.Windows.Media.Color.FromRgb(58, 72, 118);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(142, 116, 156);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(228, 168, 158);
                    p.Horizon = System.Windows.Media.Color.FromRgb(252, 214, 186);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(124, 116, 152);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(86, 82, 120);
                    p.NearHill = System.Windows.Media.Color.FromRgb(58, 62, 96);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(40, 44, 72);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(226, 224, 242);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(176, 184, 214);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(255, 234, 198);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(118, 255, 196, 156);
                    p.IsNight = false;
                    p.HasAurora = false;
                    p.HasMoon = false;
                }
            }
            else if (theme == VisualTheme.RainRipples)
            {
                if (hour >= 19.5 || hour < 5.5)
                {
                    p.SkyTop = System.Windows.Media.Color.FromRgb(14, 22, 42);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(24, 42, 70);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(38, 64, 96);
                    p.Horizon = System.Windows.Media.Color.FromRgb(64, 96, 128);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(26, 44, 68);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(18, 32, 52);
                    p.NearHill = System.Windows.Media.Color.FromRgb(12, 24, 40);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(8, 16, 28);
                    p.IsNight = true;
                    p.HasMoon = true;
                }
            }
            else if (theme == VisualTheme.CloudyMist)
            {
                if (hour >= 19.0 || hour < 5.5)
                {
                    p.SkyTop = System.Windows.Media.Color.FromRgb(22, 30, 48);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(38, 52, 76);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(62, 80, 108);
                    p.Horizon = System.Windows.Media.Color.FromRgb(94, 114, 140);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(40, 52, 72);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(28, 38, 54);
                    p.NearHill = System.Windows.Media.Color.FromRgb(18, 26, 40);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(12, 18, 28);
                    p.IsNight = true;
                    p.HasMoon = true;
                }
            }
            else if (theme == VisualTheme.SpringBlossom || theme == VisualTheme.AutumnLeaves)
            {
                if (hour >= 20.0 || hour < 5.2)
                {
                    p.SkyTop = LerpColor(p.SkyTop, System.Windows.Media.Color.FromRgb(18, 24, 52), 0.72);
                    p.SkyMid = LerpColor(p.SkyMid, System.Windows.Media.Color.FromRgb(34, 42, 78), 0.70);
                    p.SkyLow = LerpColor(p.SkyLow, System.Windows.Media.Color.FromRgb(64, 72, 112), 0.65);
                    p.Horizon = LerpColor(p.Horizon, System.Windows.Media.Color.FromRgb(110, 108, 146), 0.62);
                    p.FarMountain = LerpColor(p.FarMountain, System.Windows.Media.Color.FromRgb(36, 42, 72), 0.65);
                    p.MidMountain = LerpColor(p.MidMountain, System.Windows.Media.Color.FromRgb(24, 30, 54), 0.65);
                    p.NearHill = LerpColor(p.NearHill, System.Windows.Media.Color.FromRgb(18, 24, 42), 0.65);
                    p.TreeShadow = LerpColor(p.TreeShadow, System.Windows.Media.Color.FromRgb(12, 16, 30), 0.65);
                    p.GroundTop = LerpColor(p.GroundTop, System.Windows.Media.Color.FromRgb(66, 74, 98), 0.45);
                    p.GroundLow = LerpColor(p.GroundLow, System.Windows.Media.Color.FromRgb(44, 52, 74), 0.45);
                    p.IsNight = true;
                    p.HasMoon = true;
                }
            }

            return p;
        }

        private BackdropPalette GetBackdropPalette(VisualTheme theme)
        {
            var p = new BackdropPalette();
            switch (theme)
            {
                case VisualTheme.MidnightAurora:
                    p.SkyTop = System.Windows.Media.Color.FromRgb(8, 16, 36);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(14, 34, 62);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(22, 58, 86);
                    p.Horizon = System.Windows.Media.Color.FromRgb(38, 84, 108);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(20, 44, 70);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(15, 32, 54);
                    p.NearHill = System.Windows.Media.Color.FromRgb(16, 28, 46);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(10, 22, 36);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(196, 224, 245);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(146, 182, 214);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(236, 248, 255);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(90, 145, 242, 214);
                    p.AccentGlow = System.Windows.Media.Color.FromRgb(120, 245, 198);
                    p.AuroraA = System.Windows.Media.Color.FromArgb(90, 76, 240, 185);
                    p.AuroraB = System.Windows.Media.Color.FromArgb(76, 130, 128, 248);
                    p.IsNight = true; p.HasAurora = true; p.HasSnowGround = true; p.HasMoon = true;
                    break;

                case VisualTheme.StarryNight:
                    p.SkyTop = System.Windows.Media.Color.FromRgb(10, 15, 36);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(20, 28, 62);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(34, 48, 88);
                    p.Horizon = System.Windows.Media.Color.FromRgb(54, 72, 114);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(26, 36, 68);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(18, 25, 50);
                    p.NearHill = System.Windows.Media.Color.FromRgb(14, 20, 40);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(9, 14, 30);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(178, 198, 228);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(132, 156, 194);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(255, 246, 214);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(95, 185, 212, 255);
                    p.AccentGlow = System.Windows.Media.Color.FromRgb(255, 216, 138);
                    p.AuroraA = System.Windows.Media.Color.FromArgb(56, 118, 168, 255);
                    p.AuroraB = System.Windows.Media.Color.FromArgb(50, 178, 132, 248);
                    p.IsNight = true; p.HasAurora = true; p.HasSnowGround = true; p.HasMoon = true;
                    break;

                case VisualTheme.DawnMist:
                    p.SkyTop = System.Windows.Media.Color.FromRgb(46, 56, 98);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(118, 96, 136);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(224, 156, 144);
                    p.Horizon = System.Windows.Media.Color.FromRgb(252, 208, 172);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(126, 108, 138);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(88, 76, 108);
                    p.NearHill = System.Windows.Media.Color.FromRgb(56, 54, 78);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(42, 42, 62);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(186, 172, 182);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(138, 128, 148);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(255, 232, 192);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(110, 255, 190, 145);
                    p.AccentGlow = System.Windows.Media.Color.FromRgb(255, 206, 150);
                    p.IsNight = false; p.HasAurora = false; p.HasSnowGround = false; p.HasMoon = false;
                    break;

                case VisualTheme.MorningBreeze:
                    p.SkyTop = System.Windows.Media.Color.FromRgb(48, 122, 194);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(94, 166, 224);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(158, 212, 242);
                    p.Horizon = System.Windows.Media.Color.FromRgb(218, 242, 248);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(108, 154, 194);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(74, 124, 154);
                    p.NearHill = System.Windows.Media.Color.FromRgb(56, 114, 104);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(38, 88, 78);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(128, 184, 144);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(92, 148, 112);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(255, 250, 220);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(105, 255, 242, 185);
                    p.AccentGlow = System.Windows.Media.Color.FromRgb(255, 236, 168);
                    p.IsNight = false; p.HasAurora = false; p.HasSnowGround = false; p.HasMoon = false;
                    break;

                case VisualTheme.AfternoonSun:
                    p.SkyTop = System.Windows.Media.Color.FromRgb(44, 106, 178);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(88, 154, 212);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(156, 206, 234);
                    p.Horizon = System.Windows.Media.Color.FromRgb(236, 232, 208);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(104, 146, 186);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(72, 116, 148);
                    p.NearHill = System.Windows.Media.Color.FromRgb(64, 108, 92);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(44, 82, 68);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(144, 178, 124);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(106, 140, 92);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(255, 246, 204);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(115, 255, 228, 152);
                    p.AccentGlow = System.Windows.Media.Color.FromRgb(255, 224, 142);
                    p.IsNight = false; p.HasAurora = false; p.HasSnowGround = false; p.HasMoon = false;
                    break;

                case VisualTheme.SunsetGlow:
                    p.SkyTop = System.Windows.Media.Color.FromRgb(42, 34, 78);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(136, 62, 102);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(226, 114, 84);
                    p.Horizon = System.Windows.Media.Color.FromRgb(252, 194, 118);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(126, 68, 96);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(82, 46, 74);
                    p.NearHill = System.Windows.Media.Color.FromRgb(48, 30, 52);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(32, 20, 38);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(118, 72, 76);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(74, 46, 56);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(255, 226, 156);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(128, 255, 166, 94);
                    p.AccentGlow = System.Windows.Media.Color.FromRgb(255, 196, 114);
                    p.IsNight = false; p.HasAurora = false; p.HasSnowGround = false; p.HasMoon = false;
                    break;

                case VisualTheme.CloudyMist:
                    p.SkyTop = System.Windows.Media.Color.FromRgb(64, 82, 106);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(104, 124, 148);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(148, 168, 188);
                    p.Horizon = System.Windows.Media.Color.FromRgb(196, 212, 226);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(102, 122, 146);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(74, 92, 116);
                    p.NearHill = System.Windows.Media.Color.FromRgb(52, 68, 88);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(38, 52, 68);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(148, 168, 184);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(112, 132, 150);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(236, 244, 252);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(80, 214, 230, 246);
                    p.AccentGlow = System.Windows.Media.Color.FromRgb(210, 230, 248);
                    p.IsNight = false; p.HasAurora = false; p.HasSnowGround = false; p.HasMoon = false;
                    break;

                case VisualTheme.PrismShimmer:
                    p.SkyTop = System.Windows.Media.Color.FromRgb(24, 22, 64);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(56, 48, 116);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(96, 86, 164);
                    p.Horizon = System.Windows.Media.Color.FromRgb(166, 148, 216);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(68, 62, 126);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(44, 42, 92);
                    p.NearHill = System.Windows.Media.Color.FromRgb(30, 30, 66);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(20, 22, 48);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(198, 206, 244);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(152, 164, 216);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(246, 240, 255);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(100, 186, 228, 255);
                    p.AccentGlow = System.Windows.Media.Color.FromRgb(190, 232, 255);
                    p.AuroraA = System.Windows.Media.Color.FromArgb(72, 130, 226, 255);
                    p.AuroraB = System.Windows.Media.Color.FromArgb(74, 240, 152, 226);
                    p.IsNight = true; p.HasAurora = true; p.HasSnowGround = true; p.HasMoon = true;
                    break;

                case VisualTheme.SakuraMoon:
                    p.SkyTop = System.Windows.Media.Color.FromRgb(28, 22, 54);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(62, 44, 92);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(118, 76, 124);
                    p.Horizon = System.Windows.Media.Color.FromRgb(198, 146, 174);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(76, 54, 98);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(52, 36, 72);
                    p.NearHill = System.Windows.Media.Color.FromRgb(34, 24, 52);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(26, 16, 38);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(186, 142, 168);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(138, 96, 126);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(255, 242, 236);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(110, 255, 198, 220);
                    p.AccentGlow = System.Windows.Media.Color.FromRgb(255, 198, 218);
                    p.IsNight = true; p.HasAurora = false; p.HasSnowGround = false; p.HasMoon = true;
                    break;

                case VisualTheme.EmberLantern:
                    p.SkyTop = System.Windows.Media.Color.FromRgb(26, 18, 34);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(68, 36, 52);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(132, 64, 56);
                    p.Horizon = System.Windows.Media.Color.FromRgb(218, 132, 82);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(74, 42, 52);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(48, 28, 38);
                    p.NearHill = System.Windows.Media.Color.FromRgb(32, 18, 28);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(22, 12, 20);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(132, 76, 62);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(86, 48, 44);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(255, 222, 166);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(100, 255, 162, 92);
                    p.AccentGlow = System.Windows.Media.Color.FromRgb(255, 188, 108);
                    p.IsNight = true; p.HasAurora = false; p.HasSnowGround = false; p.HasMoon = true;
                    break;

                case VisualTheme.SpringBlossom:
                    p.SkyTop = System.Windows.Media.Color.FromRgb(74, 140, 208);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(132, 186, 232);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(216, 224, 240);
                    p.Horizon = System.Windows.Media.Color.FromRgb(250, 226, 234);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(126, 158, 198);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(94, 134, 154);
                    p.NearHill = System.Windows.Media.Color.FromRgb(76, 128, 98);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(56, 98, 74);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(152, 202, 146);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(116, 168, 114);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(255, 248, 224);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(110, 255, 220, 212);
                    p.AccentGlow = System.Windows.Media.Color.FromRgb(255, 198, 218);
                    p.IsNight = false; p.HasAurora = false; p.HasSnowGround = false; p.HasMoon = false;
                    break;

                case VisualTheme.SummerFireflies:
                    p.SkyTop = System.Windows.Media.Color.FromRgb(12, 30, 56);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(22, 58, 84);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(38, 92, 106);
                    p.Horizon = System.Windows.Media.Color.FromRgb(72, 132, 126);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(26, 66, 80);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(18, 50, 62);
                    p.NearHill = System.Windows.Media.Color.FromRgb(14, 38, 46);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(10, 28, 34);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(52, 98, 78);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(32, 68, 56);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(244, 252, 226);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(95, 168, 242, 186);
                    p.AccentGlow = System.Windows.Media.Color.FromRgb(192, 255, 152);
                    p.IsNight = true; p.HasAurora = false; p.HasSnowGround = false; p.HasMoon = true;
                    break;

                case VisualTheme.AutumnLeaves:
                    p.SkyTop = System.Windows.Media.Color.FromRgb(56, 76, 122);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(146, 114, 122);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(224, 152, 98);
                    p.Horizon = System.Windows.Media.Color.FromRgb(252, 212, 146);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(124, 96, 106);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(92, 64, 70);
                    p.NearHill = System.Windows.Media.Color.FromRgb(64, 44, 42);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(46, 30, 28);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(184, 122, 72);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(136, 84, 48);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(255, 232, 178);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(115, 255, 192, 114);
                    p.AccentGlow = System.Windows.Media.Color.FromRgb(255, 194, 96);
                    p.IsNight = false; p.HasAurora = false; p.HasSnowGround = false; p.HasMoon = false;
                    break;

                case VisualTheme.RainRipples:
                    p.SkyTop = System.Windows.Media.Color.FromRgb(30, 48, 74);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(52, 80, 112);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(84, 118, 148);
                    p.Horizon = System.Windows.Media.Color.FromRgb(132, 166, 192);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(54, 78, 106);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(38, 58, 82);
                    p.NearHill = System.Windows.Media.Color.FromRgb(26, 44, 62);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(18, 32, 46);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(76, 108, 134);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(50, 76, 100);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(218, 234, 248);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(70, 162, 206, 242);
                    p.AccentGlow = System.Windows.Media.Color.FromRgb(148, 210, 255);
                    p.IsNight = false; p.HasAurora = false; p.HasSnowGround = false; p.HasMoon = false;
                    break;

                case VisualTheme.WinterFrost:
                default:
                    p.SkyTop = System.Windows.Media.Color.FromRgb(14, 26, 54);
                    p.SkyMid = System.Windows.Media.Color.FromRgb(28, 52, 92);
                    p.SkyLow = System.Windows.Media.Color.FromRgb(54, 88, 134);
                    p.Horizon = System.Windows.Media.Color.FromRgb(118, 156, 196);
                    p.FarMountain = System.Windows.Media.Color.FromRgb(42, 68, 108);
                    p.MidMountain = System.Windows.Media.Color.FromRgb(28, 48, 82);
                    p.NearHill = System.Windows.Media.Color.FromRgb(22, 38, 66);
                    p.TreeShadow = System.Windows.Media.Color.FromRgb(15, 28, 52);
                    p.GroundTop = System.Windows.Media.Color.FromRgb(216, 232, 248);
                    p.GroundLow = System.Windows.Media.Color.FromRgb(166, 194, 224);
                    p.CelestialCore = System.Windows.Media.Color.FromRgb(248, 252, 255);
                    p.CelestialHalo = System.Windows.Media.Color.FromArgb(100, 178, 218, 255);
                    p.AccentGlow = System.Windows.Media.Color.FromRgb(255, 224, 152);
                    p.AuroraA = System.Windows.Media.Color.FromArgb(62, 112, 218, 224);
                    p.AuroraB = System.Windows.Media.Color.FromArgb(52, 146, 162, 248);
                    p.IsNight = true; p.HasAurora = true; p.HasSnowGround = true; p.HasMoon = true;
                    break;
            }
            return p;
        }

        private void EnsureBackdropCache(double w, double h)
        {
            int pw = (_renderW > 0) ? _renderW : Math.Max(1, (int)Math.Round(w * _dpiScaleX));
            int ph = (_renderH > 0) ? _renderH : Math.Max(1, (int)Math.Round(h * _dpiScaleY));
            double cacheDpiX = w > 1.0 ? 96.0 * pw / w : 96.0;
            double cacheDpiY = h > 1.0 ? 96.0 * ph / h : 96.0;

            if (_backdropCache != null &&
                _cachedBackdropTheme == _theme &&
                _cachedBackdropStyle == _backdropStyle &&
                _cachedSceneVariant == _sceneVariant &&
                _cachedQuarterHour == _lastQuarterHour &&
                _cachedPixelW == pw &&
                _cachedPixelH == ph)
            {
                return;
            }

            _cachedBackdropTheme = _theme;
            _cachedBackdropStyle = _backdropStyle;
            _cachedSceneVariant = _sceneVariant;
            _cachedQuarterHour = _lastQuarterHour;
            _cachedPixelW = pw;
            _cachedPixelH = ph;

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                bool drewOriginal = false;
                if (_backdropStyle == DesktopBackdropStyle.OriginalWallpaperOverlay)
                {
                    drewOriginal = TryDrawOriginalWallpaper(dc, w, h);
                }

                if (!drewOriginal)
                {
                    DrawScenicBackdrop(dc, w, h);
                }
            }

            var bmp = new RenderTargetBitmap(pw, ph, cacheDpiX, cacheDpiY, PixelFormats.Pbgra32);
            bmp.Render(dv);
            bmp.Freeze();
            _backdropCache = bmp;
        }

        private BitmapSource LoadOriginalWallpaper()
        {
            string candidatePath = null;
            try
            {
                string transcoded = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"Microsoft\Windows\Themes\TranscodedWallpaper");
                if (File.Exists(transcoded))
                {
                    candidatePath = transcoded;
                }
            }
            catch { }

            if (string.IsNullOrEmpty(candidatePath))
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", false))
                    {
                        if (key != null)
                        {
                            string wp = key.GetValue("WallPaper") as string;
                            if (!string.IsNullOrEmpty(wp) && File.Exists(wp))
                            {
                                candidatePath = wp;
                            }
                        }
                    }
                }
                catch { }
            }

            if (string.IsNullOrEmpty(candidatePath)) return null;

            try
            {
                DateTime mtime = File.GetLastWriteTimeUtc(candidatePath);
                string cacheKey = candidatePath + "|" + mtime.Ticks;
                if (_originalWallpaperBmp != null && _originalWallpaperKey == cacheKey)
                {
                    return _originalWallpaperBmp;
                }

                byte[] bytes = File.ReadAllBytes(candidatePath);
                if (bytes == null || bytes.Length == 0) return null;

                var bmp = new BitmapImage();
                using (var ms = new MemoryStream(bytes))
                {
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                }
                bmp.Freeze();
                _originalWallpaperBmp = bmp;
                _originalWallpaperKey = cacheKey;
                return _originalWallpaperBmp;
            }
            catch
            {
                return null;
            }
        }

        private bool TryDrawOriginalWallpaper(DrawingContext dc, double w, double h)
        {
            BitmapSource orig = LoadOriginalWallpaper();
            if (orig == null || orig.PixelWidth <= 0 || orig.PixelHeight <= 0)
            {
                return false;
            }

            double scale = Math.Max(w / orig.PixelWidth, h / orig.PixelHeight);
            double dw = orig.PixelWidth * scale;
            double dh = orig.PixelHeight * scale;
            double dx = (w - dw) * 0.5;
            double dy = (h - dh) * 0.5;

            dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
            dc.DrawImage(orig, new Rect(dx, dy, dw, dh));
            dc.Pop();

            var pal = GetTimeAdjustedPalette(_theme, _dayProgress);
            var wash = new SolidColorBrush(System.Windows.Media.Color.FromArgb(24, pal.SkyMid.R, pal.SkyMid.G, pal.SkyMid.B));
            wash.Freeze();
            dc.DrawRectangle(wash, null, new Rect(0, 0, w, h));

            var topVignette = new System.Windows.Media.LinearGradientBrush(
                System.Windows.Media.Color.FromArgb(68, 8, 12, 24),
                System.Windows.Media.Color.FromArgb(0, 8, 12, 24),
                new System.Windows.Point(0, 0),
                new System.Windows.Point(0, 1));
            topVignette.Freeze();
            dc.DrawRectangle(topVignette, null, new Rect(0, 0, w, h * 0.22));

            var botVignette = new System.Windows.Media.LinearGradientBrush(
                System.Windows.Media.Color.FromArgb(0, 8, 12, 24),
                System.Windows.Media.Color.FromArgb(72, 8, 12, 24),
                new System.Windows.Point(0, 0),
                new System.Windows.Point(0, 1));
            botVignette.Freeze();
            dc.DrawRectangle(botVignette, null, new Rect(0, h * 0.72, w, h * 0.28));

            _hasCabinLandmark = false;
            _cabinXCache = 0.0;
            _landmarkXCache = w * 0.78;
            _landmarkYCache = h * 0.22;
            _celXCache = w * 0.74;
            _celYCache = h * 0.20;
            _waterTopYCache = h - _taskbarMarginBottom - h * 0.12;
            return true;
        }

        private void ComputeCelestialPosition(double w, double h, BackdropPalette pal, out double celX, out double celY)
        {
            double hour = _dayProgress * 24.0;
            if (!pal.HasMoon)
            {
                double phase = (hour - 6.0) / 12.5;
                if (phase < 0.0) phase = 0.0;
                if (phase > 1.0) phase = 1.0;
                celX = w * (0.28 + 0.56 * phase);
                celY = h * (0.35 - Math.Sin(phase * Math.PI) * 0.20);
            }
            else
            {
                double nightHour = hour >= 18.0 ? (hour - 18.0) : (hour + 6.0);
                double phase = nightHour / 12.0;
                if (phase < 0.0) phase = 0.0;
                if (phase > 1.0) phase = 1.0;
                celX = w * (0.42 + 0.44 * phase);
                celY = h * (0.29 - Math.Sin(phase * Math.PI) * 0.14);
            }
        }

        private void DrawScenicBackdrop(DrawingContext dc, double w, double h)
        {
            var pal = GetTimeAdjustedPalette(_theme, _dayProgress);

            // Smooth 4-stop sky canvas
            var skyBrush = new System.Windows.Media.LinearGradientBrush();
            skyBrush.StartPoint = new System.Windows.Point(0.5, 0.0);
            skyBrush.EndPoint = new System.Windows.Point(0.5, 1.0);
            skyBrush.GradientStops.Add(new GradientStop(pal.SkyTop, 0.0));
            skyBrush.GradientStops.Add(new GradientStop(pal.SkyMid, 0.36));
            skyBrush.GradientStops.Add(new GradientStop(pal.SkyLow, 0.68));
            skyBrush.GradientStops.Add(new GradientStop(pal.Horizon, 0.88));
            skyBrush.Freeze();
            dc.DrawRectangle(skyBrush, null, new Rect(0, 0, w, h));

            // Celestial bloom + inner corona + crescent moon / sun
            double celX, celY;
            ComputeCelestialPosition(w, h, pal, out celX, out celY);
            _celXCache = celX;
            _celYCache = celY;

            double outerR = pal.HasMoon ? Math.Min(w, h) * 0.24 : Math.Min(w, h) * 0.34;
            var outerGlow = new RadialGradientBrush(
                System.Windows.Media.Color.FromArgb((byte)(pal.CelestialHalo.A * 0.55), pal.CelestialHalo.R, pal.CelestialHalo.G, pal.CelestialHalo.B),
                System.Windows.Media.Color.FromArgb(0, pal.CelestialHalo.R, pal.CelestialHalo.G, pal.CelestialHalo.B));
            outerGlow.Freeze();
            dc.DrawEllipse(outerGlow, null, new System.Windows.Point(celX, celY), outerR, outerR);

            double haloR = pal.HasMoon ? Math.Min(w, h) * 0.13 : Math.Min(w, h) * 0.18;
            var haloBrush = new RadialGradientBrush(
                pal.CelestialHalo,
                System.Windows.Media.Color.FromArgb(0, pal.CelestialHalo.R, pal.CelestialHalo.G, pal.CelestialHalo.B));
            haloBrush.Freeze();
            dc.DrawEllipse(haloBrush, null, new System.Windows.Point(celX, celY), haloR, haloR);

            double discR = pal.HasMoon ? 23.0 : 29.0;
            var discBrush = new SolidColorBrush(pal.CelestialCore);
            discBrush.Freeze();
            if (pal.HasMoon)
            {
                var fullMoon = new EllipseGeometry(new System.Windows.Point(celX, celY), discR, discR);
                var cutMoon = new EllipseGeometry(new System.Windows.Point(celX - discR * 0.38, celY - discR * 0.18), discR * 0.84, discR * 0.84);
                var crescent = new CombinedGeometry(GeometryCombineMode.Exclude, fullMoon, cutMoon);
                crescent.Freeze();
                dc.DrawGeometry(discBrush, null, crescent);
            }
            else
            {
                dc.DrawEllipse(discBrush, null, new System.Windows.Point(celX, celY), discR, discR);
            }

            double groundBaseY = h - _taskbarMarginBottom;
            _hasCabinLandmark = false;

            switch (_sceneVariant)
            {
                case DesktopSceneVariant.LakesideReflection:
                    DrawLakesideScene(dc, w, h, groundBaseY, celX, pal);
                    break;
                case DesktopSceneVariant.PavilionHills:
                    DrawPavilionHillsScene(dc, w, h, groundBaseY, pal);
                    break;
                case DesktopSceneVariant.CoastalLighthouse:
                    DrawCoastalLighthouseScene(dc, w, h, groundBaseY, pal);
                    break;
                case DesktopSceneVariant.AlpineCabin:
                default:
                    DrawAlpineCabinScene(dc, w, h, groundBaseY, pal);
                    break;
            }
        }

        private void DrawAlpineCabinScene(DrawingContext dc, double w, double h, double groundBaseY, BackdropPalette pal)
        {
            _waterTopYCache = h;
            DrawMountainBand(dc, w, h, groundBaseY - h * 0.27, h * 0.115, 5, 0.7, pal.FarMountain, pal.Horizon, 195);
            DrawMountainBand(dc, w, h, groundBaseY - h * 0.19, h * 0.088, 6, 1.9, pal.MidMountain, pal.Horizon, 222);
            DrawMountainBand(dc, w, h, groundBaseY - h * 0.115, h * 0.056, 7, 3.1, pal.NearHill, pal.Horizon, 238);
            DrawHorizonMist(dc, w, groundBaseY - h * 0.19, h * 0.17, pal.Horizon, 78);
            DrawDistantTreeline(dc, w, groundBaseY - 26.0, pal.TreeShadow);
            DrawForegroundSlope(dc, w, h, groundBaseY, pal);

            _hasCabinLandmark = true;
            DrawCozyCabin(dc, w * 0.81, groundBaseY - 28.0, pal);
            _landmarkXCache = _cabinXCache;
            _landmarkYCache = _cabinChimneyYCache + 26.0;
        }

        private void DrawLakesideScene(DrawingContext dc, double w, double h, double groundBaseY, double celX, BackdropPalette pal)
        {
            double waterTopY = groundBaseY - h * 0.14;
            _waterTopYCache = waterTopY;

            DrawMountainBand(dc, w, h, waterTopY - h * 0.16, h * 0.095, 4, 1.1, pal.FarMountain, pal.Horizon, 195);
            DrawMountainBand(dc, w, h, waterTopY - h * 0.085, h * 0.062, 5, 2.4, pal.MidMountain, pal.Horizon, 220);
            DrawDistantTreeline(dc, w, waterTopY - 4.0, pal.TreeShadow);
            DrawHorizonMist(dc, w, waterTopY - h * 0.10, h * 0.12, pal.Horizon, 82);

            System.Windows.Media.Color lakeTop = LerpColor(pal.SkyLow, pal.Horizon, 0.42);
            System.Windows.Media.Color lakeBot = LerpColor(pal.MidMountain, pal.TreeShadow, 0.60);
            var lakeBrush = new System.Windows.Media.LinearGradientBrush(
                lakeTop, lakeBot,
                new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            lakeBrush.Freeze();
            dc.DrawRectangle(lakeBrush, null, new Rect(0, waterTopY, w, h - waterTopY));

            // Mirrored mountain reflection fading downward into the water
            var refFig = new PathFigure { StartPoint = new System.Windows.Point(0, waterTopY), IsClosed = true };
            int steps = 64;
            for (int i = 0; i <= steps; i++)
            {
                double t = (double)i / steps;
                double x = t * w;
                double refH = Math.Abs(Math.Sin(t * Math.PI * 5 + 2.4)) * (h * 0.06) + 10.0;
                refFig.Segments.Add(new LineSegment(new System.Windows.Point(x, waterTopY + refH), false));
            }
            refFig.Segments.Add(new LineSegment(new System.Windows.Point(w, waterTopY), false));
            var refGeo = new PathGeometry(new[] { refFig });
            refGeo.Freeze();
            var refBrush = new System.Windows.Media.LinearGradientBrush(
                System.Windows.Media.Color.FromArgb(72, pal.MidMountain.R, pal.MidMountain.G, pal.MidMountain.B),
                System.Windows.Media.Color.FromArgb(0, pal.MidMountain.R, pal.MidMountain.G, pal.MidMountain.B),
                new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            refBrush.Freeze();
            dc.DrawGeometry(refBrush, null, refGeo);

            // Soft horizon waterline sheen
            var waterRim = new System.Windows.Media.Pen(
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(65, pal.Horizon.R, pal.Horizon.G, pal.Horizon.B)), 1.0);
            waterRim.Freeze();
            dc.DrawLine(waterRim, new System.Windows.Point(0, waterTopY), new System.Windows.Point(w, waterTopY));

            // Soft reflection light path beneath celestial body
            var pathBrush = new RadialGradientBrush(
                System.Windows.Media.Color.FromArgb(72, pal.CelestialCore.R, pal.CelestialCore.G, pal.CelestialCore.B),
                System.Windows.Media.Color.FromArgb(0, pal.CelestialCore.R, pal.CelestialCore.G, pal.CelestialCore.B));
            pathBrush.Freeze();
            dc.DrawEllipse(pathBrush, null, new System.Windows.Point(celX, waterTopY + (h - waterTopY) * 0.42), 68.0, (h - waterTopY) * 0.48);

            // Soft sloping stone bank along bottom taskbar edge
            var shoreFig = new PathFigure { StartPoint = new System.Windows.Point(0, h), IsClosed = true };
            shoreFig.Segments.Add(new LineSegment(new System.Windows.Point(0, groundBaseY - 12.0), false));
            shoreFig.Segments.Add(new QuadraticBezierSegment(
                new System.Windows.Point(w * 0.42, groundBaseY - 22.0),
                new System.Windows.Point(w, groundBaseY - 14.0), false));
            shoreFig.Segments.Add(new LineSegment(new System.Windows.Point(w, h), false));
            var shoreGeo = new PathGeometry(new[] { shoreFig });
            shoreGeo.Freeze();
            var shoreBrush = new System.Windows.Media.LinearGradientBrush(pal.GroundTop, pal.GroundLow, new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            shoreBrush.Freeze();
            dc.DrawGeometry(shoreBrush, null, shoreGeo);

            double pierX = w * 0.78;
            double pierY = waterTopY + (groundBaseY - waterTopY) * 0.45;
            var woodBrush = new SolidColorBrush(pal.TreeShadow);
            woodBrush.Freeze();
            dc.DrawRectangle(woodBrush, null, new Rect(pierX - 42.0, pierY, 84.0, 4.5));
            for (int pIdx = -1; pIdx <= 1; pIdx++)
            {
                dc.DrawRectangle(woodBrush, null, new Rect(pierX + pIdx * 28.0 - 2.0, pierY, 4.0, groundBaseY - pierY + 6.0));
            }
            var boatFig = new PathFigure { StartPoint = new System.Windows.Point(pierX - 78.0, pierY + 2.0), IsClosed = true };
            boatFig.Segments.Add(new LineSegment(new System.Windows.Point(pierX - 50.0, pierY + 2.0), false));
            boatFig.Segments.Add(new LineSegment(new System.Windows.Point(pierX - 56.0, pierY + 10.0), false));
            boatFig.Segments.Add(new LineSegment(new System.Windows.Point(pierX - 72.0, pierY + 10.0), false));
            var boatGeo = new PathGeometry(new[] { boatFig });
            boatGeo.Freeze();
            dc.DrawGeometry(woodBrush, null, boatGeo);

            _landmarkXCache = pierX + 34.0;
            _landmarkYCache = pierY - 14.0;
            var lanternCore = new SolidColorBrush(pal.AccentGlow);
            lanternCore.Freeze();
            dc.DrawRectangle(woodBrush, null, new Rect(_landmarkXCache - 1.5, _landmarkYCache + 2.0, 3.0, 14.0));
            dc.DrawEllipse(lanternCore, null, new System.Windows.Point(_landmarkXCache, _landmarkYCache), 3.2, 3.6);
        }

        private void DrawPavilionHillsScene(DrawingContext dc, double w, double h, double groundBaseY, BackdropPalette pal)
        {
            _waterTopYCache = h;
            DrawInkHillsBand(dc, w, h, groundBaseY - h * 0.26, h * 0.125, 3.0, 0.5, pal.FarMountain, pal.Horizon, 178);
            DrawHorizonMist(dc, w, groundBaseY - h * 0.22, h * 0.13, pal.Horizon, 72);
            DrawInkHillsBand(dc, w, h, groundBaseY - h * 0.165, h * 0.088, 4.0, 1.8, pal.MidMountain, pal.Horizon, 210);
            DrawHorizonMist(dc, w, groundBaseY - h * 0.14, h * 0.11, pal.Horizon, 80);
            DrawInkHillsBand(dc, w, h, groundBaseY - h * 0.095, h * 0.056, 5.0, 2.9, pal.NearHill, pal.Horizon, 236);

            DrawForegroundSlope(dc, w, h, groundBaseY, pal);

            double px = w * 0.80;
            double py = groundBaseY - 30.0;
            var darkInk = new SolidColorBrush(pal.TreeShadow);
            darkInk.Freeze();

            dc.DrawRoundedRectangle(darkInk, null, new Rect(px - 32.0, py - 5.0, 64.0, 10.0), 2.0, 2.0);
            dc.DrawRectangle(darkInk, null, new Rect(px - 20.0, py - 34.0, 3.5, 30.0));
            dc.DrawRectangle(darkInk, null, new Rect(px + 16.5, py - 34.0, 3.5, 30.0));
            dc.DrawRectangle(darkInk, null, new Rect(px - 8.0, py - 34.0, 2.5, 30.0));
            dc.DrawRectangle(darkInk, null, new Rect(px + 5.5, py - 34.0, 2.5, 30.0));

            DrawPavilionRoof(dc, px, py - 32.0, 74.0, 16.0, darkInk);
            DrawPavilionRoof(dc, px, py - 47.0, 50.0, 15.0, darkInk);

            _landmarkXCache = px;
            _landmarkYCache = py - 24.0;
            var lanternBrush = new SolidColorBrush(pal.AccentGlow);
            lanternBrush.Freeze();
            dc.DrawEllipse(lanternBrush, null, new System.Windows.Point(_landmarkXCache, _landmarkYCache), 4.0, 4.8);
        }

        private static void DrawPavilionRoof(DrawingContext dc, double cx, double baseY, double width, double height, System.Windows.Media.Brush brush)
        {
            var fig = new PathFigure { StartPoint = new System.Windows.Point(cx - width * 0.56, baseY - 3.0), IsClosed = true };
            fig.Segments.Add(new QuadraticBezierSegment(
                new System.Windows.Point(cx - width * 0.22, baseY - height * 0.35),
                new System.Windows.Point(cx, baseY - height), false));
            fig.Segments.Add(new QuadraticBezierSegment(
                new System.Windows.Point(cx + width * 0.22, baseY - height * 0.35),
                new System.Windows.Point(cx + width * 0.56, baseY - 3.0), false));
            fig.Segments.Add(new QuadraticBezierSegment(
                new System.Windows.Point(cx, baseY + 3.0),
                new System.Windows.Point(cx - width * 0.56, baseY - 3.0), false));
            var geo = new PathGeometry(new[] { fig });
            geo.Freeze();
            dc.DrawGeometry(brush, null, geo);
        }

        private void DrawCoastalLighthouseScene(DrawingContext dc, double w, double h, double groundBaseY, BackdropPalette pal)
        {
            double seaTopY = groundBaseY - h * 0.135;
            _waterTopYCache = seaTopY;

            DrawInkHillsBand(dc, w, h, seaTopY - h * 0.04, h * 0.048, 2.5, 0.8, pal.FarMountain, pal.Horizon, 165);
            DrawHorizonMist(dc, w, seaTopY - h * 0.065, h * 0.085, pal.Horizon, 75);

            System.Windows.Media.Color seaTop = LerpColor(pal.SkyLow, pal.Horizon, 0.38);
            System.Windows.Media.Color seaBot = LerpColor(pal.MidMountain, pal.TreeShadow, 0.65);
            var seaBrush = new System.Windows.Media.LinearGradientBrush(
                seaTop, seaBot,
                new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            seaBrush.Freeze();
            dc.DrawRectangle(seaBrush, null, new Rect(0, seaTopY, w, h - seaTopY));

            var seaRim = new System.Windows.Media.Pen(
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(68, pal.Horizon.R, pal.Horizon.G, pal.Horizon.B)), 1.0);
            seaRim.Freeze();
            dc.DrawLine(seaRim, new System.Windows.Point(0, seaTopY), new System.Windows.Point(w, seaTopY));

            double cliffTopY = groundBaseY - 58.0;
            var cliffFig = new PathFigure { StartPoint = new System.Windows.Point(w * 0.64, h), IsClosed = true };
            cliffFig.Segments.Add(new LineSegment(new System.Windows.Point(w * 0.69, groundBaseY - 18.0), false));
            cliffFig.Segments.Add(new QuadraticBezierSegment(
                new System.Windows.Point(w * 0.75, cliffTopY - 4.0),
                new System.Windows.Point(w * 0.86, cliffTopY), false));
            cliffFig.Segments.Add(new LineSegment(new System.Windows.Point(w, cliffTopY + 12.0), false));
            cliffFig.Segments.Add(new LineSegment(new System.Windows.Point(w, h), false));
            var cliffGeo = new PathGeometry(new[] { cliffFig });
            cliffGeo.Freeze();
            var cliffBrush = new System.Windows.Media.LinearGradientBrush(
                pal.NearHill, pal.TreeShadow,
                new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            cliffBrush.Freeze();
            dc.DrawGeometry(cliffBrush, null, cliffGeo);

            double lx = w * 0.82;
            double towerTop = cliffTopY - 78.0;
            var towerFig = new PathFigure { StartPoint = new System.Windows.Point(lx - 10.5, cliffTopY + 4.0), IsClosed = true };
            towerFig.Segments.Add(new LineSegment(new System.Windows.Point(lx - 6.0, towerTop), false));
            towerFig.Segments.Add(new LineSegment(new System.Windows.Point(lx + 6.0, towerTop), false));
            towerFig.Segments.Add(new LineSegment(new System.Windows.Point(lx + 10.5, cliffTopY + 4.0), false));
            var towerGeo = new PathGeometry(new[] { towerFig });
            towerGeo.Freeze();
            var towerBrush = new System.Windows.Media.LinearGradientBrush(
                LerpColor(pal.GroundTop, pal.Horizon, 0.35),
                LerpColor(pal.TreeShadow, pal.MidMountain, 0.45),
                new System.Windows.Point(0, 0), new System.Windows.Point(1, 0.8));
            towerBrush.Freeze();
            dc.DrawGeometry(towerBrush, null, towerGeo);

            var darkBrush = new SolidColorBrush(pal.TreeShadow);
            darkBrush.Freeze();
            dc.DrawRectangle(darkBrush, null, new Rect(lx - 8.5, towerTop - 3.0, 17.0, 3.0));
            dc.DrawEllipse(darkBrush, null, new System.Windows.Point(lx, towerTop - 13.0), 7.5, 4.5);

            _landmarkXCache = lx;
            _landmarkYCache = towerTop - 8.0;
            var lampCore = new SolidColorBrush(pal.AccentGlow);
            lampCore.Freeze();
            dc.DrawEllipse(lampCore, null, new System.Windows.Point(_landmarkXCache, _landmarkYCache), 4.6, 4.6);

            dc.DrawRectangle(darkBrush, null, new Rect(lx + 16.0, cliffTopY - 14.0, 22.0, 16.0));
            dc.DrawRectangle(lampCore, null, new Rect(lx + 23.0, cliffTopY - 9.0, 6.0, 5.0));
        }

        private void DrawForegroundSlope(DrawingContext dc, double w, double h, double groundBaseY, BackdropPalette pal)
        {
            var groundFig = new PathFigure { StartPoint = new System.Windows.Point(0, h), IsClosed = true };
            groundFig.Segments.Add(new LineSegment(new System.Windows.Point(0, groundBaseY - 26.0), false));
            groundFig.Segments.Add(new BezierSegment(
                new System.Windows.Point(w * 0.24, groundBaseY - 40.0),
                new System.Windows.Point(w * 0.48, groundBaseY - 16.0),
                new System.Windows.Point(w * 0.72, groundBaseY - 32.0), false));
            groundFig.Segments.Add(new QuadraticBezierSegment(
                new System.Windows.Point(w * 0.88, groundBaseY - 44.0),
                new System.Windows.Point(w, groundBaseY - 24.0), false));
            groundFig.Segments.Add(new LineSegment(new System.Windows.Point(w, h), false));
            var groundGeo = new PathGeometry(new[] { groundFig });
            groundGeo.Freeze();

            var groundBrush = new System.Windows.Media.LinearGradientBrush(
                pal.GroundTop, pal.GroundLow,
                new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            groundBrush.Freeze();
            dc.DrawGeometry(groundBrush, null, groundGeo);
        }

        private static void DrawHorizonMist(DrawingContext dc, double w, double topY, double height, System.Windows.Media.Color horizonColor, byte maxAlpha)
        {
            var mistBrush = new System.Windows.Media.LinearGradientBrush(
                System.Windows.Media.Color.FromArgb(0, horizonColor.R, horizonColor.G, horizonColor.B),
                System.Windows.Media.Color.FromArgb(maxAlpha, horizonColor.R, horizonColor.G, horizonColor.B),
                new System.Windows.Point(0, 0),
                new System.Windows.Point(0, 1));
            mistBrush.Freeze();
            dc.DrawRectangle(mistBrush, null, new Rect(0, topY, w, height));
        }

        private static void DrawInkHillsBand(
            DrawingContext dc, double w, double h, double baseY, double amp, double waves, double phase,
            System.Windows.Media.Color fillColor, System.Windows.Media.Color mistColor, byte alpha)
        {
            var fillFig = new PathFigure { StartPoint = new System.Windows.Point(0, h), IsClosed = true };
            fillFig.Segments.Add(new LineSegment(new System.Windows.Point(0, baseY), false));
            var rimFig = new PathFigure { StartPoint = new System.Windows.Point(0, baseY), IsClosed = false };
            int steps = 96;
            for (int i = 1; i <= steps; i++)
            {
                double t = (double)i / steps;
                double x = t * w;
                double s1 = 0.5 + 0.5 * Math.Sin(t * Math.PI * waves + phase);
                double y = baseY - Math.Pow(s1, 1.55) * amp - (0.5 + 0.5 * Math.Cos(t * Math.PI * (waves + 1.0) - phase)) * (amp * 0.25);
                var pt = new System.Windows.Point(x, y);
                fillFig.Segments.Add(new LineSegment(pt, false));
                rimFig.Segments.Add(new LineSegment(pt, true));
            }
            fillFig.Segments.Add(new LineSegment(new System.Windows.Point(w, h), false));
            var geo = new PathGeometry(new[] { fillFig });
            geo.Freeze();

            System.Windows.Media.Color bottomTint = LerpColor(fillColor, mistColor, 0.52);
            var brush = new System.Windows.Media.LinearGradientBrush(
                System.Windows.Media.Color.FromArgb(alpha, fillColor.R, fillColor.G, fillColor.B),
                System.Windows.Media.Color.FromArgb(alpha, bottomTint.R, bottomTint.G, bottomTint.B),
                new System.Windows.Point(0, 0),
                new System.Windows.Point(0, 1));
            brush.Freeze();
            dc.DrawGeometry(brush, null, geo);

            var rimGeo = new PathGeometry(new[] { rimFig });
            rimGeo.Freeze();
            var rimCol = LerpColor(fillColor, mistColor, 0.65);
            var rimPen = new System.Windows.Media.Pen(
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(52, rimCol.R, rimCol.G, rimCol.B)), 0.9);
            rimPen.Freeze();
            dc.DrawGeometry(null, rimPen, rimGeo);
        }

        private static void DrawMountainBand(
            DrawingContext dc, double w, double h, double baseY, double amp, int peaks, double phase,
            System.Windows.Media.Color fillColor, System.Windows.Media.Color mistColor, byte alpha)
        {
            var fillFig = new PathFigure { StartPoint = new System.Windows.Point(0, h), IsClosed = true };
            fillFig.Segments.Add(new LineSegment(new System.Windows.Point(0, baseY), false));
            var rimFig = new PathFigure { StartPoint = new System.Windows.Point(0, baseY), IsClosed = false };
            int steps = 96;
            for (int i = 1; i <= steps; i++)
            {
                double t = (double)i / steps;
                double x = t * w;
                double hWave =
                    0.50 * Math.Sin(t * Math.PI * (peaks * 0.72) + phase) +
                    0.28 * Math.Sin(t * Math.PI * (peaks * 1.45) + phase * 1.63) +
                    0.15 * Math.Cos(t * Math.PI * (peaks * 2.65) - phase * 0.87) +
                    0.07 * Math.Sin(t * Math.PI * (peaks * 4.40) + phase * 2.15);
                double ridge = (hWave * 0.5 + 0.5);
                double y = baseY - Math.Pow(Math.Max(0.0, ridge), 1.25) * amp * 1.25;
                var pt = new System.Windows.Point(x, y);
                fillFig.Segments.Add(new LineSegment(pt, false));
                rimFig.Segments.Add(new LineSegment(pt, true));
            }
            fillFig.Segments.Add(new LineSegment(new System.Windows.Point(w, h), false));
            var geo = new PathGeometry(new[] { fillFig });
            geo.Freeze();

            System.Windows.Media.Color bottomTint = LerpColor(fillColor, mistColor, 0.48);
            var brush = new System.Windows.Media.LinearGradientBrush(
                System.Windows.Media.Color.FromArgb(alpha, fillColor.R, fillColor.G, fillColor.B),
                System.Windows.Media.Color.FromArgb(alpha, bottomTint.R, bottomTint.G, bottomTint.B),
                new System.Windows.Point(0, 0),
                new System.Windows.Point(0, 1));
            brush.Freeze();
            dc.DrawGeometry(brush, null, geo);

            var rimGeo = new PathGeometry(new[] { rimFig });
            rimGeo.Freeze();
            var rimCol = LerpColor(fillColor, mistColor, 0.72);
            var rimPen = new System.Windows.Media.Pen(
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(56, rimCol.R, rimCol.G, rimCol.B)), 0.9);
            rimPen.Freeze();
            dc.DrawGeometry(null, rimPen, rimGeo);
        }

        private static void DrawDistantTreeline(DrawingContext dc, double w, double baseY, System.Windows.Media.Color treeCol)
        {
            var fig = new PathFigure { StartPoint = new System.Windows.Point(0, baseY + 34.0), IsClosed = true };
            fig.Segments.Add(new LineSegment(new System.Windows.Point(0, baseY + 6.0), false));
            double x = 0.0;
            int idx = 0;
            while (x < w + 24.0)
            {
                double step = 12.0 + (idx % 4) * 4.0;
                double tipH = 7.0 + ((idx * 13) % 13);
                double ridgeY = baseY - Math.Sin(x * 0.0045) * 9.0;
                fig.Segments.Add(new LineSegment(new System.Windows.Point(x + step * 0.5, ridgeY - tipH), false));
                fig.Segments.Add(new LineSegment(new System.Windows.Point(x + step, ridgeY + 3.5), false));
                x += step;
                idx++;
            }
            fig.Segments.Add(new LineSegment(new System.Windows.Point(w, baseY + 34.0), false));
            var geo = new PathGeometry(new[] { fig });
            geo.Freeze();

            var brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(165, treeCol.R, treeCol.G, treeCol.B));
            brush.Freeze();
            dc.DrawGeometry(brush, null, geo);
        }

        private void DrawCozyCabin(DrawingContext dc, double cx, double groundY, BackdropPalette pal)
        {
            _cabinXCache = cx;
            _cabinChimneyYCache = groundY - 46.0;

            double cabW = 54.0;
            double cabH = 30.0;
            double left = cx - cabW * 0.5;
            double top = groundY - cabH;

            var warmGround = new RadialGradientBrush(
                System.Windows.Media.Color.FromArgb(88, 255, 206, 118),
                System.Windows.Media.Color.FromArgb(0, 255, 192, 92));
            warmGround.Freeze();
            dc.DrawEllipse(warmGround, null, new System.Windows.Point(cx, groundY + 4.0), 76.0, 26.0);

            var chimBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(86, 72, 74));
            chimBrush.Freeze();
            dc.DrawRectangle(chimBrush, null, new Rect(cx + 12.0, groundY - 46.0, 8.5, 22.0));

            var wallBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(94, 64, 48));
            wallBrush.Freeze();
            dc.DrawRoundedRectangle(wallBrush, null, new Rect(left, top, cabW, cabH), 2.0, 2.0);

            var roofFig = new PathFigure { StartPoint = new System.Windows.Point(left - 7.0, top + 3.0), IsClosed = true };
            roofFig.Segments.Add(new LineSegment(new System.Windows.Point(cx, top - 20.0), false));
            roofFig.Segments.Add(new LineSegment(new System.Windows.Point(left + cabW + 7.0, top + 3.0), false));
            var roofGeo = new PathGeometry(new[] { roofFig });
            roofGeo.Freeze();
            var roofBrush = new SolidColorBrush(pal.HasSnowGround
                ? System.Windows.Media.Color.FromRgb(234, 244, 255)
                : System.Windows.Media.Color.FromRgb(64, 52, 62));
            roofBrush.Freeze();
            dc.DrawGeometry(roofBrush, null, roofGeo);

            if (pal.HasSnowGround)
            {
                var roofOutline = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(148, 174, 204)), 1.2);
                roofOutline.Freeze();
                dc.DrawGeometry(null, roofOutline, roofGeo);
            }

            var doorBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(68, 42, 30));
            doorBrush.Freeze();
            dc.DrawRoundedRectangle(doorBrush, null, new Rect(cx - 5.0, groundY - 16.0, 10.0, 16.0), 1.5, 1.5);

            var winBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 222, 132));
            winBrush.Freeze();
            var winFrame = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(120, 74, 42)), 1.0);
            winFrame.Freeze();
            dc.DrawRectangle(winBrush, winFrame, new Rect(left + 7.0, top + 9.0, 10.0, 9.0));
            dc.DrawRectangle(winBrush, winFrame, new Rect(left + cabW - 17.0, top + 9.0, 10.0, 9.0));
        }

        private void UpdateAtmosphereSimulation(double dt)
        {
            for (int i = 0; i < _clouds.Count; i++)
            {
                var c = _clouds[i];
                c.X += c.Speed * dt;
                if (c.X - c.Width > _logicalW + 100.0) c.X = -c.Width - 100.0;
                _clouds[i] = c;
            }

            if (_backdropStyle == DesktopBackdropStyle.ScenicSeasonal && _hasCabinLandmark && _cabinXCache > 10.0)
            {
                _smokeSpawnTimer -= dt;
                if (_smokeSpawnTimer <= 0.0)
                {
                    _smokeSpawnTimer = 0.45 + _rng.NextDouble() * 0.40;
                    _smokePuffs.Add(new SmokePuff
                    {
                        X = _cabinXCache + 16.0 + (_rng.NextDouble() - 0.5) * 3.0,
                        Y = _cabinChimneyYCache - 2.0,
                        Vx = 3.5 + _rng.NextDouble() * 4.5,
                        Vy = -(13.0 + _rng.NextDouble() * 7.0),
                        Radius = 4.2 + _rng.NextDouble() * 2.2,
                        Life = 0.0,
                        MaxLife = 4.2 + _rng.NextDouble() * 1.4
                    });
                }
            }

            for (int i = _smokePuffs.Count - 1; i >= 0; i--)
            {
                var s = _smokePuffs[i];
                s.Life += dt;
                if (s.Life >= s.MaxLife)
                {
                    _smokePuffs.RemoveAt(i);
                    continue;
                }
                s.X += (s.Vx + _windForce * 0.38 + Math.Sin(_time * 1.2 + i) * 2.5) * dt;
                s.Y += s.Vy * dt;
                s.Radius += 3.6 * dt;
                _smokePuffs[i] = s;
            }

            if (_backdropStyle == DesktopBackdropStyle.ScenicSeasonal &&
                (_sceneVariant == DesktopSceneVariant.LakesideReflection || _sceneVariant == DesktopSceneVariant.CoastalLighthouse))
            {
                double spawnInterval = (_theme == VisualTheme.RainRipples) ? 0.24 : 1.35;
                _rippleSpawnTimer -= dt;
                if (_rippleSpawnTimer <= 0.0 && _waterTopYCache > 10.0 && _waterTopYCache < _logicalH - _taskbarMarginBottom - 16.0)
                {
                    _rippleSpawnTimer = spawnInterval * (0.65 + _rng.NextDouble() * 0.7);
                    double waterBot = _logicalH - _taskbarMarginBottom - 12.0;
                    _waterRipples.Add(new WaterRipple
                    {
                        X = _logicalW * (0.06 + _rng.NextDouble() * 0.88),
                        Y = _waterTopYCache + 6.0 + _rng.NextDouble() * Math.Max(8.0, waterBot - _waterTopYCache - 8.0),
                        Radius = 2.0,
                        MaxRadius = 18.0 + _rng.NextDouble() * 20.0,
                        Life = 0.0,
                        MaxLife = 1.6 + _rng.NextDouble() * 0.9
                    });
                }
            }

            for (int i = _waterRipples.Count - 1; i >= 0; i--)
            {
                var r = _waterRipples[i];
                r.Life += dt;
                if (r.Life >= r.MaxLife)
                {
                    _waterRipples.RemoveAt(i);
                    continue;
                }
                _waterRipples[i] = r;
            }
        }

        private void DrawLiveAtmosphere(DrawingContext dc, double w, double h)
        {
            var pal = GetTimeAdjustedPalette(_theme, _dayProgress);

            // Smooth 36-segment silky aurora curtains
            if (pal.HasAurora && _backdropStyle == DesktopBackdropStyle.ScenicSeasonal)
            {
                for (int band = 0; band < 3; band++)
                {
                    double phase = _time * (0.22 + band * 0.08) + band * 2.1;
                    double baseY = h * (0.14 + band * 0.075);
                    var c1 = (band % 2 == 0) ? pal.AuroraA : pal.AuroraB;
                    var fig = new PathFigure { StartPoint = new System.Windows.Point(0, baseY + 66.0), IsClosed = true };
                    int segs = 36;
                    for (int s = 0; s <= segs; s++)
                    {
                        double t = (double)s / segs;
                        double x = t * w;
                        double fold = Math.Sin(t * 9.0 + phase * 0.8) * 10.0;
                        double y = baseY + Math.Sin(t * 4.8 + phase) * 28.0 + Math.Cos(t * 2.5 - phase * 0.65) * 16.0 + fold;
                        fig.Segments.Add(new LineSegment(new System.Windows.Point(x, y - 54.0), false));
                    }
                    for (int s = segs; s >= 0; s--)
                    {
                        double t = (double)s / segs;
                        double x = t * w;
                        double fold = Math.Sin(t * 9.0 + phase * 0.8) * 10.0;
                        double y = baseY + Math.Sin(t * 4.8 + phase) * 28.0 + Math.Cos(t * 2.5 - phase * 0.65) * 16.0 + fold;
                        fig.Segments.Add(new LineSegment(new System.Windows.Point(x, y + 54.0), false));
                    }
                    var geo = new PathGeometry(new[] { fig });
                    geo.Freeze();

                    byte a = (byte)(c1.A * (0.50 + 0.25 * Math.Sin(_time * 0.55 + band)));
                    var aurBrush = new System.Windows.Media.LinearGradientBrush();
                    aurBrush.StartPoint = new System.Windows.Point(0, 1);
                    aurBrush.EndPoint = new System.Windows.Point(0, 0);
                    aurBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0, c1.R, c1.G, c1.B), 0.0));
                    aurBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(a, c1.R, c1.G, c1.B), 0.45));
                    aurBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb((byte)(a * 0.45), c1.R, c1.G, c1.B), 0.78));
                    aurBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0, c1.R, c1.G, c1.B), 1.0));
                    aurBrush.Freeze();
                    dc.DrawGeometry(aurBrush, null, geo);
                }
            }

            // Volumetric sunbeams on open daytime scenic themes
            if (!pal.IsNight && _backdropStyle == DesktopBackdropStyle.ScenicSeasonal &&
                _theme != VisualTheme.RainRipples && _theme != VisualTheme.CloudyMist)
            {
                for (int ray = 0; ray < 3; ray++)
                {
                    double pulse = 0.5 + 0.5 * Math.Sin(_time * 0.30 + ray * 1.9);
                    byte rayA = ClampByte((int)(16.0 * pulse + 5.0));
                    double angleDeg = 22.0 + ray * 19.0 + Math.Sin(_time * 0.11 + ray) * 4.0;
                    double rad = angleDeg * Math.PI / 180.0;
                    double reach = h * 0.85;
                    double tipX1 = _celXCache - Math.Sin(rad) * reach;
                    double tipX2 = tipX1 - 135.0 - ray * 42.0;
                    double tipY = _celYCache + Math.Cos(rad) * reach;

                    var rayFig = new PathFigure { StartPoint = new System.Windows.Point(_celXCache, _celYCache), IsClosed = true };
                    rayFig.Segments.Add(new LineSegment(new System.Windows.Point(tipX1, tipY), false));
                    rayFig.Segments.Add(new LineSegment(new System.Windows.Point(tipX2, tipY), false));
                    var rayGeo = new PathGeometry(new[] { rayFig });
                    rayGeo.Freeze();

                    var rayBrush = new System.Windows.Media.LinearGradientBrush(
                        System.Windows.Media.Color.FromArgb(rayA, pal.CelestialCore.R, pal.CelestialCore.G, pal.CelestialCore.B),
                        System.Windows.Media.Color.FromArgb(0, pal.CelestialCore.R, pal.CelestialCore.G, pal.CelestialCore.B),
                        new System.Windows.Point(0.5, 0.0),
                        new System.Windows.Point(0.2, 1.0));
                    rayBrush.Freeze();
                    dc.DrawGeometry(rayBrush, null, rayGeo);
                }
            }

            // Tinted twinkling stars with soft cross-glint on brightest stars
            if (pal.IsNight)
            {
                for (int i = 0; i < _bgStars.Count; i++)
                {
                    var st = _bgStars[i];
                    double tw = 0.30 + 0.70 * (0.5 + 0.5 * Math.Sin(_time * st.Speed + st.Phase));
                    byte a = ClampByte((int)(tw * (_backdropStyle == DesktopBackdropStyle.ScenicSeasonal ? 215 : 155)));
                    if (a < 18) continue;

                    System.Windows.Media.Color sc =
                        st.ColorIdx == 0 ? System.Windows.Media.Color.FromArgb(a, 245, 250, 255) :
                        st.ColorIdx == 1 ? System.Windows.Media.Color.FromArgb(a, 255, 240, 212) :
                        st.ColorIdx == 2 ? System.Windows.Media.Color.FromArgb(a, 206, 232, 255) :
                                           System.Windows.Media.Color.FromArgb(a, 248, 224, 245);

                    var pt = new System.Windows.Point(st.XNorm * w, st.YNorm * h);
                    if (st.IsBright)
                    {
                        var halo = new RadialGradientBrush(
                            System.Windows.Media.Color.FromArgb((byte)(a * 0.55), sc.R, sc.G, sc.B),
                            System.Windows.Media.Color.FromArgb(0, sc.R, sc.G, sc.B));
                        halo.Freeze();
                        dc.DrawEllipse(halo, null, pt, st.Size * 3.0, st.Size * 3.0);
                    }
                    var sb = new SolidColorBrush(sc);
                    sb.Freeze();
                    dc.DrawEllipse(sb, null, pt, st.Size, st.Size);
                }
            }

            // Feathered soft mist clouds tinted harmoniously with horizon
            if (!pal.IsNight && _backdropStyle == DesktopBackdropStyle.ScenicSeasonal)
            {
                System.Windows.Media.Color cloudTint = LerpColor(pal.Horizon, System.Windows.Media.Colors.White, 0.45);
                for (int i = 0; i < _clouds.Count; i++)
                {
                    var c = _clouds[i];
                    var cb = new RadialGradientBrush(
                        System.Windows.Media.Color.FromArgb(c.Alpha, cloudTint.R, cloudTint.G, cloudTint.B),
                        System.Windows.Media.Color.FromArgb(0, cloudTint.R, cloudTint.G, cloudTint.B));
                    cb.Freeze();
                    double cy = c.YNorm * h;
                    dc.DrawEllipse(cb, null, new System.Windows.Point(c.X, cy), c.Width * 0.58, c.Height * 0.58);
                    dc.DrawEllipse(cb, null, new System.Windows.Point(c.X - c.Width * 0.24, cy + 5.0), c.Width * 0.36, c.Height * 0.46);
                    dc.DrawEllipse(cb, null, new System.Windows.Point(c.X + c.Width * 0.25, cy + 4.0), c.Width * 0.38, c.Height * 0.48);
                }
            }

            // Scene-specific live volumetric lighting & water reflections
            if (_backdropStyle == DesktopBackdropStyle.ScenicSeasonal)
            {
                double mistShift = Math.Sin(_time * 0.14) * 55.0;
                double mistShift2 = Math.Cos(_time * 0.11 + 1.2) * 45.0;
                var valleyMist = new RadialGradientBrush(
                    System.Windows.Media.Color.FromArgb(26, pal.Horizon.R, pal.Horizon.G, pal.Horizon.B),
                    System.Windows.Media.Color.FromArgb(0, pal.Horizon.R, pal.Horizon.G, pal.Horizon.B));
                valleyMist.Freeze();
                dc.DrawEllipse(valleyMist, null, new System.Windows.Point(w * 0.34 + mistShift, h - _taskbarMarginBottom - h * 0.12), w * 0.36, h * 0.055);
                dc.DrawEllipse(valleyMist, null, new System.Windows.Point(w * 0.68 + mistShift2, h - _taskbarMarginBottom - h * 0.08), w * 0.30, h * 0.042);

                if (_sceneVariant == DesktopSceneVariant.AlpineCabin && _hasCabinLandmark && _cabinXCache > 10.0)
                {
                    double pulse = 0.72 + 0.28 * Math.Sin(_time * 1.6);
                    var glow = new RadialGradientBrush(
                        System.Windows.Media.Color.FromArgb(ClampByte((int)(78 * pulse)), 255, 212, 118),
                        System.Windows.Media.Color.FromArgb(0, 255, 198, 92));
                    glow.Freeze();
                    dc.DrawEllipse(glow, null, new System.Windows.Point(_cabinXCache, _cabinChimneyYCache + 26.0), 48.0, 28.0);

                    for (int i = 0; i < _smokePuffs.Count; i++)
                    {
                        var s = _smokePuffs[i];
                        double norm = s.Life / s.MaxLife;
                        byte a = ClampByte((int)((1.0 - norm) * 68.0 * Math.Sin(Math.Min(1.0, norm * 4.0) * Math.PI * 0.5)));
                        if (a <= 3) continue;
                        var sb = new RadialGradientBrush(
                            System.Windows.Media.Color.FromArgb(a, 236, 244, 252),
                            System.Windows.Media.Color.FromArgb(0, 236, 244, 252));
                        sb.Freeze();
                        dc.DrawEllipse(sb, null, new System.Windows.Point(s.X, s.Y), s.Radius * 1.45, s.Radius * 1.25);
                    }
                }
                else if (_sceneVariant == DesktopSceneVariant.PavilionHills && _landmarkXCache > 10.0)
                {
                    double pulse = 0.72 + 0.28 * Math.Sin(_time * 1.8);
                    var glow = new RadialGradientBrush(
                        System.Windows.Media.Color.FromArgb(ClampByte((int)(96 * pulse)), pal.AccentGlow.R, pal.AccentGlow.G, pal.AccentGlow.B),
                        System.Windows.Media.Color.FromArgb(0, pal.AccentGlow.R, pal.AccentGlow.G, pal.AccentGlow.B));
                    glow.Freeze();
                    dc.DrawEllipse(glow, null, new System.Windows.Point(_landmarkXCache, _landmarkYCache), 42.0, 30.0);
                }
                else if (_sceneVariant == DesktopSceneVariant.CoastalLighthouse && _landmarkXCache > 10.0)
                {
                    // 3-layer soft volumetric rotating lighthouse beam
                    double rawWave = Math.Sin(_time * 0.42);
                    double sweepAngle = rawWave * 0.78;
                    double beamLen = w * 0.64;
                    double bx = _landmarkXCache - Math.Cos(sweepAngle * 0.35) * beamLen;
                    double by = _landmarkYCache + Math.Sin(sweepAngle) * (beamLen * 0.34);

                    for (int layer = 0; layer < 3; layer++)
                    {
                        double spreadHalf = 34.0 + layer * 32.0;
                        byte rootA = (byte)(layer == 0 ? 64 : (layer == 1 ? 34 : 16));
                        var beamFig = new PathFigure { StartPoint = new System.Windows.Point(_landmarkXCache, _landmarkYCache), IsClosed = true };
                        beamFig.Segments.Add(new LineSegment(new System.Windows.Point(bx, by - spreadHalf), false));
                        beamFig.Segments.Add(new LineSegment(new System.Windows.Point(bx, by + spreadHalf), false));
                        var beamGeo = new PathGeometry(new[] { beamFig });
                        beamGeo.Freeze();

                        var beamBrush = new System.Windows.Media.LinearGradientBrush(
                            System.Windows.Media.Color.FromArgb(rootA, pal.AccentGlow.R, pal.AccentGlow.G, pal.AccentGlow.B),
                            System.Windows.Media.Color.FromArgb(0, pal.AccentGlow.R, pal.AccentGlow.G, pal.AccentGlow.B),
                            new System.Windows.Point(1.0, 0.5),
                            new System.Windows.Point(0.0, 0.5));
                        beamBrush.Freeze();
                        dc.DrawGeometry(beamBrush, null, beamGeo);
                    }

                    double haloPulse = 0.75 + 0.25 * Math.Sin(_time * 2.2);
                    var bulb = new RadialGradientBrush(
                        System.Windows.Media.Color.FromArgb(ClampByte((int)(125 * haloPulse)), pal.AccentGlow.R, pal.AccentGlow.G, pal.AccentGlow.B),
                        System.Windows.Media.Color.FromArgb(0, pal.AccentGlow.R, pal.AccentGlow.G, pal.AccentGlow.B));
                    bulb.Freeze();
                    dc.DrawEllipse(bulb, null, new System.Windows.Point(_landmarkXCache, _landmarkYCache), 38.0, 38.0);
                }

                // Soft feathered water glints + ripples for Lakeside and Coastal variants
                if (_sceneVariant == DesktopSceneVariant.LakesideReflection || _sceneVariant == DesktopSceneVariant.CoastalLighthouse)
                {
                    if (_sceneVariant == DesktopSceneVariant.LakesideReflection && _landmarkXCache > 10.0)
                    {
                        double lPulse = 0.75 + 0.25 * Math.Sin(_time * 2.0);
                        var pierGlow = new RadialGradientBrush(
                            System.Windows.Media.Color.FromArgb(ClampByte((int)(78 * lPulse)), pal.AccentGlow.R, pal.AccentGlow.G, pal.AccentGlow.B),
                            System.Windows.Media.Color.FromArgb(0, pal.AccentGlow.R, pal.AccentGlow.G, pal.AccentGlow.B));
                        pierGlow.Freeze();
                        dc.DrawEllipse(pierGlow, null, new System.Windows.Point(_landmarkXCache, _landmarkYCache), 30.0, 20.0);
                        dc.DrawEllipse(pierGlow, null, new System.Windows.Point(_landmarkXCache, _landmarkYCache + 34.0), 18.0, 9.0);
                    }

                    double waterBot = h - _taskbarMarginBottom - 10.0;
                    if (waterBot > _waterTopYCache + 12.0)
                    {
                        for (int g = 0; g < 12; g++)
                        {
                            double t = (g + 0.5) / 12.0;
                            double gy = _waterTopYCache + 8.0 + t * (waterBot - _waterTopYCache - 14.0);
                            double spread = 12.0 + t * 52.0;
                            double gx = _celXCache + Math.Sin(_time * (1.1 + g * 0.16) + g) * spread;
                            double rx = 16.0 + t * 18.0 + Math.Cos(_time * 0.9 + g) * 6.0;
                            double ry = 2.0 + t * 2.2;
                            byte ga = ClampByte((int)((0.40 + 0.48 * Math.Sin(_time * 1.7 + g * 1.3)) * 78.0));
                            var gb = new RadialGradientBrush(
                                System.Windows.Media.Color.FromArgb(ga, pal.CelestialCore.R, pal.CelestialCore.G, pal.CelestialCore.B),
                                System.Windows.Media.Color.FromArgb(0, pal.CelestialCore.R, pal.CelestialCore.G, pal.CelestialCore.B));
                            gb.Freeze();
                            dc.DrawEllipse(gb, null, new System.Windows.Point(gx, gy), rx, ry);
                        }

                        for (int i = 0; i < _waterRipples.Count; i++)
                        {
                            var r = _waterRipples[i];
                            double pNorm = r.Life / r.MaxLife;
                            double rad = r.Radius + pNorm * r.MaxRadius;
                            byte ra = ClampByte((int)((1.0 - pNorm) * 75.0));
                            if (ra <= 4) continue;
                            var rp = new System.Windows.Media.Pen(
                                new SolidColorBrush(System.Windows.Media.Color.FromArgb(ra, pal.AccentGlow.R, pal.AccentGlow.G, pal.AccentGlow.B)),
                                0.95);
                            rp.Freeze();
                            dc.DrawEllipse(null, rp, new System.Windows.Point(r.X, r.Y), rad, rad * 0.26);
                        }
                    }
                }
            }
        }
    }
}
