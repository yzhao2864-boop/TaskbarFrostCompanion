using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace TaskbarFrostEffect
{
    public partial class DesktopWallpaperWindow : Window
    {
        private enum SeasonFamily
        {
            Winter,
            Spring,
            Summer,
            Autumn,
            Rain
        }

        private struct DepthParticle
        {
            public double X;
            public double Y;
            public double Vx;
            public double Vy;
            public int Depth;
            public double Size;
            public double Phase;
            public double Angle;
            public double Spin;
            public double Tilt;
            public double TiltSpeed;
            public int Kind;
            public double Glint;
        }

        private struct SkyEventState
        {
            public bool Active;
            public double X;
            public double Y;
            public double Dir;
            public double Speed;
            public double Cooldown;
            public double DropTimer;
            public VisualTheme Theme;
        }

        private struct ParachuteGift
        {
            public double X;
            public double Y;
            public double Vy;
            public double Phase;
            public int ColorIdx;
            public int TargetTreeIdx;
        }

        private struct TreeSparkle
        {
            public double X;
            public double Y;
            public double Vx;
            public double Vy;
            public double Life;
            public double MaxLife;
            public double Size;
            public int ColorIdx;
        }

        private struct SideTreeState
        {
            public int Ornaments;
            public double GrowthPulse;
            public double SwayPhase;
            public double AutoGrowTimer;
        }

        private readonly List<DepthParticle> _depthParticles = new List<DepthParticle>();
        private readonly List<ParachuteGift> _gifts = new List<ParachuteGift>();
        private readonly List<TreeSparkle> _sparkles = new List<TreeSparkle>();
        private SkyEventState _skyEvent;
        private readonly SideTreeState[] _sideTrees = new SideTreeState[2];

        private void InitAtmosphereAndParticles()
        {
            InitBackgroundMotion();
            RebalanceParticlesForTheme();

            _sideTrees[0] = new SideTreeState { Ornaments = 3, GrowthPulse = 0.0, SwayPhase = 0.4, AutoGrowTimer = 11.0 };
            _sideTrees[1] = new SideTreeState { Ornaments = 4, GrowthPulse = 0.0, SwayPhase = 1.8, AutoGrowTimer = 15.0 };

            _skyEvent = new SkyEventState
            {
                Active = false,
                Cooldown = 4.5,
                Theme = _theme
            };
        }

        private void ResetSkyEventForTheme()
        {
            _skyEvent.Active = false;
            _skyEvent.Cooldown = 2.4;
            _skyEvent.Theme = _theme;
            _gifts.Clear();
            _sparkles.Clear();
        }

        private static SeasonFamily GetSeasonFamily(VisualTheme theme)
        {
            switch (theme)
            {
                case VisualTheme.SpringBlossom:
                case VisualTheme.SakuraMoon:
                case VisualTheme.DawnMist:
                    return SeasonFamily.Spring;
                case VisualTheme.AutumnLeaves:
                case VisualTheme.EmberLantern:
                case VisualTheme.SunsetGlow:
                    return SeasonFamily.Autumn;
                case VisualTheme.RainRipples:
                case VisualTheme.CloudyMist:
                    return SeasonFamily.Rain;
                case VisualTheme.SummerFireflies:
                case VisualTheme.MorningBreeze:
                case VisualTheme.AfternoonSun:
                    return SeasonFamily.Summer;
                default:
                    return SeasonFamily.Winter;
            }
        }

        private static bool IsRisingParticleTheme(VisualTheme theme)
        {
            return theme == VisualTheme.SummerFireflies ||
                   theme == VisualTheme.EmberLantern ||
                   theme == VisualTheme.SunsetGlow ||
                   theme == VisualTheme.MorningBreeze ||
                   theme == VisualTheme.AfternoonSun ||
                   theme == VisualTheme.DawnMist;
        }

        private int GetTargetParticleCount()
        {
            switch (_intensity)
            {
                case EffectIntensity.Subtle: return 72;
                case EffectIntensity.Rich: return 190;
                default: return 128;
            }
        }

        private void RebalanceParticlesForTheme()
        {
            int target = GetTargetParticleCount();
            double w = Math.Max(800.0, _logicalW);
            double h = Math.Max(600.0, _logicalH);

            _depthParticles.Clear();
            for (int i = 0; i < target; i++)
            {
                _depthParticles.Add(CreateDepthParticle(w, h, true));
            }
        }

        private DepthParticle CreateDepthParticle(double w, double h, bool randomY)
        {
            int depthRoll = _rng.Next(100);
            int depth = depthRoll < 38 ? 0 : (depthRoll < 78 ? 1 : 2);
            double scale = depth == 0 ? 0.65 : (depth == 1 ? 1.0 : 1.42);
            bool rising = IsRisingParticleTheme(_theme);

            double vy;
            if (_theme == VisualTheme.RainRipples)
            {
                vy = (185.0 + _rng.NextDouble() * 95.0) * scale;
            }
            else if (_theme == VisualTheme.CloudyMist)
            {
                vy = (5.0 + _rng.NextDouble() * 8.0) * scale;
            }
            else if (rising)
            {
                vy = -(5.0 + _rng.NextDouble() * 12.0) * scale;
            }
            else
            {
                vy = (19.0 + _rng.NextDouble() * 22.0) * scale;
            }

            return new DepthParticle
            {
                X = _rng.NextDouble() * w,
                Y = randomY ? (_rng.NextDouble() * h) : (rising ? (h - _taskbarMarginBottom - _rng.NextDouble() * 44.0) : -12.0),
                Vx = (_rng.NextDouble() - 0.5) * 14.0 * scale,
                Vy = vy,
                Depth = depth,
                Size = (2.1 + _rng.NextDouble() * 2.5) * scale,
                Phase = _rng.NextDouble() * Math.PI * 2.0,
                Angle = _rng.NextDouble() * 360.0,
                Spin = (_rng.NextDouble() - 0.5) * 52.0,
                Tilt = _rng.NextDouble() * Math.PI * 2.0,
                TiltSpeed = 1.6 + _rng.NextDouble() * 2.3,
                Kind = _rng.Next(4),
                Glint = 0.0
            };
        }

        private void SpawnSkyEvent(bool immediate)
        {
            double w = Math.Max(800.0, _logicalW);
            double h = Math.Max(600.0, _logicalH);
            double dir = (_rng.Next(2) == 0) ? 1.0 : -1.0;

            _skyEvent.Active = true;
            _skyEvent.Dir = dir;
            _skyEvent.Theme = _theme;
            _skyEvent.DropTimer = immediate ? 0.8 : 1.8;

            bool isMeteor = (_theme == VisualTheme.StarryNight || _theme == VisualTheme.MidnightAurora || _theme == VisualTheme.PrismShimmer);
            bool isLantern = (_theme == VisualTheme.EmberLantern || _theme == VisualTheme.SunsetGlow);

            if (isMeteor)
            {
                _skyEvent.X = (dir > 0) ? -80.0 : (w + 80.0);
                _skyEvent.Y = h * (0.07 + _rng.NextDouble() * 0.14);
                _skyEvent.Speed = (dir > 0 ? 1.0 : -1.0) * (250.0 + _rng.NextDouble() * 65.0);
            }
            else if (isLantern)
            {
                _skyEvent.X = (dir > 0) ? (w * 0.18) : (w * 0.82);
                _skyEvent.Y = h * 0.48;
                _skyEvent.Speed = (dir > 0 ? 1.0 : -1.0) * (22.0 + _rng.NextDouble() * 12.0);
            }
            else
            {
                _skyEvent.X = (dir > 0) ? -140.0 : (w + 140.0);
                _skyEvent.Y = h * (0.12 + _rng.NextDouble() * 0.13);
                _skyEvent.Speed = (dir > 0 ? 1.0 : -1.0) * (68.0 + _rng.NextDouble() * 24.0);
            }
        }

        private void UpdateSceneSimulation(double dt)
        {
            UpdateAtmosphereSimulation(dt);
            UpdateDepthParticles(dt);
            UpdateSkyEvent(dt);
            UpdateParachuteGifts(dt);
            UpdateSideTrees(dt);
            UpdateSparkles(dt);
        }

        private void UpdateDepthParticles(double dt)
        {
            double w = Math.Max(800.0, _logicalW);
            double h = Math.Max(600.0, _logicalH);
            double floorY = h - _taskbarMarginBottom - 2.0;
            bool rising = IsRisingParticleTheme(_theme);
            double damp = Math.Min(1.0, dt * 2.2);

            for (int i = 0; i < _depthParticles.Count; i++)
            {
                var p = _depthParticles[i];
                double depthWindMul = p.Depth == 0 ? 0.45 : (p.Depth == 1 ? 0.95 : 1.35);

                // Smooth spatial wind eddy field
                double eddyX = Math.Sin(p.Y * 0.012 + _time * 0.9 + p.Phase) * (14.0 + p.Depth * 6.0)
                             + Math.Cos(p.X * 0.008 - _time * 0.7) * 9.0;

                if (_theme == VisualTheme.RainRipples)
                {
                    double targetVx = _windForce * 2.0 * depthWindMul + 32.0;
                    p.Vx += (targetVx - p.Vx) * damp;
                    p.X += p.Vx * dt;
                    p.Y += (185.0 + p.Depth * 78.0) * dt;
                }
                else if (_theme == VisualTheme.CloudyMist)
                {
                    double targetVx = 16.0 + _windForce * 1.2 * depthWindMul + eddyX * 0.5;
                    p.Vx += (targetVx - p.Vx) * damp;
                    p.X += p.Vx * dt;
                    p.Y += (Math.Sin(_time * 0.8 + p.Phase) * 7.0 + Math.Abs(p.Vy) * 0.35) * dt;
                }
                else if (rising)
                {
                    double targetVx = _windForce * 0.52 + eddyX * 0.95;
                    p.Vx += (targetVx - p.Vx) * damp;
                    p.X += p.Vx * dt;
                    p.Y += (Math.Cos(_time * 1.05 + p.Phase * 1.3) * 8.0 + p.Vy) * dt;
                    p.Tilt += p.TiltSpeed * dt;
                }
                else
                {
                    double targetVx = _windForce * depthWindMul + eddyX;
                    p.Vx += (targetVx - p.Vx) * damp;
                    p.X += p.Vx * dt;
                    p.Y += Math.Abs(p.Vy) * dt;
                    p.Angle += (p.Spin + eddyX * 0.65) * dt;
                    p.Tilt += p.TiltSpeed * dt;
                }

                if (p.Glint > 0.0) p.Glint = Math.Max(0.0, p.Glint - dt * 1.4);
                else if (p.Y >= floorY - 12.0 && GetSeasonFamily(_theme) == SeasonFamily.Winter && _rng.NextDouble() < 0.04)
                {
                    p.Glint = 1.0;
                }

                if (p.X < -24.0) p.X = w + 20.0;
                if (p.X > w + 24.0) p.X = -20.0;

                if (rising)
                {
                    if (p.Y < 32.0 || p.Y > floorY)
                    {
                        p = CreateDepthParticle(w, h, false);
                        p.Y = floorY - 14.0 - _rng.NextDouble() * (h * 0.45);
                    }
                }
                else if (p.Y > floorY + 6.0)
                {
                    p = CreateDepthParticle(w, h, false);
                }

                _depthParticles[i] = p;
            }
        }

        private void UpdateSkyEvent(double dt)
        {
            double w = Math.Max(800.0, _logicalW);
            double h = Math.Max(600.0, _logicalH);
            if (!_skyEvent.Active)
            {
                _skyEvent.Cooldown -= dt;
                if (_skyEvent.Cooldown <= 0.0)
                {
                    SpawnSkyEvent(false);
                }
                return;
            }

            _skyEvent.X += _skyEvent.Speed * dt;
            if (_skyEvent.Theme == VisualTheme.StarryNight ||
                _skyEvent.Theme == VisualTheme.MidnightAurora ||
                _skyEvent.Theme == VisualTheme.PrismShimmer)
            {
                _skyEvent.Y += 76.0 * dt;
            }
            else if (_skyEvent.Theme == VisualTheme.EmberLantern ||
                     _skyEvent.Theme == VisualTheme.SunsetGlow)
            {
                _skyEvent.Y -= 14.0 * dt;
            }

            _skyEvent.DropTimer -= dt;
            if (_skyEvent.DropTimer <= 0.0 && _skyEvent.X > 90.0 && _skyEvent.X < w - 90.0)
            {
                _skyEvent.DropTimer = 2.6 + _rng.NextDouble() * 2.2;
                if (_skyEvent.Theme == VisualTheme.WinterFrost &&
                    (_sceneVariant == DesktopSceneVariant.AlpineCabin || _sceneVariant == DesktopSceneVariant.PavilionHills) &&
                    _gifts.Count < 8)
                {
                    int targetTree = (_skyEvent.X < w * 0.5) ? 0 : 1;
                    _gifts.Add(new ParachuteGift
                    {
                        X = _skyEvent.X,
                        Y = _skyEvent.Y + 12.0,
                        Vy = 34.0 + _rng.NextDouble() * 12.0,
                        Phase = _rng.NextDouble() * 6.28,
                        ColorIdx = _rng.Next(4),
                        TargetTreeIdx = targetTree
                    });
                }
                else if (_sparkles.Count < 45)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        _sparkles.Add(new TreeSparkle
                        {
                            X = _skyEvent.X + (_rng.NextDouble() - 0.5) * 18.0,
                            Y = _skyEvent.Y + (_rng.NextDouble() - 0.5) * 10.0,
                            Vx = (_rng.NextDouble() - 0.5) * 20.0,
                            Vy = 8.0 + _rng.NextDouble() * 18.0,
                            Life = 0.0,
                            MaxLife = 1.3 + _rng.NextDouble() * 0.9,
                            Size = 2.2 + _rng.NextDouble() * 1.8,
                            ColorIdx = _rng.Next(4)
                        });
                    }
                }
            }

            bool offHorizontal = (_skyEvent.Dir > 0 && _skyEvent.X > w + 180.0) || (_skyEvent.Dir < 0 && _skyEvent.X < -180.0);
            bool offVertical = (_skyEvent.Y < -140.0 || _skyEvent.Y > h * 0.72);
            if (offHorizontal || offVertical)
            {
                _skyEvent.Active = false;
                _skyEvent.Cooldown = 20.0 + _rng.NextDouble() * 14.0;
            }
        }

        private void UpdateParachuteGifts(double dt)
        {
            double w = Math.Max(800.0, _logicalW);
            double floorY = Math.Max(300.0, _logicalH) - _taskbarMarginBottom - 10.0;

            for (int i = _gifts.Count - 1; i >= 0; i--)
            {
                var g = _gifts[i];
                double targetX = g.TargetTreeIdx == 0 ? 58.0 : (w - 68.0);
                double pull = (targetX - g.X) * 0.22;
                g.X += (pull + Math.Sin(_time * 2.2 + g.Phase) * 16.0) * dt;
                g.Y += g.Vy * dt;

                if (g.Y >= floorY - 36.0)
                {
                    int ti = g.TargetTreeIdx;
                    IncrementTreeGrowth(ti, g.X, g.Y);
                    _gifts.RemoveAt(i);
                    continue;
                }
                _gifts[i] = g;
            }
        }

        private void IncrementTreeGrowth(int idx, double burstX, double burstY)
        {
            if (idx < 0 || idx > 1) return;
            _sideTrees[idx].Ornaments++;
            _sideTrees[idx].GrowthPulse = 1.0;

            for (int k = 0; k < 10; k++)
            {
                _sparkles.Add(new TreeSparkle
                {
                    X = burstX + (_rng.NextDouble() - 0.5) * 18.0,
                    Y = burstY - _rng.NextDouble() * 18.0,
                    Vx = (_rng.NextDouble() - 0.5) * 52.0,
                    Vy = -(22.0 + _rng.NextDouble() * 40.0),
                    Life = 0.0,
                    MaxLife = 0.9 + _rng.NextDouble() * 0.6,
                    Size = 2.4 + _rng.NextDouble() * 2.0,
                    ColorIdx = _rng.Next(4)
                });
            }

            if (_sideTrees[idx].Ornaments > 8)
            {
                _sideTrees[idx].Ornaments = 2;
            }
        }

        private void UpdateSideTrees(double dt)
        {
            double w = Math.Max(800.0, _logicalW);
            double floorY = Math.Max(300.0, _logicalH) - _taskbarMarginBottom - 18.0;

            for (int i = 0; i < 2; i++)
            {
                if (_sideTrees[i].GrowthPulse > 0.0)
                {
                    _sideTrees[i].GrowthPulse = Math.Max(0.0, _sideTrees[i].GrowthPulse - dt * 1.4);
                }
                _sideTrees[i].AutoGrowTimer -= dt;
                if (_sideTrees[i].AutoGrowTimer <= 0.0)
                {
                    _sideTrees[i].AutoGrowTimer = 18.0 + _rng.NextDouble() * 12.0;
                    if (_sceneVariant == DesktopSceneVariant.AlpineCabin || _sceneVariant == DesktopSceneVariant.PavilionHills)
                    {
                        double tx = i == 0 ? 58.0 : (w - 68.0);
                        IncrementTreeGrowth(i, tx, floorY - 40.0);
                    }
                }
            }
        }

        private void UpdateSparkles(double dt)
        {
            for (int i = _sparkles.Count - 1; i >= 0; i--)
            {
                var s = _sparkles[i];
                s.Life += dt;
                if (s.Life >= s.MaxLife)
                {
                    _sparkles.RemoveAt(i);
                    continue;
                }
                s.X += s.Vx * dt;
                s.Y += s.Vy * dt;
                s.Vy += 42.0 * dt;
                _sparkles[i] = s;
            }
        }

        private static void DrawDreamyBokeh(DrawingContext dc, System.Windows.Point pos, double r, System.Windows.Media.Color col, double coreScale)
        {
            var bokeh = new RadialGradientBrush();
            bokeh.GradientStops.Add(new GradientStop(col, 0.0));
            bokeh.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb((byte)(col.A * 0.55), col.R, col.G, col.B), coreScale));
            bokeh.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0, col.R, col.G, col.B), 1.0));
            bokeh.Freeze();
            dc.DrawEllipse(bokeh, null, pos, r, r);
        }

        private void UpdateAndDrawDepthParticles(DrawingContext dc, double w, double h)
        {
            double floorY = h - _taskbarMarginBottom - 2.0;

            for (int i = 0; i < _depthParticles.Count; i++)
            {
                var p = _depthParticles[i];
                double rawBase = (p.Depth == 0 ? 112.0 : (p.Depth == 1 ? 172.0 : 230.0));

                // Soft edge fade near top screen edge & taskbar floor
                double topFade = p.Y < 45.0 ? Math.Max(0.0, Math.Min(1.0, p.Y / 45.0)) : 1.0;
                double botFade = (floorY - p.Y) < 45.0 ? Math.Max(0.0, Math.Min(1.0, (floorY - p.Y) / 45.0)) : 1.0;
                double edgeFade = Math.Min(topFade, botFade);
                byte baseAlpha = ClampByte((int)(rawBase * edgeFade));
                if (baseAlpha <= 6) continue;

                var pos = new System.Windows.Point(p.X, p.Y);

                switch (_theme)
                {
                    case VisualTheme.RainRipples:
                    {
                        double dx = -3.5;
                        double dy = 16.0 + p.Depth * 8.0;
                        var endPos = new System.Windows.Point(p.X + dx, p.Y + dy);
                        var rainBrush = new System.Windows.Media.LinearGradientBrush(
                            System.Windows.Media.Color.FromArgb(0, 198, 232, 255),
                            System.Windows.Media.Color.FromArgb(ClampByte((int)(baseAlpha * 0.55)), 210, 236, 255),
                            new System.Windows.Point(0, 0),
                            new System.Windows.Point(0, 1));
                        rainBrush.Freeze();
                        var pen = new System.Windows.Media.Pen(rainBrush, p.Depth == 2 ? 1.1 : 0.75);
                        pen.StartLineCap = PenLineCap.Round;
                        pen.EndLineCap = PenLineCap.Round;
                        pen.Freeze();
                        dc.DrawLine(pen, pos, endPos);
                        break;
                    }
                    case VisualTheme.CloudyMist:
                    {
                        byte ma = ClampByte((int)(baseAlpha * 0.34));
                        var col = System.Windows.Media.Color.FromArgb(ma, 232, 242, 252);
                        var mh = new RadialGradientBrush(col, System.Windows.Media.Color.FromArgb(0, 232, 242, 252));
                        mh.Freeze();
                        dc.DrawEllipse(mh, null, pos, p.Size * 3.8, p.Size * 1.9);
                        break;
                    }
                    case VisualTheme.SpringBlossom:
                    case VisualTheme.SakuraMoon:
                    {
                        bool isNightSakura = (_theme == VisualTheme.SakuraMoon);
                        var pCol = (p.Kind % 2 == 0)
                            ? System.Windows.Media.Color.FromArgb(baseAlpha, 255, isNightSakura ? (byte)184 : (byte)198, isNightSakura ? (byte)214 : (byte)222)
                            : System.Windows.Media.Color.FromArgb(baseAlpha, 255, 232, 242);
                        DrawDesktopPetal(dc, pos, p.Size * 1.25, p.Angle, p.Tilt, pCol);
                        break;
                    }
                    case VisualTheme.AutumnLeaves:
                    {
                        var lCol = (p.Kind == 0) ? System.Windows.Media.Color.FromArgb(baseAlpha, 245, 186, 82)
                                 : (p.Kind == 1) ? System.Windows.Media.Color.FromArgb(baseAlpha, 226, 112, 68)
                                 : System.Windows.Media.Color.FromArgb(baseAlpha, 248, 152, 74);
                        DrawDesktopLeaf(dc, pos, p.Size * 1.3, p.Angle, p.Tilt, lCol);
                        break;
                    }
                    case VisualTheme.EmberLantern:
                    case VisualTheme.SunsetGlow:
                    {
                        double flicker = 0.55 + 0.45 * Math.Sin(_time * 3.6 + p.Phase);
                        byte ea = ClampByte((int)(baseAlpha * flicker));
                        var col = (_theme == VisualTheme.EmberLantern)
                            ? System.Windows.Media.Color.FromArgb(ea, 255, (byte)(156 + (p.Kind % 3) * 30), 82)
                            : System.Windows.Media.Color.FromArgb(ea, 255, 206, 146);
                        DrawDreamyBokeh(dc, pos, p.Size * 2.2, col, 0.35);
                        break;
                    }
                    case VisualTheme.SummerFireflies:
                    {
                        double glowPulse = 0.40 + 0.60 * Math.Sin(_time * 2.8 + p.Phase);
                        byte fa = ClampByte((int)(baseAlpha * glowPulse));
                        var col = System.Windows.Media.Color.FromArgb(fa, 188, 255, 168);
                        DrawDreamyBokeh(dc, pos, p.Size * 2.6, col, 0.32);
                        break;
                    }
                    case VisualTheme.DawnMist:
                    case VisualTheme.MorningBreeze:
                    case VisualTheme.AfternoonSun:
                    {
                        double pulse = 0.55 + 0.45 * Math.Sin(_time * 1.9 + p.Phase);
                        byte pa = ClampByte((int)(baseAlpha * 0.72 * pulse));
                        var moteCol = (_theme == VisualTheme.DawnMist)
                            ? System.Windows.Media.Color.FromArgb(pa, 255, 214, 198)
                            : System.Windows.Media.Color.FromArgb(pa, 255, 248, 212);
                        DrawDreamyBokeh(dc, pos, p.Size * 2.0, moteCol, 0.34);
                        break;
                    }
                    case VisualTheme.PrismShimmer:
                    {
                        var prismCol = (p.Kind == 0) ? System.Windows.Media.Color.FromArgb(baseAlpha, 152, 232, 255)
                                     : (p.Kind == 1) ? System.Windows.Media.Color.FromArgb(baseAlpha, 246, 176, 236)
                                     : System.Windows.Media.Color.FromArgb(baseAlpha, 214, 210, 255);
                        if (p.Depth == 2 && p.Kind == 0)
                        {
                            DrawCrystalSnowflake(dc, pos, p.Size * 1.4, p.Angle, prismCol);
                        }
                        else
                        {
                            DrawDreamyBokeh(dc, pos, p.Size * 2.1, prismCol, 0.38);
                        }
                        break;
                    }
                    case VisualTheme.MidnightAurora:
                    case VisualTheme.StarryNight:
                    {
                        double tw = 0.5 + 0.5 * Math.Sin(_time * 2.2 + p.Phase);
                        byte sa = ClampByte((int)(baseAlpha * (0.65 + 0.35 * tw)));
                        var col = (_theme == VisualTheme.MidnightAurora)
                            ? System.Windows.Media.Color.FromArgb(sa, 178, 246, 236)
                            : System.Windows.Media.Color.FromArgb(sa, 234, 242, 255);
                        if (p.Depth == 2 && p.Kind == 0)
                        {
                            DrawCrystalSnowflake(dc, pos, p.Size * 1.35, p.Angle, col);
                        }
                        else
                        {
                            DrawDreamyBokeh(dc, pos, p.Size * 1.85, col, 0.36);
                        }
                        break;
                    }
                    case VisualTheme.WinterFrost:
                    default:
                    {
                        var col = p.Glint > 0.05
                            ? System.Windows.Media.Color.FromArgb(baseAlpha, 255, 240, 178)
                            : System.Windows.Media.Color.FromArgb(baseAlpha, 244, 250, 255);

                        if (p.Depth == 2 && p.Kind == 0)
                        {
                            DrawCrystalSnowflake(dc, pos, p.Size * 1.55, p.Angle, col);
                        }
                        else
                        {
                            DrawDreamyBokeh(dc, pos, p.Size * 1.9, col, 0.38);
                        }
                        break;
                    }
                }
            }
        }

        private static void DrawCrystalSnowflake(DrawingContext dc, System.Windows.Point c, double r, double deg, System.Windows.Media.Color col)
        {
            var penBrush = new SolidColorBrush(col);
            penBrush.Freeze();
            var pen = new System.Windows.Media.Pen(penBrush, 1.0);
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
            pen.Freeze();

            double rad = deg * Math.PI / 180.0;
            for (int k = 0; k < 3; k++)
            {
                double a = rad + k * Math.PI / 3.0;
                double dx = Math.Cos(a) * r;
                double dy = Math.Sin(a) * r;
                dc.DrawLine(pen, new System.Windows.Point(c.X - dx, c.Y - dy), new System.Windows.Point(c.X + dx, c.Y + dy));
            }
        }

        private static void DrawDesktopPetal(DrawingContext dc, System.Windows.Point c, double r, double deg, double tilt, System.Windows.Media.Color col)
        {
            double flutterScaleY = 0.35 + 0.65 * Math.Abs(Math.Cos(tilt));
            dc.PushTransform(new RotateTransform(deg, c.X, c.Y));
            dc.PushTransform(new ScaleTransform(1.0, flutterScaleY, c.X, c.Y));
            var fig = new PathFigure { StartPoint = new System.Windows.Point(c.X, c.Y - r), IsClosed = true };
            fig.Segments.Add(new QuadraticBezierSegment(new System.Windows.Point(c.X + r * 0.9, c.Y), new System.Windows.Point(c.X, c.Y + r), false));
            fig.Segments.Add(new QuadraticBezierSegment(new System.Windows.Point(c.X - r * 0.9, c.Y), new System.Windows.Point(c.X, c.Y - r), false));
            var geo = new PathGeometry(new[] { fig });
            geo.Freeze();
            var b = new SolidColorBrush(col);
            b.Freeze();
            dc.DrawGeometry(b, null, geo);
            dc.Pop();
            dc.Pop();
        }

        private static void DrawDesktopLeaf(DrawingContext dc, System.Windows.Point c, double r, double deg, double tilt, System.Windows.Media.Color col)
        {
            double flutterScaleY = 0.35 + 0.65 * Math.Abs(Math.Cos(tilt));
            dc.PushTransform(new RotateTransform(deg, c.X, c.Y));
            dc.PushTransform(new ScaleTransform(1.0, flutterScaleY, c.X, c.Y));
            var fig = new PathFigure { StartPoint = new System.Windows.Point(c.X, c.Y - r * 1.1), IsClosed = true };
            fig.Segments.Add(new LineSegment(new System.Windows.Point(c.X + r * 0.85, c.Y - r * 0.1), false));
            fig.Segments.Add(new LineSegment(new System.Windows.Point(c.X, c.Y + r), false));
            fig.Segments.Add(new LineSegment(new System.Windows.Point(c.X - r * 0.85, c.Y - r * 0.1), false));
            var geo = new PathGeometry(new[] { fig });
            geo.Freeze();
            var b = new SolidColorBrush(col);
            b.Freeze();
            dc.DrawGeometry(b, null, geo);
            dc.Pop();
            dc.Pop();
        }

        private void DrawTopGarland(DrawingContext dc, double w, double h)
        {
            // Corner sakura blossom twigs for SpringBlossom & SakuraMoon
            if (_theme == VisualTheme.SpringBlossom || _theme == VisualTheme.SakuraMoon)
            {
                DrawCornerBlossomBoughs(dc, w);
                return;
            }

            // Keep open, serene skies free of hanging wires & rainbow cartoon bulbs
            bool isCozyCabinLights = (_theme == VisualTheme.WinterFrost && _sceneVariant == DesktopSceneVariant.AlpineCabin);
            bool isEmberFestival = (_theme == VisualTheme.EmberLantern && (_sceneVariant == DesktopSceneVariant.AlpineCabin || _sceneVariant == DesktopSceneVariant.PavilionHills));
            if (!isCozyCabinLights && !isEmberFestival)
            {
                return;
            }

            int swags = Math.Max(4, (int)Math.Round(w / 260.0));
            double spanW = w / swags;
            var wirePen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromArgb(72, 36, 46, 62)), 1.0);
            wirePen.Freeze();

            System.Windows.Media.Color[] bulbPalette = isEmberFestival
                ? new[]
                {
                    System.Windows.Media.Color.FromRgb(255, 196, 108),
                    System.Windows.Media.Color.FromRgb(245, 142, 92),
                    System.Windows.Media.Color.FromRgb(255, 224, 152),
                    System.Windows.Media.Color.FromRgb(255, 178, 102)
                }
                : new[]
                {
                    System.Windows.Media.Color.FromRgb(255, 232, 184),
                    System.Windows.Media.Color.FromRgb(255, 242, 214),
                    System.Windows.Media.Color.FromRgb(236, 246, 255),
                    System.Windows.Media.Color.FromRgb(255, 222, 168)
                };

            int bulbGlobalIdx = 0;
            for (int s = 0; s < swags; s++)
            {
                double x0 = s * spanW;
                double x1 = (s + 1) * spanW;
                double sagY = 22.0 + ((s % 2 == 0) ? 5.0 : 0.0);

                var fig = new PathFigure { StartPoint = new System.Windows.Point(x0, 1.5), IsClosed = false };
                fig.Segments.Add(new QuadraticBezierSegment(
                    new System.Windows.Point((x0 + x1) * 0.5, sagY),
                    new System.Windows.Point(x1, 1.5), true));
                var geo = new PathGeometry(new[] { fig });
                geo.Freeze();
                dc.DrawGeometry(null, wirePen, geo);

                int bulbsPerSwag = 5;
                for (int b = 1; b < bulbsPerSwag; b++)
                {
                    double t = (double)b / bulbsPerSwag;
                    double omt = 1.0 - t;
                    double bx = omt * omt * x0 + 2.0 * omt * t * ((x0 + x1) * 0.5) + t * t * x1;
                    double by = omt * omt * 1.5 + 2.0 * omt * t * sagY + t * t * 1.5;

                    var col = bulbPalette[bulbGlobalIdx % bulbPalette.Length];
                    double glow = 0.55 + 0.45 * Math.Sin(_time * 1.8 + bulbGlobalIdx * 0.8);

                    var halo = new RadialGradientBrush(
                        System.Windows.Media.Color.FromArgb(ClampByte((int)(96 * glow)), col.R, col.G, col.B),
                        System.Windows.Media.Color.FromArgb(0, col.R, col.G, col.B));
                    halo.Freeze();
                    dc.DrawEllipse(halo, null, new System.Windows.Point(bx, by + 4.5), 11.0, 11.0);

                    var core = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(195 * (0.65 + 0.35 * glow))), col.R, col.G, col.B));
                    core.Freeze();
                    if (isEmberFestival)
                    {
                        dc.DrawRoundedRectangle(core, null, new Rect(bx - 3.2, by + 1.5, 6.4, 8.2), 2.5, 2.5);
                    }
                    else
                    {
                        dc.DrawEllipse(core, null, new System.Windows.Point(bx, by + 4.0), 2.6, 3.2);
                    }

                    bulbGlobalIdx++;
                }
            }
        }

        private void DrawCornerBlossomBoughs(DrawingContext dc, double w)
        {
            var pal = GetTimeAdjustedPalette(_theme, _dayProgress);
            var twigPen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromArgb(170, pal.TreeShadow.R, pal.TreeShadow.G, pal.TreeShadow.B)), 2.0);
            twigPen.StartLineCap = PenLineCap.Round;
            twigPen.EndLineCap = PenLineCap.Round;
            twigPen.Freeze();

            double boughSway = Math.Sin(_time * 1.1) * 2.5;

            var b1 = new PathFigure { StartPoint = new System.Windows.Point(0, 18.0), IsClosed = false };
            b1.Segments.Add(new QuadraticBezierSegment(new System.Windows.Point(70.0, 34.0 + boughSway * 0.5), new System.Windows.Point(145.0, 14.0 + boughSway), true));
            var g1 = new PathGeometry(new[] { b1 });
            g1.Freeze();
            dc.DrawGeometry(null, twigPen, g1);

            var b2 = new PathFigure { StartPoint = new System.Windows.Point(w, 22.0), IsClosed = false };
            b2.Segments.Add(new QuadraticBezierSegment(new System.Windows.Point(w - 75.0, 38.0 - boughSway * 0.5), new System.Windows.Point(w - 150.0, 16.0 - boughSway), true));
            var g2 = new PathGeometry(new[] { b2 });
            g2.Freeze();
            dc.DrawGeometry(null, twigPen, g2);

            for (int k = 0; k < 5; k++)
            {
                double sway = Math.Sin(_time * 1.4 + k) * 2.2;
                var pCol = System.Windows.Media.Color.FromArgb(225, 255, (byte)(186 + (k % 2) * 32), 216);
                DrawDesktopPetal(dc, new System.Windows.Point(24.0 + k * 28.0 + sway, 24.0 + (k % 2) * 9.0), 5.2, k * 32.0 + _time * 10.0, _time * 1.2 + k, pCol);
                DrawDesktopPetal(dc, new System.Windows.Point(w - 26.0 - k * 28.0 + sway, 26.0 + (k % 2) * 8.0), 5.0, -k * 28.0 + _time * 9.0, _time * 1.2 - k, pCol);
            }
        }

        private void UpdateAndDrawSkyEvent(DrawingContext dc, double w, double h)
        {
            for (int i = 0; i < _gifts.Count; i++)
            {
                DrawParachuteGift(dc, _gifts[i]);
            }

            if (!_skyEvent.Active) return;

            double x = _skyEvent.X;
            double y = _skyEvent.Y + Math.Sin(_time * 2.1) * 5.0;
            double dir = _skyEvent.Dir;

            switch (_skyEvent.Theme)
            {
                case VisualTheme.WinterFrost:
                    DrawSantaSleighAndReindeer(dc, x, y, dir);
                    break;
                case VisualTheme.MidnightAurora:
                case VisualTheme.StarryNight:
                case VisualTheme.PrismShimmer:
                    DrawMeteorShower(dc, x, _skyEvent.Y, dir);
                    break;
                case VisualTheme.EmberLantern:
                case VisualTheme.SunsetGlow:
                    DrawFloatingSkyLanterns(dc, x, _skyEvent.Y, dir);
                    break;
                case VisualTheme.AutumnLeaves:
                case VisualTheme.AfternoonSun:
                    DrawAutumnSkyGeeseAndLanterns(dc, x, y, dir);
                    break;
                case VisualTheme.SpringBlossom:
                case VisualTheme.SakuraMoon:
                case VisualTheme.MorningBreeze:
                case VisualTheme.DawnMist:
                    DrawSpringKiteAndSwallows(dc, x, y, dir);
                    break;
                case VisualTheme.RainRipples:
                case VisualTheme.CloudyMist:
                    DrawCloudWhale(dc, x, y, dir);
                    break;
                case VisualTheme.SummerFireflies:
                default:
                    DrawSummerMoonBoat(dc, x, y, dir);
                    break;
            }
        }

        private void DrawMeteorShower(DrawingContext dc, double cx, double cy, double dir)
        {
            for (int m = 0; m < 3; m++)
            {
                double mx = cx - dir * m * 92.0;
                double my = cy + (m % 2 == 0 ? m * 14.0 : -m * 11.0);
                double tailX = mx - dir * 68.0;
                double tailY = my - 26.0;

                var tailBrush = new System.Windows.Media.LinearGradientBrush(
                    System.Windows.Media.Color.FromArgb(0, 196, 232, 255),
                    System.Windows.Media.Color.FromArgb(230, 255, 252, 232),
                    new System.Windows.Point(dir > 0 ? 0 : 1, 0),
                    new System.Windows.Point(dir > 0 ? 1 : 0, 1));
                tailBrush.Freeze();
                var pen = new System.Windows.Media.Pen(tailBrush, 2.0);
                pen.StartLineCap = PenLineCap.Round;
                pen.EndLineCap = PenLineCap.Round;
                pen.Freeze();

                var arcFig = new PathFigure { StartPoint = new System.Windows.Point(tailX, tailY), IsClosed = false };
                arcFig.Segments.Add(new QuadraticBezierSegment(
                    new System.Windows.Point((tailX + mx) * 0.5, (tailY + my) * 0.5 - 3.5),
                    new System.Windows.Point(mx, my), true));
                var arcGeo = new PathGeometry(new[] { arcFig });
                arcGeo.Freeze();
                dc.DrawGeometry(null, pen, arcGeo);

                DrawDreamyBokeh(dc, new System.Windows.Point(mx, my), 8.5, System.Windows.Media.Color.FromArgb(215, 255, 252, 236), 0.3);
            }
        }

        private void DrawFloatingSkyLanterns(DrawingContext dc, double cx, double cy, double dir)
        {
            for (int l = 0; l < 4; l++)
            {
                double bob = Math.Sin(_time * 1.5 + l * 1.7) * 5.0;
                double tilt = Math.Sin(_time * 1.1 + l * 2.1) * 4.5;
                double lx = cx + (l - 1.5) * 44.0 * dir + Math.Sin(_time * 1.2 + l) * 9.0;
                double ly = cy + (l % 2 == 0 ? -l * 16.0 : l * 14.0) + bob;

                dc.PushTransform(new RotateTransform(tilt, lx, ly));

                var halo = new RadialGradientBrush(
                    System.Windows.Media.Color.FromArgb(118, 255, 192, 92),
                    System.Windows.Media.Color.FromArgb(0, 255, 146, 56));
                halo.Freeze();
                dc.DrawEllipse(halo, null, new System.Windows.Point(lx, ly), 24.0, 26.0);

                var lanternBrush = new System.Windows.Media.LinearGradientBrush(
                    System.Windows.Media.Color.FromArgb(225, 255, 148, 68),
                    System.Windows.Media.Color.FromArgb(240, 255, 224, 138),
                    new System.Windows.Point(0.5, 0.0),
                    new System.Windows.Point(0.5, 1.0));
                lanternBrush.Freeze();
                dc.DrawRoundedRectangle(lanternBrush, null, new Rect(lx - 6.0, ly - 8.5, 12.0, 15.0), 3.5, 3.5);

                var flame = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 248, 210));
                flame.Freeze();
                dc.DrawEllipse(flame, null, new System.Windows.Point(lx, ly + 4.0), 2.3, 2.3);

                dc.Pop();
            }
        }

        private void DrawParachuteGift(DrawingContext dc, ParachuteGift g)
        {
            System.Windows.Media.Color boxCol =
                g.ColorIdx == 0 ? System.Windows.Media.Color.FromRgb(224, 82, 88) :
                g.ColorIdx == 1 ? System.Windows.Media.Color.FromRgb(98, 186, 134) :
                g.ColorIdx == 2 ? System.Windows.Media.Color.FromRgb(118, 178, 242) :
                                  System.Windows.Media.Color.FromRgb(242, 194, 92);

            double sway = Math.Sin(_time * 2.6 + g.Phase) * 6.0;
            dc.PushTransform(new RotateTransform(sway, g.X, g.Y));

            var chuteFig = new PathFigure { StartPoint = new System.Windows.Point(g.X - 11.0, g.Y - 12.0), IsClosed = true };
            chuteFig.Segments.Add(new QuadraticBezierSegment(new System.Windows.Point(g.X, g.Y - 26.0), new System.Windows.Point(g.X + 11.0, g.Y - 12.0), false));
            chuteFig.Segments.Add(new LineSegment(new System.Windows.Point(g.X - 11.0, g.Y - 12.0), false));
            var chuteGeo = new PathGeometry(new[] { chuteFig });
            chuteGeo.Freeze();
            var chuteBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 242, 232));
            chuteBrush.Freeze();
            dc.DrawGeometry(chuteBrush, null, chuteGeo);

            var cordPen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromArgb(180, 232, 240, 252)), 0.9);
            cordPen.Freeze();
            dc.DrawLine(cordPen, new System.Windows.Point(g.X - 10.0, g.Y - 12.0), new System.Windows.Point(g.X - 3.5, g.Y));
            dc.DrawLine(cordPen, new System.Windows.Point(g.X + 10.0, g.Y - 12.0), new System.Windows.Point(g.X + 3.5, g.Y));

            var boxBrush = new SolidColorBrush(boxCol);
            boxBrush.Freeze();
            dc.DrawRoundedRectangle(boxBrush, null, new Rect(g.X - 6.0, g.Y, 12.0, 10.0), 1.5, 1.5);
            var ribBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 234, 156));
            ribBrush.Freeze();
            dc.DrawRectangle(ribBrush, null, new Rect(g.X - 1.2, g.Y, 2.4, 10.0));
            dc.DrawRectangle(ribBrush, null, new Rect(g.X - 6.0, g.Y + 3.8, 12.0, 2.2));

            dc.Pop();
        }

        private void DrawSantaSleighAndReindeer(DrawingContext dc, double cx, double cy, double dir)
        {
            for (int t = 1; t <= 7; t++)
            {
                double tx = cx - dir * (28.0 + t * 14.0);
                double ty = cy + Math.Sin(_time * 4.0 + t) * 4.0;
                byte a = ClampByte(175 - t * 22);
                DrawDreamyBokeh(dc, new System.Windows.Point(tx, ty), 4.0 - t * 0.35, System.Windows.Media.Color.FromArgb(a, 255, 224, 138), 0.35);
            }

            var reinPen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromArgb(165, 255, 226, 152)), 1.0);
            reinPen.Freeze();
            dc.DrawLine(reinPen, new System.Windows.Point(cx + dir * 16.0, cy - 6.0), new System.Windows.Point(cx + dir * 108.0, cy - 6.0));

            var deerBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(168, 114, 76));
            deerBrush.Freeze();
            var antPen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(224, 198, 156)), 1.2);
            antPen.Freeze();

            for (int d = 0; d < 3; d++)
            {
                double rx = cx + dir * (44.0 + d * 32.0);
                double ry = cy - 4.0 + Math.Sin(_time * 7.5 + d * 1.4) * 3.5;

                dc.DrawEllipse(deerBrush, null, new System.Windows.Point(rx, ry), 9.0, 4.8);
                dc.DrawEllipse(deerBrush, null, new System.Windows.Point(rx + dir * 8.5, ry - 6.5), 4.6, 3.6);
                dc.DrawLine(antPen, new System.Windows.Point(rx + dir * 8.0, ry - 9.5), new System.Windows.Point(rx + dir * 6.0, ry - 15.5));
                dc.DrawLine(antPen, new System.Windows.Point(rx + dir * 9.5, ry - 9.5), new System.Windows.Point(rx + dir * 11.5, ry - 15.0));

                double stride = Math.Sin(_time * 11.0 + d * 1.2) * 4.5;
                var legPen = new System.Windows.Media.Pen(deerBrush, 1.8);
                legPen.Freeze();
                dc.DrawLine(legPen, new System.Windows.Point(rx - 4.0, ry + 3.0), new System.Windows.Point(rx - 5.5 - stride, ry + 10.0));
                dc.DrawLine(legPen, new System.Windows.Point(rx + 4.0, ry + 3.0), new System.Windows.Point(rx + 5.5 + stride, ry + 10.0));

                if (d == 2)
                {
                    DrawDreamyBokeh(dc, new System.Windows.Point(rx + dir * 13.0, ry - 6.0), 7.0, System.Windows.Media.Color.FromArgb(200, 255, 86, 86), 0.32);
                }
            }

            var goldPen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(245, 206, 118)), 2.2);
            goldPen.Freeze();
            dc.DrawLine(goldPen, new System.Windows.Point(cx - 18.0, cy + 7.5), new System.Windows.Point(cx + 16.0, cy + 7.5));

            var sleighBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(212, 64, 72));
            sleighBrush.Freeze();
            dc.DrawRoundedRectangle(sleighBrush, null, new Rect(cx - 17.0, cy - 6.0, 34.0, 12.0), 4.0, 4.0);

            var coat = new SolidColorBrush(System.Windows.Media.Color.FromRgb(224, 58, 66));
            coat.Freeze();
            dc.DrawEllipse(coat, null, new System.Windows.Point(cx - dir * 3.0, cy - 11.0), 6.2, 6.5);
            var hat = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 248, 248));
            hat.Freeze();
            dc.DrawEllipse(hat, null, new System.Windows.Point(cx - dir * 2.5, cy - 17.0), 4.0, 3.2);
        }

        private static void DrawCurvedBirdWing(DrawingContext dc, double gx, double gy, double flap, System.Windows.Media.Pen pen)
        {
            var w1 = new PathFigure { StartPoint = new System.Windows.Point(gx - 9.0, gy - flap), IsClosed = false };
            w1.Segments.Add(new QuadraticBezierSegment(new System.Windows.Point(gx - 4.5, gy - flap - 3.5), new System.Windows.Point(gx, gy), true));
            var g1 = new PathGeometry(new[] { w1 });
            g1.Freeze();
            dc.DrawGeometry(null, pen, g1);

            var w2 = new PathFigure { StartPoint = new System.Windows.Point(gx, gy), IsClosed = false };
            w2.Segments.Add(new QuadraticBezierSegment(new System.Windows.Point(gx + 4.5, gy - flap - 3.5), new System.Windows.Point(gx + 9.0, gy - flap), true));
            var g2 = new PathGeometry(new[] { w2 });
            g2.Freeze();
            dc.DrawGeometry(null, pen, g2);
        }

        private void DrawAutumnSkyGeeseAndLanterns(DrawingContext dc, double cx, double cy, double dir)
        {
            var pal = GetTimeAdjustedPalette(_theme, _dayProgress);
            var col = System.Windows.Media.Color.FromArgb(190, pal.TreeShadow.R, pal.TreeShadow.G, pal.TreeShadow.B);
            var pen = new System.Windows.Media.Pen(new SolidColorBrush(col), 1.8);
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
            pen.Freeze();

            for (int i = 0; i < 5; i++)
            {
                double gx = cx - dir * i * 20.0;
                double gy = cy + (i % 2 == 0 ? -i * 6.5 : i * 7.5);
                double flap = Math.Sin(_time * 6.5 + i * 0.9) * 4.5;
                DrawCurvedBirdWing(dc, gx, gy, flap, pen);
            }
        }

        private void DrawSpringKiteAndSwallows(DrawingContext dc, double cx, double cy, double dir)
        {
            var kiteBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 178, 206));
            kiteBrush.Freeze();
            var fig = new PathFigure { StartPoint = new System.Windows.Point(cx, cy - 13.0), IsClosed = true };
            fig.Segments.Add(new LineSegment(new System.Windows.Point(cx + 11.0, cy), false));
            fig.Segments.Add(new LineSegment(new System.Windows.Point(cx, cy + 15.0), false));
            fig.Segments.Add(new LineSegment(new System.Windows.Point(cx - 11.0, cy), false));
            var geo = new PathGeometry(new[] { fig });
            geo.Freeze();
            dc.DrawGeometry(kiteBrush, null, geo);

            var ribPen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromArgb(195, 255, 224, 152)), 1.8);
            ribPen.StartLineCap = PenLineCap.Round;
            ribPen.EndLineCap = PenLineCap.Round;
            ribPen.Freeze();
            double wave = Math.Sin(_time * 5.0) * 6.0;
            var tailFig = new PathFigure { StartPoint = new System.Windows.Point(cx, cy + 15.0), IsClosed = false };
            tailFig.Segments.Add(new QuadraticBezierSegment(
                new System.Windows.Point(cx - dir * 10.0, cy + 24.0 - wave),
                new System.Windows.Point(cx - dir * 24.0, cy + 30.0 + wave), true));
            var tailGeo = new PathGeometry(new[] { tailFig });
            tailGeo.Freeze();
            dc.DrawGeometry(null, ribPen, tailGeo);

            var pal = GetTimeAdjustedPalette(_theme, _dayProgress);
            var birdPen = new System.Windows.Media.Pen(
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(180, pal.TreeShadow.R, pal.TreeShadow.G, pal.TreeShadow.B)), 1.6);
            birdPen.StartLineCap = PenLineCap.Round;
            birdPen.EndLineCap = PenLineCap.Round;
            birdPen.Freeze();
            DrawCurvedBirdWing(dc, cx + dir * 28.0, cy - 14.0, Math.Sin(_time * 7.0) * 3.8, birdPen);
            DrawCurvedBirdWing(dc, cx - dir * 26.0, cy - 8.0, Math.Sin(_time * 7.0 + 1.5) * 3.8, birdPen);
        }

        private void DrawCloudWhale(DrawingContext dc, double cx, double cy, double dir)
        {
            var body = new RadialGradientBrush(
                System.Windows.Media.Color.FromArgb(145, 226, 242, 255),
                System.Windows.Media.Color.FromArgb(0, 212, 232, 252));
            body.Freeze();
            dc.DrawEllipse(body, null, new System.Windows.Point(cx, cy), 34.0, 16.0);
            dc.DrawEllipse(body, null, new System.Windows.Point(cx - dir * 32.0, cy + 2.0), 14.0, 8.0);
        }

        private void DrawSummerMoonBoat(DrawingContext dc, double cx, double cy, double dir)
        {
            DrawDreamyBokeh(dc, new System.Windows.Point(cx, cy), 28.0, System.Windows.Media.Color.FromArgb(140, 255, 232, 146), 0.35);

            var boatBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 228, 138));
            boatBrush.Freeze();
            var full = new EllipseGeometry(new System.Windows.Point(cx, cy), 14.0, 12.0);
            var cut = new EllipseGeometry(new System.Windows.Point(cx, cy - 5.5), 13.0, 11.0);
            var crescent = new CombinedGeometry(GeometryCombineMode.Exclude, full, cut);
            crescent.Freeze();
            dc.DrawGeometry(boatBrush, null, crescent);
        }

        private void UpdateAndDrawSideTrees(DrawingContext dc, double w, double h)
        {
            for (int i = 0; i < _sparkles.Count; i++)
            {
                var s = _sparkles[i];
                double norm = s.Life / s.MaxLife;
                byte a = ClampByte((int)((1.0 - norm) * 215.0));
                if (a <= 4) continue;
                var sc = s.ColorIdx == 0 ? System.Windows.Media.Color.FromArgb(a, 255, 234, 142) :
                         s.ColorIdx == 1 ? System.Windows.Media.Color.FromArgb(a, 255, 182, 206) :
                         s.ColorIdx == 2 ? System.Windows.Media.Color.FromArgb(a, 152, 236, 255) :
                                           System.Windows.Media.Color.FromArgb(a, 255, 255, 255);
                DrawDreamyBokeh(dc, new System.Windows.Point(s.X, s.Y), s.Size * 1.4, sc, 0.35);
            }
        }

        private void DrawSingleSeasonalTree(DrawingContext dc, double cx, double groundY, SideTreeState st, SeasonFamily fam, BackdropPalette pal)
        {
            double growthScale = 0.88 + st.Ornaments * 0.032 + st.GrowthPulse * 0.05;
            double sway = Math.Sin(_time * 0.95 + st.SwayPhase) * 1.8 + _windForce * 0.14;
            double treeH = 74.0 * growthScale;
            double topY = groundY - treeH;

            dc.PushTransform(new RotateTransform(sway, cx, groundY));

            var trunkCol = LerpColor(System.Windows.Media.Color.FromRgb(64, 46, 38), pal.TreeShadow, 0.55);
            var trunkBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(225, trunkCol.R, trunkCol.G, trunkCol.B));
            trunkBrush.Freeze();
            dc.DrawRoundedRectangle(trunkBrush, null, new Rect(cx - 5.0, groundY - 16.0, 10.0, 18.0), 2.0, 2.0);

            if (fam == SeasonFamily.Winter)
            {
                var leafCol = LerpColor(System.Windows.Media.Color.FromRgb(26, 78, 66), pal.TreeShadow, 0.48);
                var leafBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(228, leafCol.R, leafCol.G, leafCol.B));
                leafBrush.Freeze();

                for (int t = 0; t < 3; t++)
                {
                    double tierBot = groundY - 12.0 - t * (treeH * 0.24);
                    double tierTop = tierBot - (treeH * 0.36);
                    double halfW = (30.0 - t * 6.5) * growthScale;
                    var fig = new PathFigure { StartPoint = new System.Windows.Point(cx, tierTop), IsClosed = true };
                    fig.Segments.Add(new LineSegment(new System.Windows.Point(cx + halfW, tierBot), false));
                    fig.Segments.Add(new LineSegment(new System.Windows.Point(cx - halfW, tierBot), false));
                    var geo = new PathGeometry(new[] { fig });
                    geo.Freeze();
                    dc.DrawGeometry(leafBrush, null, geo);

                    var snowCol = LerpColor(System.Windows.Media.Color.FromRgb(236, 246, 255), pal.Horizon, 0.35);
                    var snowCapPen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromArgb(205, snowCol.R, snowCol.G, snowCol.B)), 2.1);
                    snowCapPen.StartLineCap = PenLineCap.Round;
                    snowCapPen.EndLineCap = PenLineCap.Round;
                    snowCapPen.Freeze();
                    dc.DrawLine(snowCapPen, new System.Windows.Point(cx, tierTop), new System.Windows.Point(cx - halfW * 0.6, tierTop + (tierBot - tierTop) * 0.55));
                    dc.DrawLine(snowCapPen, new System.Windows.Point(cx, tierTop), new System.Windows.Point(cx + halfW * 0.6, tierTop + (tierBot - tierTop) * 0.55));
                }

                if (_theme == VisualTheme.WinterFrost)
                {
                    DrawDreamyBokeh(dc, new System.Windows.Point(cx, topY), 12.0, System.Windows.Media.Color.FromArgb(175, 255, 232, 134), 0.35);
                }
            }
            else
            {
                System.Windows.Media.Color baseC1, baseC2;
                if (fam == SeasonFamily.Spring)
                {
                    baseC1 = System.Windows.Media.Color.FromRgb(246, 178, 208);
                    baseC2 = System.Windows.Media.Color.FromRgb(255, 218, 232);
                }
                else if (fam == SeasonFamily.Autumn)
                {
                    baseC1 = System.Windows.Media.Color.FromRgb(228, 142, 62);
                    baseC2 = System.Windows.Media.Color.FromRgb(246, 188, 78);
                }
                else if (fam == SeasonFamily.Summer)
                {
                    baseC1 = System.Windows.Media.Color.FromRgb(48, 118, 82);
                    baseC2 = System.Windows.Media.Color.FromRgb(82, 152, 104);
                }
                else
                {
                    baseC1 = System.Windows.Media.Color.FromRgb(64, 130, 106);
                    baseC2 = System.Windows.Media.Color.FromRgb(102, 170, 140);
                }

                double tintBlend = pal.IsNight ? 0.52 : 0.25;
                var c1 = LerpColor(baseC1, pal.TreeShadow, tintBlend);
                var c2 = LerpColor(baseC2, pal.TreeShadow, tintBlend * 0.75);

                var b1 = new SolidColorBrush(System.Windows.Media.Color.FromArgb(220, c1.R, c1.G, c1.B)); b1.Freeze();
                var b2 = new SolidColorBrush(System.Windows.Media.Color.FromArgb(210, c2.R, c2.G, c2.B)); b2.Freeze();
                double rMain = 24.0 * growthScale;
                dc.DrawEllipse(b1, null, new System.Windows.Point(cx - 12.0, groundY - 36.0 * growthScale), rMain * 0.78, rMain * 0.72);
                dc.DrawEllipse(b1, null, new System.Windows.Point(cx + 12.0, groundY - 34.0 * growthScale), rMain * 0.76, rMain * 0.70);
                dc.DrawEllipse(b2, null, new System.Windows.Point(cx, groundY - 48.0 * growthScale), rMain * 0.92, rMain * 0.84);
            }

            dc.Pop();
        }
    }
}
