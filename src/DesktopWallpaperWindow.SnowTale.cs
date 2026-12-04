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
            _skyEvent.Cooldown = 2.2;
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
                case EffectIntensity.Subtle: return 75;
                case EffectIntensity.Rich: return 195;
                default: return 130;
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
                vy = (180.0 + _rng.NextDouble() * 95.0) * scale;
            }
            else if (_theme == VisualTheme.CloudyMist)
            {
                vy = (6.0 + _rng.NextDouble() * 10.0) * scale;
            }
            else if (rising)
            {
                vy = -(5.0 + _rng.NextDouble() * 13.0) * scale;
            }
            else
            {
                vy = (20.0 + _rng.NextDouble() * 24.0) * scale;
            }

            return new DepthParticle
            {
                X = _rng.NextDouble() * w,
                Y = randomY ? (_rng.NextDouble() * h) : (rising ? (h - _taskbarMarginBottom - _rng.NextDouble() * 44.0) : -16.0),
                Vx = (_rng.NextDouble() - 0.5) * 14.0 * scale,
                Vy = vy,
                Depth = depth,
                Size = (2.1 + _rng.NextDouble() * 2.5) * scale,
                Phase = _rng.NextDouble() * Math.PI * 2.0,
                Angle = _rng.NextDouble() * 360.0,
                Spin = (_rng.NextDouble() - 0.5) * 58.0,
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
                _skyEvent.X = (dir > 0) ? -60.0 : (w + 60.0);
                _skyEvent.Y = h * (0.08 + _rng.NextDouble() * 0.14);
                _skyEvent.Speed = (dir > 0 ? 1.0 : -1.0) * (240.0 + _rng.NextDouble() * 60.0);
            }
            else if (isLantern)
            {
                _skyEvent.X = (dir > 0) ? (w * 0.15) : (w * 0.85);
                _skyEvent.Y = h * 0.48;
                _skyEvent.Speed = (dir > 0 ? 1.0 : -1.0) * (26.0 + _rng.NextDouble() * 14.0);
            }
            else
            {
                _skyEvent.X = (dir > 0) ? -140.0 : (w + 140.0);
                _skyEvent.Y = h * (0.12 + _rng.NextDouble() * 0.13);
                _skyEvent.Speed = (dir > 0 ? 1.0 : -1.0) * (76.0 + _rng.NextDouble() * 26.0);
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

            for (int i = 0; i < _depthParticles.Count; i++)
            {
                var p = _depthParticles[i];
                double depthWindMul = p.Depth == 0 ? 0.45 : (p.Depth == 1 ? 0.95 : 1.35);

                if (_theme == VisualTheme.RainRipples)
                {
                    p.X += (_windForce * 2.2 * depthWindMul + 34.0) * dt;
                    p.Y += (185.0 + p.Depth * 78.0) * dt;
                }
                else if (_theme == VisualTheme.CloudyMist)
                {
                    p.X += (18.0 + _windForce * 1.4 * depthWindMul + Math.Sin(_time + p.Phase) * 6.0) * dt;
                    p.Y += Math.Sin(_time * 0.8 + p.Phase) * 8.0 * dt + Math.Abs(p.Vy) * 0.35 * dt;
                }
                else if (rising)
                {
                    p.X += (Math.Sin(_time * 1.3 + p.Phase) * 20.0 + _windForce * 0.55) * dt;
                    p.Y += (Math.Cos(_time * 1.05 + p.Phase * 1.3) * 10.0 + p.Vy) * dt;
                }
                else
                {
                    double flutter = Math.Sin(_time * (1.8 + p.Depth * 0.4) + p.Phase) * (16.0 + p.Depth * 7.0);
                    p.X += (p.Vx + flutter + _windForce * depthWindMul) * dt;
                    p.Y += Math.Abs(p.Vy) * dt;
                    p.Angle += p.Spin * dt;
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
                    if (p.Y < 40.0 || p.Y > floorY)
                    {
                        p = CreateDepthParticle(w, h, false);
                        p.Y = floorY - 18.0 - _rng.NextDouble() * (h * 0.45);
                    }
                }
                else if (p.Y > floorY + 4.0)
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
                _skyEvent.Y += 72.0 * dt;
            }
            else if (_skyEvent.Theme == VisualTheme.EmberLantern ||
                     _skyEvent.Theme == VisualTheme.SunsetGlow)
            {
                _skyEvent.Y -= 16.0 * dt;
            }

            _skyEvent.DropTimer -= dt;
            if (_skyEvent.DropTimer <= 0.0 && _skyEvent.X > 90.0 && _skyEvent.X < w - 90.0)
            {
                _skyEvent.DropTimer = 2.6 + _rng.NextDouble() * 2.2;
                if (_skyEvent.Theme == VisualTheme.WinterFrost &&
                    _sceneVariant != DesktopSceneVariant.CoastalLighthouse &&
                    _gifts.Count < 8)
                {
                    int targetTree = (_skyEvent.X < w * 0.5) ? 0 : 1;
                    _gifts.Add(new ParachuteGift
                    {
                        X = _skyEvent.X,
                        Y = _skyEvent.Y + 12.0,
                        Vy = 36.0 + _rng.NextDouble() * 14.0,
                        Phase = _rng.NextDouble() * 6.28,
                        ColorIdx = _rng.Next(4),
                        TargetTreeIdx = targetTree
                    });
                }
                else if (_sparkles.Count < 45)
                {
                    for (int k = 0; k < 5; k++)
                    {
                        _sparkles.Add(new TreeSparkle
                        {
                            X = _skyEvent.X + (_rng.NextDouble() - 0.5) * 18.0,
                            Y = _skyEvent.Y + (_rng.NextDouble() - 0.5) * 10.0,
                            Vx = (_rng.NextDouble() - 0.5) * 24.0,
                            Vy = 8.0 + _rng.NextDouble() * 20.0,
                            Life = 0.0,
                            MaxLife = 1.2 + _rng.NextDouble() * 0.9,
                            Size = 2.4 + _rng.NextDouble() * 2.0,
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
                g.X += (pull + Math.Sin(_time * 2.4 + g.Phase) * 18.0) * dt;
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
                    Vx = (_rng.NextDouble() - 0.5) * 58.0,
                    Vy = -(24.0 + _rng.NextDouble() * 44.0),
                    Life = 0.0,
                    MaxLife = 0.9 + _rng.NextDouble() * 0.6,
                    Size = 2.6 + _rng.NextDouble() * 2.2,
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
                    if (_sceneVariant != DesktopSceneVariant.CoastalLighthouse)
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
                s.Vy += 48.0 * dt;
                _sparkles[i] = s;
            }
        }

        private void UpdateAndDrawDepthParticles(DrawingContext dc, double w, double h)
        {
            for (int i = 0; i < _depthParticles.Count; i++)
            {
                var p = _depthParticles[i];
                byte baseAlpha = (byte)(p.Depth == 0 ? 115 : (p.Depth == 1 ? 175 : 234));
                var pos = new System.Windows.Point(p.X, p.Y);

                switch (_theme)
                {
                    case VisualTheme.RainRipples:
                    {
                        var penBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb((byte)(baseAlpha * 0.72), 188, 226, 255));
                        penBrush.Freeze();
                        var pen = new System.Windows.Media.Pen(penBrush, p.Depth == 2 ? 1.35 : 0.9);
                        pen.Freeze();
                        dc.DrawLine(pen, pos, new System.Windows.Point(p.X - 4.5, p.Y + 12.0 + p.Depth * 5.0));
                        break;
                    }
                    case VisualTheme.CloudyMist:
                    {
                        byte ma = ClampByte((int)(baseAlpha * 0.34));
                        var mh = new RadialGradientBrush(
                            System.Windows.Media.Color.FromArgb(ma, 232, 242, 252),
                            System.Windows.Media.Color.FromArgb(0, 232, 242, 252));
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
                        DrawDesktopPetal(dc, pos, p.Size * 1.25, p.Angle, pCol);
                        break;
                    }
                    case VisualTheme.AutumnLeaves:
                    {
                        var lCol = (p.Kind == 0) ? System.Windows.Media.Color.FromArgb(baseAlpha, 245, 186, 82)
                                 : (p.Kind == 1) ? System.Windows.Media.Color.FromArgb(baseAlpha, 226, 112, 68)
                                 : System.Windows.Media.Color.FromArgb(baseAlpha, 248, 152, 74);
                        DrawDesktopLeaf(dc, pos, p.Size * 1.3, p.Angle, lCol);
                        break;
                    }
                    case VisualTheme.EmberLantern:
                    case VisualTheme.SunsetGlow:
                    {
                        double flicker = 0.55 + 0.45 * Math.Sin(_time * 4.2 + p.Phase);
                        byte ea = ClampByte((int)(baseAlpha * flicker));
                        var col = (_theme == VisualTheme.EmberLantern)
                            ? System.Windows.Media.Color.FromArgb(ea, 255, (byte)(150 + (p.Kind % 3) * 32), 78)
                            : System.Windows.Media.Color.FromArgb(ea, 255, 206, 146);
                        var halo = new RadialGradientBrush(col, System.Windows.Media.Color.FromArgb(0, col.R, col.G, col.B));
                        halo.Freeze();
                        dc.DrawEllipse(halo, null, pos, p.Size * 2.1, p.Size * 2.1);
                        var core = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ea, 255, 242, 198));
                        core.Freeze();
                        dc.DrawEllipse(core, null, pos, p.Size * 0.55, p.Size * 0.55);
                        break;
                    }
                    case VisualTheme.SummerFireflies:
                    {
                        double glowPulse = 0.45 + 0.55 * Math.Sin(_time * 3.1 + p.Phase);
                        byte fa = ClampByte((int)(baseAlpha * glowPulse));
                        var halo = new RadialGradientBrush(
                            System.Windows.Media.Color.FromArgb(fa, 184, 255, 168),
                            System.Windows.Media.Color.FromArgb(0, 184, 255, 168));
                        halo.Freeze();
                        dc.DrawEllipse(halo, null, pos, p.Size * 2.5, p.Size * 2.5);
                        var core = new SolidColorBrush(System.Windows.Media.Color.FromArgb(fa, 244, 255, 208));
                        core.Freeze();
                        dc.DrawEllipse(core, null, pos, p.Size * 0.65, p.Size * 0.65);
                        break;
                    }
                    case VisualTheme.DawnMist:
                    case VisualTheme.MorningBreeze:
                    case VisualTheme.AfternoonSun:
                    {
                        double pulse = 0.55 + 0.45 * Math.Sin(_time * 2.0 + p.Phase);
                        byte pa = ClampByte((int)(baseAlpha * 0.68 * pulse));
                        var moteCol = (_theme == VisualTheme.DawnMist)
                            ? System.Windows.Media.Color.FromArgb(pa, 255, 214, 198)
                            : System.Windows.Media.Color.FromArgb(pa, 255, 248, 212);
                        var halo = new RadialGradientBrush(moteCol, System.Windows.Media.Color.FromArgb(0, moteCol.R, moteCol.G, moteCol.B));
                        halo.Freeze();
                        dc.DrawEllipse(halo, null, pos, p.Size * 1.9, p.Size * 1.9);
                        var core = new SolidColorBrush(moteCol);
                        core.Freeze();
                        dc.DrawEllipse(core, null, pos, p.Size * 0.48, p.Size * 0.48);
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
                            var halo = new RadialGradientBrush(prismCol, System.Windows.Media.Color.FromArgb(0, prismCol.R, prismCol.G, prismCol.B));
                            halo.Freeze();
                            dc.DrawEllipse(halo, null, pos, p.Size * 1.9, p.Size * 1.9);
                        }
                        break;
                    }
                    case VisualTheme.MidnightAurora:
                    case VisualTheme.StarryNight:
                    {
                        double tw = 0.5 + 0.5 * Math.Sin(_time * 2.6 + p.Phase);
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
                            var halo = new RadialGradientBrush(col, System.Windows.Media.Color.FromArgb(0, col.R, col.G, col.B));
                            halo.Freeze();
                            dc.DrawEllipse(halo, null, pos, p.Size * 1.65, p.Size * 1.65);
                            var core = new SolidColorBrush(col);
                            core.Freeze();
                            dc.DrawEllipse(core, null, pos, p.Size * 0.58, p.Size * 0.58);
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
                            var halo = new RadialGradientBrush(col, System.Windows.Media.Color.FromArgb(0, col.R, col.G, col.B));
                            halo.Freeze();
                            dc.DrawEllipse(halo, null, pos, p.Size * 1.7, p.Size * 1.7);

                            var core = new SolidColorBrush(col);
                            core.Freeze();
                            dc.DrawEllipse(core, null, pos, p.Size * 0.65, p.Size * 0.65);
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

        private static void DrawDesktopPetal(DrawingContext dc, System.Windows.Point c, double r, double deg, System.Windows.Media.Color col)
        {
            dc.PushTransform(new RotateTransform(deg, c.X, c.Y));
            var fig = new PathFigure { StartPoint = new System.Windows.Point(c.X, c.Y - r), IsClosed = true };
            fig.Segments.Add(new QuadraticBezierSegment(new System.Windows.Point(c.X + r * 0.9, c.Y), new System.Windows.Point(c.X, c.Y + r), false));
            fig.Segments.Add(new QuadraticBezierSegment(new System.Windows.Point(c.X - r * 0.9, c.Y), new System.Windows.Point(c.X, c.Y - r), false));
            var geo = new PathGeometry(new[] { fig });
            geo.Freeze();
            var b = new SolidColorBrush(col);
            b.Freeze();
            dc.DrawGeometry(b, null, geo);
            dc.Pop();
        }

        private static void DrawDesktopLeaf(DrawingContext dc, System.Windows.Point c, double r, double deg, System.Windows.Media.Color col)
        {
            dc.PushTransform(new RotateTransform(deg, c.X, c.Y));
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
        }

        private void DrawTopGarland(DrawingContext dc, double w, double h)
        {
            if (_theme == VisualTheme.MorningBreeze ||
                _theme == VisualTheme.AfternoonSun ||
                _theme == VisualTheme.DawnMist ||
                _theme == VisualTheme.CloudyMist ||
                _theme == VisualTheme.SunsetGlow)
            {
                return;
            }

            if (_theme == VisualTheme.SpringBlossom || _theme == VisualTheme.SakuraMoon)
            {
                DrawCornerBlossomBoughs(dc, w);
                return;
            }

            if (_theme == VisualTheme.AutumnLeaves)
            {
                return;
            }

            int swags = Math.Max(4, (int)Math.Round(w / 240.0));
            double spanW = w / swags;
            var wirePen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromArgb(135, 48, 62, 78)), 1.3);
            wirePen.Freeze();

            System.Windows.Media.Color[] bulbPalette;
            if (_theme == VisualTheme.EmberLantern)
            {
                bulbPalette = new[]
                {
                    System.Windows.Media.Color.FromRgb(255, 186, 86),
                    System.Windows.Media.Color.FromRgb(236, 98, 72),
                    System.Windows.Media.Color.FromRgb(255, 214, 128),
                    System.Windows.Media.Color.FromRgb(242, 128, 84)
                };
            }
            else if (_theme == VisualTheme.RainRipples)
            {
                bulbPalette = new[]
                {
                    System.Windows.Media.Color.FromRgb(166, 226, 255),
                    System.Windows.Media.Color.FromRgb(220, 244, 255),
                    System.Windows.Media.Color.FromRgb(152, 232, 218),
                    System.Windows.Media.Color.FromRgb(186, 214, 255)
                };
            }
            else if (_theme == VisualTheme.SummerFireflies)
            {
                bulbPalette = new[]
                {
                    System.Windows.Media.Color.FromRgb(210, 255, 166),
                    System.Windows.Media.Color.FromRgb(255, 242, 164),
                    System.Windows.Media.Color.FromRgb(142, 244, 210),
                    System.Windows.Media.Color.FromRgb(255, 216, 146)
                };
            }
            else if (_theme == VisualTheme.MidnightAurora || _theme == VisualTheme.StarryNight || _theme == VisualTheme.PrismShimmer)
            {
                bulbPalette = new[]
                {
                    System.Windows.Media.Color.FromRgb(186, 236, 255),
                    System.Windows.Media.Color.FromRgb(168, 248, 222),
                    System.Windows.Media.Color.FromRgb(224, 198, 255),
                    System.Windows.Media.Color.FromRgb(255, 232, 178)
                };
            }
            else
            {
                bulbPalette = new[]
                {
                    System.Windows.Media.Color.FromRgb(255, 214, 114),
                    System.Windows.Media.Color.FromRgb(238, 92, 92),
                    System.Windows.Media.Color.FromRgb(132, 224, 255),
                    System.Windows.Media.Color.FromRgb(132, 232, 168)
                };
            }

            int bulbGlobalIdx = 0;
            for (int s = 0; s < swags; s++)
            {
                double x0 = s * spanW;
                double x1 = (s + 1) * spanW;
                double sagY = 26.0 + ((s % 2 == 0) ? 7.0 : 0.0);

                var fig = new PathFigure { StartPoint = new System.Windows.Point(x0, 2.0), IsClosed = false };
                fig.Segments.Add(new QuadraticBezierSegment(
                    new System.Windows.Point((x0 + x1) * 0.5, sagY),
                    new System.Windows.Point(x1, 2.0), true));
                var geo = new PathGeometry(new[] { fig });
                geo.Freeze();
                dc.DrawGeometry(null, wirePen, geo);

                int bulbsPerSwag = 6;
                for (int b = 1; b < bulbsPerSwag; b++)
                {
                    double t = (double)b / bulbsPerSwag;
                    double omt = 1.0 - t;
                    double bx = omt * omt * x0 + 2.0 * omt * t * ((x0 + x1) * 0.5) + t * t * x1;
                    double by = omt * omt * 2.0 + 2.0 * omt * t * sagY + t * t * 2.0;

                    var col = bulbPalette[bulbGlobalIdx % bulbPalette.Length];
                    double glow = 0.58 + 0.42 * Math.Sin(_time * 2.3 + bulbGlobalIdx * 0.75);

                    var halo = new RadialGradientBrush(
                        System.Windows.Media.Color.FromArgb(ClampByte((int)(120 * glow)), col.R, col.G, col.B),
                        System.Windows.Media.Color.FromArgb(0, col.R, col.G, col.B));
                    halo.Freeze();
                    dc.DrawEllipse(halo, null, new System.Windows.Point(bx, by + 5.0), 11.0, 11.0);

                    var core = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(225 * (0.65 + 0.35 * glow))), col.R, col.G, col.B));
                    core.Freeze();
                    if (_theme == VisualTheme.EmberLantern)
                    {
                        dc.DrawRoundedRectangle(core, null, new Rect(bx - 3.6, by + 1.5, 7.2, 8.8), 2.5, 2.5);
                    }
                    else if (_theme == VisualTheme.RainRipples)
                    {
                        dc.DrawEllipse(core, null, new System.Windows.Point(bx, by + 6.0), 3.0, 4.4);
                    }
                    else
                    {
                        dc.DrawEllipse(core, null, new System.Windows.Point(bx, by + 4.5), 3.2, 4.0);
                    }

                    bulbGlobalIdx++;
                }
            }
        }

        private void DrawCornerBlossomBoughs(DrawingContext dc, double w)
        {
            var twigPen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromArgb(185, 68, 42, 48)), 2.0);
            twigPen.StartLineCap = PenLineCap.Round;
            twigPen.EndLineCap = PenLineCap.Round;
            twigPen.Freeze();

            var b1 = new PathFigure { StartPoint = new System.Windows.Point(0, 18.0), IsClosed = false };
            b1.Segments.Add(new QuadraticBezierSegment(new System.Windows.Point(70.0, 34.0), new System.Windows.Point(145.0, 14.0), true));
            var g1 = new PathGeometry(new[] { b1 });
            g1.Freeze();
            dc.DrawGeometry(null, twigPen, g1);

            var b2 = new PathFigure { StartPoint = new System.Windows.Point(w, 22.0), IsClosed = false };
            b2.Segments.Add(new QuadraticBezierSegment(new System.Windows.Point(w - 75.0, 38.0), new System.Windows.Point(w - 150.0, 16.0), true));
            var g2 = new PathGeometry(new[] { b2 });
            g2.Freeze();
            dc.DrawGeometry(null, twigPen, g2);

            for (int k = 0; k < 5; k++)
            {
                double sway = Math.Sin(_time * 1.4 + k) * 2.0;
                var pCol = System.Windows.Media.Color.FromArgb(225, 255, (byte)(186 + (k % 2) * 32), 216);
                DrawDesktopPetal(dc, new System.Windows.Point(24.0 + k * 28.0 + sway, 24.0 + (k % 2) * 9.0), 5.2, k * 32.0 + _time * 12.0, pCol);
                DrawDesktopPetal(dc, new System.Windows.Point(w - 26.0 - k * 28.0 + sway, 26.0 + (k % 2) * 8.0), 5.0, -k * 28.0 + _time * 10.0, pCol);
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
            double y = _skyEvent.Y + Math.Sin(_time * 2.4) * 5.0;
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
                    DrawSummerMoonBoat(dc, x, y, dir);
                    break;
                case VisualTheme.AfternoonSun:
                default:
                    DrawAutumnSkyGeeseAndLanterns(dc, x, y, dir);
                    break;
            }
        }

        private void DrawMeteorShower(DrawingContext dc, double cx, double cy, double dir)
        {
            for (int m = 0; m < 3; m++)
            {
                double mx = cx - dir * m * 88.0;
                double my = cy + (m % 2 == 0 ? m * 14.0 : -m * 10.0);
                double tailX = mx - dir * 56.0;
                double tailY = my - 22.0;

                var tailBrush = new System.Windows.Media.LinearGradientBrush(
                    System.Windows.Media.Color.FromArgb(0, 200, 234, 255),
                    System.Windows.Media.Color.FromArgb(230, 255, 250, 224),
                    new System.Windows.Point(dir > 0 ? 0 : 1, 0),
                    new System.Windows.Point(dir > 0 ? 1 : 0, 1));
                tailBrush.Freeze();
                var pen = new System.Windows.Media.Pen(tailBrush, 2.2);
                pen.StartLineCap = PenLineCap.Round;
                pen.EndLineCap = PenLineCap.Round;
                pen.Freeze();
                dc.DrawLine(pen, new System.Windows.Point(tailX, tailY), new System.Windows.Point(mx, my));

                var coreGlow = new RadialGradientBrush(
                    System.Windows.Media.Color.FromArgb(200, 255, 252, 236),
                    System.Windows.Media.Color.FromArgb(0, 168, 224, 255));
                coreGlow.Freeze();
                dc.DrawEllipse(coreGlow, null, new System.Windows.Point(mx, my), 7.5, 7.5);
            }
        }

        private void DrawFloatingSkyLanterns(DrawingContext dc, double cx, double cy, double dir)
        {
            for (int l = 0; l < 4; l++)
            {
                double lx = cx + (l - 1.5) * 42.0 * dir + Math.Sin(_time * 1.4 + l) * 8.0;
                double ly = cy + (l % 2 == 0 ? -l * 16.0 : l * 14.0);

                var halo = new RadialGradientBrush(
                    System.Windows.Media.Color.FromArgb(120, 255, 192, 92),
                    System.Windows.Media.Color.FromArgb(0, 255, 146, 56));
                halo.Freeze();
                dc.DrawEllipse(halo, null, new System.Windows.Point(lx, ly), 22.0, 24.0);

                var lantern = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 196, 98));
                lantern.Freeze();
                dc.DrawRoundedRectangle(lantern, null, new Rect(lx - 6.0, ly - 8.5, 12.0, 15.0), 3.0, 3.0);

                var flame = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 246, 200));
                flame.Freeze();
                dc.DrawEllipse(flame, null, new System.Windows.Point(lx, ly + 4.0), 2.5, 2.5);
            }
        }

        private void DrawParachuteGift(DrawingContext dc, ParachuteGift g)
        {
            System.Windows.Media.Color boxCol =
                g.ColorIdx == 0 ? System.Windows.Media.Color.FromRgb(224, 82, 88) :
                g.ColorIdx == 1 ? System.Windows.Media.Color.FromRgb(98, 186, 134) :
                g.ColorIdx == 2 ? System.Windows.Media.Color.FromRgb(118, 178, 242) :
                                  System.Windows.Media.Color.FromRgb(242, 194, 92);

            double sway = Math.Sin(_time * 3.0 + g.Phase) * 6.0;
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
                byte a = ClampByte(185 - t * 22);
                var sp = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, 255, 224, 138));
                sp.Freeze();
                dc.DrawEllipse(sp, null, new System.Windows.Point(tx, ty), 2.8 - t * 0.25, 2.8 - t * 0.25);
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
                    var noseGlow = new RadialGradientBrush(
                        System.Windows.Media.Color.FromArgb(180, 255, 76, 76),
                        System.Windows.Media.Color.FromArgb(0, 255, 76, 76));
                    noseGlow.Freeze();
                    var nosePos = new System.Windows.Point(rx + dir * 13.0, ry - 6.0);
                    dc.DrawEllipse(noseGlow, null, nosePos, 7.0, 7.0);
                    var nose = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 86, 86));
                    nose.Freeze();
                    dc.DrawEllipse(nose, null, nosePos, 2.2, 2.2);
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

        private void DrawAutumnSkyGeeseAndLanterns(DrawingContext dc, double cx, double cy, double dir)
        {
            var pen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(46, 36, 42)), 2.0);
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
            pen.Freeze();

            for (int i = 0; i < 5; i++)
            {
                double gx = cx - dir * i * 18.0;
                double gy = cy + (i % 2 == 0 ? -i * 6.0 : i * 7.0);
                double flap = Math.Sin(_time * 8.0 + i) * 4.5;
                dc.DrawLine(pen, new System.Windows.Point(gx - 8.0, gy - flap), new System.Windows.Point(gx, gy));
                dc.DrawLine(pen, new System.Windows.Point(gx, gy), new System.Windows.Point(gx + 8.0, gy - flap));
            }
        }

        private void DrawSpringKiteAndSwallows(DrawingContext dc, double cx, double cy, double dir)
        {
            var kiteBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 168, 198));
            kiteBrush.Freeze();
            var fig = new PathFigure { StartPoint = new System.Windows.Point(cx, cy - 14.0), IsClosed = true };
            fig.Segments.Add(new LineSegment(new System.Windows.Point(cx + 12.0, cy), false));
            fig.Segments.Add(new LineSegment(new System.Windows.Point(cx, cy + 16.0), false));
            fig.Segments.Add(new LineSegment(new System.Windows.Point(cx - 12.0, cy), false));
            var geo = new PathGeometry(new[] { fig });
            geo.Freeze();
            dc.DrawGeometry(kiteBrush, null, geo);

            var ribPen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromArgb(200, 255, 224, 152)), 2.0);
            ribPen.Freeze();
            double wave = Math.Sin(_time * 6.0) * 6.0;
            dc.DrawLine(ribPen, new System.Windows.Point(cx, cy + 16.0), new System.Windows.Point(cx - dir * 18.0, cy + 28.0 + wave));
        }

        private void DrawCloudWhale(DrawingContext dc, double cx, double cy, double dir)
        {
            var body = new SolidColorBrush(System.Windows.Media.Color.FromArgb(165, 226, 242, 255));
            body.Freeze();
            dc.DrawEllipse(body, null, new System.Windows.Point(cx, cy), 28.0, 13.0);
            dc.DrawEllipse(body, null, new System.Windows.Point(cx - dir * 28.0, cy + 2.0), 10.0, 6.0);
        }

        private void DrawSummerMoonBoat(DrawingContext dc, double cx, double cy, double dir)
        {
            var glow = new RadialGradientBrush(
                System.Windows.Media.Color.FromArgb(145, 255, 232, 146),
                System.Windows.Media.Color.FromArgb(0, 255, 232, 146));
            glow.Freeze();
            dc.DrawEllipse(glow, null, new System.Windows.Point(cx, cy), 26.0, 20.0);

            var boat = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 228, 138));
            boat.Freeze();
            dc.DrawEllipse(boat, null, new System.Windows.Point(cx, cy), 16.0, 7.5);
        }

        private void UpdateAndDrawSideTrees(DrawingContext dc, double w, double h)
        {
            if (_sceneVariant != DesktopSceneVariant.CoastalLighthouse)
            {
                double groundY = h - _taskbarMarginBottom - 16.0;
                SeasonFamily fam = GetSeasonFamily(_theme);
                DrawSingleSeasonalTree(dc, 58.0, groundY, _sideTrees[0], fam, 0);
                DrawSingleSeasonalTree(dc, w - 68.0, groundY, _sideTrees[1], fam, 1);
            }

            for (int i = 0; i < _sparkles.Count; i++)
            {
                var s = _sparkles[i];
                double norm = s.Life / s.MaxLife;
                byte a = ClampByte((int)((1.0 - norm) * 230.0));
                if (a <= 4) continue;
                var sc = s.ColorIdx == 0 ? System.Windows.Media.Color.FromArgb(a, 255, 234, 142) :
                         s.ColorIdx == 1 ? System.Windows.Media.Color.FromArgb(a, 255, 182, 206) :
                         s.ColorIdx == 2 ? System.Windows.Media.Color.FromArgb(a, 152, 236, 255) :
                                           System.Windows.Media.Color.FromArgb(a, 255, 255, 255);
                var sb = new SolidColorBrush(sc);
                sb.Freeze();
                dc.DrawEllipse(sb, null, new System.Windows.Point(s.X, s.Y), s.Size, s.Size);
            }
        }

        private void DrawSingleSeasonalTree(DrawingContext dc, double cx, double groundY, SideTreeState st, SeasonFamily fam, int treeIdx)
        {
            double growthScale = 0.88 + st.Ornaments * 0.032 + st.GrowthPulse * 0.05;
            double sway = Math.Sin(_time * 1.15 + st.SwayPhase) * 1.6;
            double treeH = 74.0 * growthScale;
            double topY = groundY - treeH;

            dc.PushTransform(new RotateTransform(sway, cx, groundY));

            var trunkBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(82, 54, 38));
            trunkBrush.Freeze();
            dc.DrawRoundedRectangle(trunkBrush, null, new Rect(cx - 5.5, groundY - 16.0, 11.0, 18.0), 2.0, 2.0);

            if (fam == SeasonFamily.Winter)
            {
                var leafBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(32, 92, 74));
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

                    var snowCapPen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromArgb(215, 240, 248, 255)), 2.2);
                    snowCapPen.StartLineCap = PenLineCap.Round;
                    snowCapPen.EndLineCap = PenLineCap.Round;
                    snowCapPen.Freeze();
                    dc.DrawLine(snowCapPen, new System.Windows.Point(cx, tierTop), new System.Windows.Point(cx - halfW * 0.6, tierTop + (tierBot - tierTop) * 0.55));
                    dc.DrawLine(snowCapPen, new System.Windows.Point(cx, tierTop), new System.Windows.Point(cx + halfW * 0.6, tierTop + (tierBot - tierTop) * 0.55));
                }

                if (_theme == VisualTheme.WinterFrost)
                {
                    var starGlow = new RadialGradientBrush(
                        System.Windows.Media.Color.FromArgb(165, 255, 224, 128),
                        System.Windows.Media.Color.FromArgb(0, 255, 224, 128));
                    starGlow.Freeze();
                    dc.DrawEllipse(starGlow, null, new System.Windows.Point(cx, topY), 12.0, 12.0);
                    var star = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 232, 134));
                    star.Freeze();
                    dc.DrawEllipse(star, null, new System.Windows.Point(cx, topY), 4.0, 4.0);
                }
            }
            else
            {
                System.Windows.Media.Color c1, c2;
                if (fam == SeasonFamily.Spring)
                {
                    c1 = System.Windows.Media.Color.FromArgb(228, 252, 186, 212);
                    c2 = System.Windows.Media.Color.FromArgb(215, 255, 222, 234);
                }
                else if (fam == SeasonFamily.Autumn)
                {
                    c1 = System.Windows.Media.Color.FromArgb(232, 234, 146, 62);
                    c2 = System.Windows.Media.Color.FromArgb(220, 248, 194, 78);
                }
                else if (fam == SeasonFamily.Summer)
                {
                    c1 = System.Windows.Media.Color.FromArgb(228, 52, 126, 86);
                    c2 = System.Windows.Media.Color.FromArgb(218, 88, 158, 108);
                }
                else
                {
                    c1 = System.Windows.Media.Color.FromArgb(220, 68, 138, 112);
                    c2 = System.Windows.Media.Color.FromArgb(210, 108, 178, 146);
                }

                var b1 = new SolidColorBrush(c1); b1.Freeze();
                var b2 = new SolidColorBrush(c2); b2.Freeze();
                double rMain = 24.0 * growthScale;
                dc.DrawEllipse(b1, null, new System.Windows.Point(cx - 12.0, groundY - 36.0 * growthScale), rMain * 0.78, rMain * 0.72);
                dc.DrawEllipse(b1, null, new System.Windows.Point(cx + 12.0, groundY - 34.0 * growthScale), rMain * 0.76, rMain * 0.70);
                dc.DrawEllipse(b2, null, new System.Windows.Point(cx, groundY - 48.0 * growthScale), rMain * 0.92, rMain * 0.84);
            }

            dc.Pop();
        }
    }
}
