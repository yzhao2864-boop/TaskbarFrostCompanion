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

        private RenderTargetBitmap _backdropCache;
        private VisualTheme _cachedBackdropTheme = (VisualTheme)(-1);
        private DesktopBackdropStyle _cachedBackdropStyle = (DesktopBackdropStyle)(-1);
        private int _cachedPixelW = 0;
        private int _cachedPixelH = 0;

        private readonly List<BgStar> _bgStars = new List<BgStar>();
        private readonly List<SmokePuff> _smokePuffs = new List<SmokePuff>();
        private readonly List<DriftingCloud> _clouds = new List<DriftingCloud>();
        private double _smokeSpawnTimer = 0.0;
        private double _cabinXCache = 0.0;
        private double _cabinChimneyYCache = 0.0;

        private void InvalidateBackdropCache()
        {
            _backdropCache = null;
            _cachedBackdropTheme = (VisualTheme)(-1);
        }

        private void InitBackgroundMotion()
        {
            _bgStars.Clear();
            for (int i = 0; i < 64; i++)
            {
                _bgStars.Add(new BgStar
                {
                    XNorm = 0.02 + _rng.NextDouble() * 0.96,
                    YNorm = 0.03 + _rng.NextDouble() * 0.56,
                    Size = 0.8 + _rng.NextDouble() * 1.6,
                    Phase = _rng.NextDouble() * Math.PI * 2.0,
                    Speed = 0.8 + _rng.NextDouble() * 1.9
                });
            }

            _clouds.Clear();
            for (int i = 0; i < 5; i++)
            {
                _clouds.Add(new DriftingCloud
                {
                    X = _rng.NextDouble() * Math.Max(800.0, _logicalW),
                    YNorm = 0.10 + i * 0.065 + _rng.NextDouble() * 0.03,
                    Width = 140.0 + _rng.NextDouble() * 160.0,
                    Height = 28.0 + _rng.NextDouble() * 20.0,
                    Speed = 4.0 + _rng.NextDouble() * 6.5,
                    Alpha = (byte)(18 + _rng.Next(22))
                });
            }
            _smokePuffs.Clear();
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
                    p.AuroraA = System.Windows.Media.Color.FromArgb(85, 76, 240, 185);
                    p.AuroraB = System.Windows.Media.Color.FromArgb(72, 130, 128, 248);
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
                    p.AuroraA = System.Windows.Media.Color.FromArgb(52, 118, 168, 255);
                    p.AuroraB = System.Windows.Media.Color.FromArgb(46, 178, 132, 248);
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
                    p.IsNight = false; p.HasAurora = false; p.HasSnowGround = false; p.HasMoon = true;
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
                    p.AuroraA = System.Windows.Media.Color.FromArgb(65, 130, 226, 255);
                    p.AuroraB = System.Windows.Media.Color.FromArgb(68, 240, 152, 226);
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
                    p.IsNight = false; p.HasAurora = false; p.HasSnowGround = false; p.HasMoon = true;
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
            int pw = Math.Max(1, (int)Math.Round(w * _dpiScaleX));
            int ph = Math.Max(1, (int)Math.Round(h * _dpiScaleY));

            if (_backdropCache != null &&
                _cachedBackdropTheme == _theme &&
                _cachedBackdropStyle == _backdropStyle &&
                _cachedPixelW == pw &&
                _cachedPixelH == ph)
            {
                return;
            }

            _cachedBackdropTheme = _theme;
            _cachedBackdropStyle = _backdropStyle;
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

            var bmp = new RenderTargetBitmap(pw, ph, 96.0 * _dpiScaleX, 96.0 * _dpiScaleY, PixelFormats.Pbgra32);
            bmp.Render(dv);
            bmp.Freeze();
            _backdropCache = bmp;
        }

        private bool TryDrawOriginalWallpaper(DrawingContext dc, double w, double h)
        {
            // With AllowsTransparency = true inside Progman, drawing a soft translucent wash + vignette
            // preserves ANY Windows wallpaper (including Spotlight/slideshow) right behind desktop icons!
            var pal = GetBackdropPalette(_theme);
            var wash = new SolidColorBrush(System.Windows.Media.Color.FromArgb(26, pal.SkyMid.R, pal.SkyMid.G, pal.SkyMid.B));
            wash.Freeze();
            dc.DrawRectangle(wash, null, new Rect(0, 0, w, h));

            var topVignette = new System.Windows.Media.LinearGradientBrush(
                System.Windows.Media.Color.FromArgb(72, 8, 12, 24),
                System.Windows.Media.Color.FromArgb(0, 8, 12, 24),
                new System.Windows.Point(0, 0),
                new System.Windows.Point(0, 1));
            topVignette.Freeze();
            dc.DrawRectangle(topVignette, null, new Rect(0, 0, w, h * 0.22));

            var botVignette = new System.Windows.Media.LinearGradientBrush(
                System.Windows.Media.Color.FromArgb(0, 8, 12, 24),
                System.Windows.Media.Color.FromArgb(78, 8, 12, 24),
                new System.Windows.Point(0, 0),
                new System.Windows.Point(0, 1));
            botVignette.Freeze();
            dc.DrawRectangle(botVignette, null, new Rect(0, h * 0.72, w, h * 0.28));

            _cabinXCache = w * 0.80;
            _cabinChimneyYCache = h - _taskbarMarginBottom - 56.0;
            return true;
        }

        private void DrawScenicBackdrop(DrawingContext dc, double w, double h)
        {
            var pal = GetBackdropPalette(_theme);

            // 4-stop painterly sky gradient
            var skyBrush = new System.Windows.Media.LinearGradientBrush();
            skyBrush.StartPoint = new System.Windows.Point(0.5, 0.0);
            skyBrush.EndPoint = new System.Windows.Point(0.5, 1.0);
            skyBrush.GradientStops.Add(new GradientStop(pal.SkyTop, 0.0));
            skyBrush.GradientStops.Add(new GradientStop(pal.SkyMid, 0.36));
            skyBrush.GradientStops.Add(new GradientStop(pal.SkyLow, 0.68));
            skyBrush.GradientStops.Add(new GradientStop(pal.Horizon, 0.88));
            skyBrush.Freeze();
            dc.DrawRectangle(skyBrush, null, new Rect(0, 0, w, h));

            // Celestial glow (Moon or Sun) placed cleanly on upper-right area
            double celX = pal.HasMoon ? w * 0.76 : w * 0.68;
            double celY = pal.HasMoon ? h * 0.20 : h * 0.28;
            double haloR = pal.HasMoon ? Math.Min(w, h) * 0.16 : Math.Min(w, h) * 0.24;

            var haloBrush = new RadialGradientBrush(
                pal.CelestialHalo,
                System.Windows.Media.Color.FromArgb(0, pal.CelestialHalo.R, pal.CelestialHalo.G, pal.CelestialHalo.B));
            haloBrush.Freeze();
            dc.DrawEllipse(haloBrush, null, new System.Windows.Point(celX, celY), haloR, haloR);

            double discR = pal.HasMoon ? 24.0 : 32.0;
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

            // Layered far mountains
            DrawMountainBand(dc, w, h, groundBaseY - h * 0.26, h * 0.11, 5, 0.7, pal.FarMountain, 185);
            DrawMountainBand(dc, w, h, groundBaseY - h * 0.18, h * 0.085, 6, 1.9, pal.MidMountain, 215);
            DrawMountainBand(dc, w, h, groundBaseY - h * 0.11, h * 0.055, 7, 3.1, pal.NearHill, 235);

            // Soft horizon mist glow
            var mistBrush = new System.Windows.Media.LinearGradientBrush(
                System.Windows.Media.Color.FromArgb(0, pal.Horizon.R, pal.Horizon.G, pal.Horizon.B),
                System.Windows.Media.Color.FromArgb(72, pal.Horizon.R, pal.Horizon.G, pal.Horizon.B),
                new System.Windows.Point(0, 0),
                new System.Windows.Point(0, 1));
            mistBrush.Freeze();
            dc.DrawRectangle(mistBrush, null, new Rect(0, groundBaseY - h * 0.18, w, h * 0.16));

            // Distant pine / hillside silhouette ridge
            DrawDistantTreeline(dc, w, groundBaseY - 26.0, pal.TreeShadow);

            // Rolling foreground meadow / snowbank along the lower edge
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

            // Cozy cabin tucked neatly on the lower-right ridge (clear of left-side desktop icons)
            DrawCozyCabin(dc, w * 0.81, groundBaseY - 28.0, pal);
        }

        private static void DrawMountainBand(
            DrawingContext dc, double w, double h, double baseY, double amp, int peaks, double phase,
            System.Windows.Media.Color fillColor, byte alpha)
        {
            var fig = new PathFigure { StartPoint = new System.Windows.Point(0, h), IsClosed = true };
            fig.Segments.Add(new LineSegment(new System.Windows.Point(0, baseY), false));
            int steps = 72;
            for (int i = 1; i <= steps; i++)
            {
                double t = (double)i / steps;
                double x = t * w;
                double y = baseY
                    - Math.Abs(Math.Sin(t * Math.PI * peaks + phase)) * amp
                    - Math.Sin(t * Math.PI * (peaks * 0.5 + 1.0) + phase * 1.7) * (amp * 0.35);
                fig.Segments.Add(new LineSegment(new System.Windows.Point(x, y), false));
            }
            fig.Segments.Add(new LineSegment(new System.Windows.Point(w, h), false));
            var geo = new PathGeometry(new[] { fig });
            geo.Freeze();

            var brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(alpha, fillColor.R, fillColor.G, fillColor.B));
            brush.Freeze();
            dc.DrawGeometry(brush, null, geo);
        }

        private static void DrawDistantTreeline(DrawingContext dc, double w, double baseY, System.Windows.Media.Color treeCol)
        {
            var fig = new PathFigure { StartPoint = new System.Windows.Point(0, baseY + 34.0), IsClosed = true };
            fig.Segments.Add(new LineSegment(new System.Windows.Point(0, baseY + 6.0), false));
            double x = 0.0;
            int idx = 0;
            while (x < w + 24.0)
            {
                double step = 11.0 + (idx % 3) * 5.0;
                double tipH = 10.0 + ((idx * 17) % 19);
                double ridgeY = baseY - Math.Sin(x * 0.004) * 8.0;
                fig.Segments.Add(new LineSegment(new System.Windows.Point(x + step * 0.5, ridgeY - tipH), false));
                fig.Segments.Add(new LineSegment(new System.Windows.Point(x + step, ridgeY + 4.0), false));
                x += step;
                idx++;
            }
            fig.Segments.Add(new LineSegment(new System.Windows.Point(w, baseY + 34.0), false));
            var geo = new PathGeometry(new[] { fig });
            geo.Freeze();

            var brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(205, treeCol.R, treeCol.G, treeCol.B));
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

            // Warm snow/ground ambient splash around cottage
            var warmGround = new RadialGradientBrush(
                System.Windows.Media.Color.FromArgb(95, 255, 206, 118),
                System.Windows.Media.Color.FromArgb(0, 255, 192, 92));
            warmGround.Freeze();
            dc.DrawEllipse(warmGround, null, new System.Windows.Point(cx, groundY + 4.0), 68.0, 22.0);

            // Stone chimney
            var chimBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(86, 72, 74));
            chimBrush.Freeze();
            dc.DrawRectangle(chimBrush, null, new Rect(cx + 12.0, groundY - 46.0, 8.5, 22.0));

            // Wooden cabin walls
            var wallBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(94, 64, 48));
            wallBrush.Freeze();
            dc.DrawRoundedRectangle(wallBrush, null, new Rect(left, top, cabW, cabH), 2.0, 2.0);

            // Pitched roof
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

            // Door
            var doorBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(68, 42, 30));
            doorBrush.Freeze();
            dc.DrawRoundedRectangle(doorBrush, null, new Rect(cx - 5.0, groundY - 16.0, 10.0, 16.0), 1.5, 1.5);

            // Glowing golden windows
            var winBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 222, 132));
            winBrush.Freeze();
            var winFrame = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(120, 74, 42)), 1.0);
            winFrame.Freeze();
            var w1 = new Rect(left + 7.0, top + 9.0, 10.0, 9.0);
            var w2 = new Rect(left + cabW - 17.0, top + 9.0, 10.0, 9.0);
            dc.DrawRectangle(winBrush, winFrame, w1);
            dc.DrawRectangle(winBrush, winFrame, w2);
        }

        private void UpdateAtmosphereSimulation(double dt)
        {
            for (int i = 0; i < _clouds.Count; i++)
            {
                var c = _clouds[i];
                c.X += c.Speed * dt;
                if (c.X - c.Width > _logicalW + 60.0) c.X = -c.Width - 60.0;
                _clouds[i] = c;
            }

            if (_backdropStyle == DesktopBackdropStyle.ScenicSeasonal)
            {
                _smokeSpawnTimer -= dt;
                if (_smokeSpawnTimer <= 0.0)
                {
                    _smokeSpawnTimer = 0.55 + _rng.NextDouble() * 0.45;
                    double sx = _cabinXCache > 10.0 ? (_cabinXCache + 16.0) : (_logicalW * 0.81 + 16.0);
                    double sy = _cabinChimneyYCache > 10.0 ? _cabinChimneyYCache : (_logicalH - _taskbarMarginBottom - 74.0);
                    _smokePuffs.Add(new SmokePuff
                    {
                        X = sx + (_rng.NextDouble() - 0.5) * 3.0,
                        Y = sy - 2.0,
                        Vx = 4.0 + _rng.NextDouble() * 5.0,
                        Vy = -(14.0 + _rng.NextDouble() * 8.0),
                        Radius = 3.2 + _rng.NextDouble() * 1.8,
                        Life = 0.0,
                        MaxLife = 3.6 + _rng.NextDouble() * 1.4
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
                s.X += (s.Vx + _windForce * 0.35) * dt;
                s.Y += s.Vy * dt;
                s.Radius += 3.2 * dt;
                _smokePuffs[i] = s;
            }
        }

        private void DrawLiveAtmosphere(DrawingContext dc, double w, double h)
        {
            var pal = GetBackdropPalette(_theme);

            // Aurora Borealis undulating silk ribbons (only in Scenic mode to keep original wallpaper clean)
            if (pal.HasAurora && _backdropStyle == DesktopBackdropStyle.ScenicSeasonal)
            {
                for (int band = 0; band < 3; band++)
                {
                    double phase = _time * (0.28 + band * 0.09) + band * 2.1;
                    double baseY = h * (0.14 + band * 0.07);
                    var c1 = (band % 2 == 0) ? pal.AuroraA : pal.AuroraB;
                    var fig = new PathFigure { StartPoint = new System.Windows.Point(0, baseY + 60.0), IsClosed = true };
                    int segs = 12;
                    for (int s = 0; s <= segs; s++)
                    {
                        double t = (double)s / segs;
                        double x = t * w;
                        double y = baseY + Math.Sin(t * 5.2 + phase) * 28.0 + Math.Cos(t * 2.7 - phase * 0.7) * 16.0;
                        fig.Segments.Add(new LineSegment(new System.Windows.Point(x, y - 48.0), false));
                    }
                    for (int s = segs; s >= 0; s--)
                    {
                        double t = (double)s / segs;
                        double x = t * w;
                        double y = baseY + Math.Sin(t * 5.2 + phase) * 28.0 + Math.Cos(t * 2.7 - phase * 0.7) * 16.0;
                        fig.Segments.Add(new LineSegment(new System.Windows.Point(x, y + 48.0), false));
                    }
                    var geo = new PathGeometry(new[] { fig });
                    geo.Freeze();

                    byte a = (byte)(c1.A * (0.45 + 0.25 * Math.Sin(_time * 0.7 + band)));
                    var aurBrush = new System.Windows.Media.LinearGradientBrush(
                        System.Windows.Media.Color.FromArgb(0, c1.R, c1.G, c1.B),
                        System.Windows.Media.Color.FromArgb(a, c1.R, c1.G, c1.B),
                        new System.Windows.Point(0, 1),
                        new System.Windows.Point(0, 0));
                    aurBrush.Freeze();
                    dc.DrawGeometry(aurBrush, null, geo);
                }
            }

            // Twinkling stars
            if (pal.IsNight)
            {
                for (int i = 0; i < _bgStars.Count; i++)
                {
                    var st = _bgStars[i];
                    double tw = 0.35 + 0.65 * (0.5 + 0.5 * Math.Sin(_time * st.Speed + st.Phase));
                    byte a = ClampByte((int)(tw * (_backdropStyle == DesktopBackdropStyle.ScenicSeasonal ? 220 : 165)));
                    if (a < 18) continue;
                    var sb = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, 245, 250, 255));
                    sb.Freeze();
                    dc.DrawEllipse(sb, null, new System.Windows.Point(st.XNorm * w, st.YNorm * h), st.Size, st.Size);
                }
            }

            // Soft drifting clouds (in daytime / rain scenic modes)
            if (!pal.IsNight && _backdropStyle == DesktopBackdropStyle.ScenicSeasonal)
            {
                for (int i = 0; i < _clouds.Count; i++)
                {
                    var c = _clouds[i];
                    var cb = new SolidColorBrush(System.Windows.Media.Color.FromArgb(c.Alpha, 255, 252, 248));
                    cb.Freeze();
                    double cy = c.YNorm * h;
                    dc.DrawEllipse(cb, null, new System.Windows.Point(c.X, cy), c.Width * 0.5, c.Height * 0.5);
                    dc.DrawEllipse(cb, null, new System.Windows.Point(c.X - c.Width * 0.25, cy + 4.0), c.Width * 0.32, c.Height * 0.42);
                    dc.DrawEllipse(cb, null, new System.Windows.Point(c.X + c.Width * 0.24, cy + 3.0), c.Width * 0.34, c.Height * 0.44);
                }
            }

            // Cozy cabin breathing window aura + chimney smoke
            if (_backdropStyle == DesktopBackdropStyle.ScenicSeasonal && _cabinXCache > 10.0)
            {
                double pulse = 0.72 + 0.28 * Math.Sin(_time * 1.9);
                var glow = new RadialGradientBrush(
                    System.Windows.Media.Color.FromArgb(ClampByte((int)(78 * pulse)), 255, 212, 118),
                    System.Windows.Media.Color.FromArgb(0, 255, 198, 92));
                glow.Freeze();
                dc.DrawEllipse(glow, null, new System.Windows.Point(_cabinXCache, _cabinChimneyYCache + 26.0), 42.0, 24.0);

                for (int i = 0; i < _smokePuffs.Count; i++)
                {
                    var s = _smokePuffs[i];
                    double norm = s.Life / s.MaxLife;
                    byte a = ClampByte((int)((1.0 - norm) * 78.0));
                    if (a <= 4) continue;
                    var sb = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, 236, 244, 252));
                    sb.Freeze();
                    dc.DrawEllipse(sb, null, new System.Windows.Point(s.X, s.Y), s.Radius, s.Radius * 0.85);
                }
            }
        }
    }
}