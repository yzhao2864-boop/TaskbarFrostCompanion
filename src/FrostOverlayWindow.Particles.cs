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
        private void SpawnRainRipple(double xPx)
        {
            for (int i = 0; i < _rainRipples.Length; i++)
            {
                if (!_rainRipples[i].Active)
                {
                    _rainRipples[i] = new RainRipple
                    {
                        Active = true,
                        X = xPx / _dpiScaleX,
                        Life = 0.0,
                        MaxLife = 0.50 + _rng.NextDouble() * 0.25,
                        MaxRadius = 8.0 + _rng.NextDouble() * 7.0
                    };
                    return;
                }
            }
        }

        private void UpdateAndDrawRainRipples(DrawingContext dc, double baseY, double mult)
        {
            for (int i = 0; i < _rainRipples.Length; i++)
            {
                var r = _rainRipples[i];
                if (!r.Active) continue;
                r.Life += 0.033;
                if (r.Life >= r.MaxLife)
                {
                    r.Active = false;
                    _rainRipples[i] = r;
                    continue;
                }
                _rainRipples[i] = r;

                double t = r.Life / r.MaxLife;
                double rad = 1.5 + t * r.MaxRadius;
                byte a = ClampByte((int)((1.0 - t) * 215 * mult));
                var penBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, 107, 168, 224));
                penBrush.Freeze();
                var pen = new System.Windows.Media.Pen(penBrush, 1.15);
                pen.Freeze();
                dc.DrawEllipse(null, pen, new System.Windows.Point(r.X, baseY - 1.5), rad, rad * 0.35);

                if (t > 0.25)
                {
                    double t2 = (t - 0.25) / 0.75;
                    double rad2 = 1.0 + t2 * (r.MaxRadius * 0.75);
                    byte a2 = ClampByte((int)((1.0 - t2) * 165 * mult));
                    var penBrush2 = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a2, 232, 246, 255));
                    penBrush2.Freeze();
                    var pen2 = new System.Windows.Media.Pen(penBrush2, 0.9);
                    pen2.Freeze();
                    dc.DrawEllipse(null, pen2, new System.Windows.Point(r.X, baseY - 1.5), rad2, rad2 * 0.35);
                }

                // Tiny bouncing splash droplet right along baseY
                if (t < 0.65)
                {
                    double arc = Math.Sin((t / 0.65) * Math.PI);
                    byte dotA = ClampByte((int)((1.0 - t / 0.65) * 205 * mult));
                    var dotBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(dotA, 115, 178, 232));
                    dotBrush.Freeze();
                    dc.DrawEllipse(dotBrush, null, new System.Windows.Point(r.X - t * 3.0, baseY - 2.0 - arc * 5.5), 1.2, 1.2);
                    dc.DrawEllipse(dotBrush, null, new System.Windows.Point(r.X + t * 3.2, baseY - 2.0 - arc * 4.5), 1.0, 1.0);
                }
            }
        }

        private void UpdateAndDrawParticles(DrawingContext dc, double logicalW, double skyLogical, double mult)
        {
            for (int i = 0; i < _particles.Count; i++)
            {
                var p = _particles[i];
                p.Y += p.Vy;
                double sway = _theme == VisualTheme.RainRipples ? 0.0 :
                              (_theme == VisualTheme.MorningBreeze || _theme == VisualTheme.CloudyMist) ? Math.Sin(_time * 1.4 + p.Phase) * 0.14 * _dpiScaleX :
                              Math.Sin(_time * 1.3 + p.Phase) * 0.38 * _dpiScaleX;
                p.X += p.Vx + sway;
                p.Angle += p.Spin;

                bool outOfBounds;
                double maxY = p.InBar ? (_skyHeightPx + 8.0 * _dpiScaleY) : (_skyHeightPx + 4);
                if (_theme == VisualTheme.RainRipples)
                {
                    if (p.Y > _skyHeightPx - 2 && _rng.NextDouble() < 0.55)
                    {
                        SpawnRainRipple(p.X);
                    }
                    outOfBounds = (p.Y > _skyHeightPx + 4 || p.X < -30 || p.X > _widthPx + 30);
                }
                else if (_theme == VisualTheme.SpringBlossom || _theme == VisualTheme.AutumnLeaves || (_theme == VisualTheme.SakuraMoon && p.Variant != 99))
                {
                    outOfBounds = (p.Y > maxY || p.X < -30 || p.X > _widthPx + 30);
                }
                else if (_theme == VisualTheme.MorningBreeze || _theme == VisualTheme.CloudyMist)
                {
                    outOfBounds = (p.X > _widthPx + 60 || p.Y < -20);
                }
                else
                {
                    outOfBounds = (p.Y < -6 || p.X < -10 || p.X > _widthPx + 10);
                }

                if (outOfBounds)
                {
                    p = SpawnParticle(randomY: false);
                }
                _particles[i] = p;

                double verticalFade = 1.0;
                if (_theme == VisualTheme.RainRipples)
                {
                    double progress = 1.0 - (p.Y / _skyHeightPx);
                    if (progress > 0.72) verticalFade = Math.Max(0.0, (1.0 - progress) / 0.28);
                }
                else if (_theme == VisualTheme.MorningBreeze || _theme == VisualTheme.CloudyMist)
                {
                    double xProg = p.X / Math.Max(1.0, _widthPx);
                    if (xProg < 0.05) verticalFade = xProg / 0.05;
                    else if (xProg > 0.92) verticalFade = Math.Max(0.0, (1.0 - xProg) / 0.08);
                    if (p.Y < _skyHeightPx)
                    {
                        double progress = 1.0 - (p.Y / _skyHeightPx);
                        if (progress > 0.72) verticalFade *= Math.Max(0.0, (1.0 - progress) / 0.28);
                    }
                    else
                    {
                        verticalFade *= Math.Max(0.0, 1.0 - (p.Y - _skyHeightPx) / (9.0 * _dpiScaleY));
                    }
                }
                else if (p.Y > _skyHeightPx)
                {
                    verticalFade = Math.Max(0.0, 1.0 - (p.Y - _skyHeightPx) / (9.0 * _dpiScaleY));
                }
                else
                {
                    double progress = 1.0 - (p.Y / _skyHeightPx);
                    if (!p.InBar && progress < 0.06) verticalFade = progress / 0.06;
                    else if (progress > 0.68) verticalFade = Math.Max(0.0, 1.0 - (progress - 0.68) / 0.32);
                }

                double twinkle = (_theme == VisualTheme.SummerFireflies || _theme == VisualTheme.PrismShimmer)
                    ? 0.35 + 0.65 * (0.5 + 0.5 * Math.Sin(_time * p.TwinkleSpeed + p.Phase))
                    : 0.68 + 0.32 * Math.Sin(_time * p.TwinkleSpeed + p.Phase);

                double alpha = Math.Min(1.0, p.Alpha * verticalFade * twinkle * mult);
                if (alpha <= 0.02) continue;

                byte aByte = ClampByte((int)(alpha * 255));
                var center = new System.Windows.Point(p.X / _dpiScaleX, p.Y / _dpiScaleY);

                if (_theme == VisualTheme.RainRipples)
                {
                    var penBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(aByte, 92, 154, 212));
                    penBrush.Freeze();
                    var pen = new System.Windows.Media.Pen(penBrush, 1.2);
                    pen.Freeze();
                    dc.DrawLine(pen, center, new System.Windows.Point(center.X - p.Size * 0.28, center.Y + p.Size));
                    continue;
                }

                if (_theme == VisualTheme.CloudyMist)
                {
                    var mistCol = p.Variant == 0
                        ? System.Windows.Media.Color.FromArgb(aByte, 175, 198, 228)
                        : System.Windows.Media.Color.FromArgb(aByte, 215, 228, 245);
                    var mistBrush = new RadialGradientBrush(
                        mistCol,
                        System.Windows.Media.Color.FromArgb(0, mistCol.R, mistCol.G, mistCol.B));
                    mistBrush.Freeze();
                    dc.DrawEllipse(mistBrush, null, center, p.Size * 1.4, p.Size * 0.85);
                    continue;
                }

                if (p.Variant == 96)
                {
                    var outerShadow = GetThemeShadowColor(ClampByte((int)(alpha * 72)));
                    var orbBrush = new RadialGradientBrush();
                    orbBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(ClampByte((int)(alpha * 225)), 255, 255, 255), 0.0));
                    orbBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(ClampByte((int)(alpha * 135)), 235, 245, 255), 0.45));
                    orbBrush.GradientStops.Add(new GradientStop(outerShadow, 0.78));
                    orbBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0, outerShadow.R, outerShadow.G, outerShadow.B), 1.0));
                    orbBrush.Freeze();
                    dc.DrawEllipse(orbBrush, null, center, p.Size, p.Size);
                    continue;
                }

                if (_theme == VisualTheme.PrismShimmer || p.Variant == 98)
                {
                    var sCol = GetParticleColor(aByte, p.Variant % 4);
                    var haloCol = GetThemeShadowColor(ClampByte((int)(alpha * 115)));
                    var haloBrush = new RadialGradientBrush(
                        haloCol,
                        System.Windows.Media.Color.FromArgb(0, haloCol.R, haloCol.G, haloCol.B));
                    haloBrush.Freeze();
                    dc.DrawEllipse(haloBrush, null, center, p.Size * 1.9, p.Size * 1.9);
                    if (_theme == VisualTheme.WinterFrost)
                    {
                        DrawFourPointSparkle(dc, center, p.Size * 1.25, p.Angle,
                            GetThemeShadowColor(ClampByte((int)(alpha * 115))));
                    }
                    DrawFourPointSparkle(dc, center, p.Size, p.Angle, sCol);
                    continue;
                }

                if (_theme == VisualTheme.SpringBlossom || _theme == VisualTheme.SakuraMoon)
                {
                    if (p.Variant != 99)
                    {
                        System.Windows.Media.Color pCol = p.Variant == 0 ? System.Windows.Media.Color.FromArgb(aByte, 242, 156, 184)
                            : p.Variant == 1 ? System.Windows.Media.Color.FromArgb(aByte, 247, 183, 204)
                            : System.Windows.Media.Color.FromArgb(aByte, 228, 184, 240);
                        pCol = SoftenColor(pCol, 0.12);
                        var outlineCol = System.Windows.Media.Color.FromArgb(ClampByte((int)(alpha * 165)), 201, 109, 142);
                        DrawSakuraPetal(dc, center, p.Size, p.Angle, p.Angle * 1.4 + p.Phase, pCol, outlineCol);
                        continue;
                    }
                }

                if (_theme == VisualTheme.AutumnLeaves)
                {
                    System.Windows.Media.Color lCol = p.Variant == 0 ? System.Windows.Media.Color.FromArgb(aByte, 232, 152, 72)
                        : p.Variant == 1 ? System.Windows.Media.Color.FromArgb(aByte, 217, 114, 60)
                        : System.Windows.Media.Color.FromArgb(aByte, 240, 185, 90);
                    lCol = SoftenColor(lCol, 0.12);
                    var outlineCol = System.Windows.Media.Color.FromArgb(ClampByte((int)(alpha * 165)), 156, 84, 34);
                    DrawAutumnLeaf(dc, center, p.Size, p.Angle, p.Angle * 1.2 + p.Phase, lCol, outlineCol);
                    continue;
                }

                bool hasTrail = (_theme == VisualTheme.SummerFireflies || _theme == VisualTheme.EmberLantern ||
                                 _theme == VisualTheme.DawnMist || _theme == VisualTheme.AfternoonSun || _theme == VisualTheme.SunsetGlow);
                if (hasTrail)
                {
                    var mCol = GetParticleColor(aByte, p.Variant);
                    var auraCol = GetThemeShadowColor(ClampByte((int)(alpha * 115)));
                    var tailPt = new System.Windows.Point(
                        center.X - (p.Vx / _dpiScaleX) * 6.0,
                        center.Y - (p.Vy / _dpiScaleY) * 6.0);
                    byte trailA = ClampByte((int)(alpha * 165));
                    var trailBrush = new System.Windows.Media.LinearGradientBrush(
                        System.Windows.Media.Color.FromArgb(trailA, mCol.R, mCol.G, mCol.B),
                        System.Windows.Media.Color.FromArgb(0, auraCol.R, auraCol.G, auraCol.B),
                        center, tailPt);
                    trailBrush.Freeze();
                    var trailPen = new System.Windows.Media.Pen(trailBrush, Math.Max(1.4, p.Size * 0.55));
                    trailPen.StartLineCap = PenLineCap.Round;
                    trailPen.EndLineCap = PenLineCap.Round;
                    trailPen.Freeze();
                    dc.DrawLine(trailPen, tailPt, center);

                    var haloBrush = new RadialGradientBrush(
                        auraCol,
                        System.Windows.Media.Color.FromArgb(0, auraCol.R, auraCol.G, auraCol.B));
                    haloBrush.Freeze();
                    dc.DrawEllipse(haloBrush, null, center, p.Size * 2.4, p.Size * 2.4);

                    var coreCol = System.Windows.Media.Color.FromArgb(ClampByte((int)(alpha * 245)), 255, 248, 232);
                    var coreBrush = new SolidColorBrush(coreCol);
                    coreBrush.Freeze();
                    dc.DrawEllipse(coreBrush, null, center, p.Size * 0.60, p.Size * 0.60);
                    continue;
                }

                System.Windows.Media.Color dotCol = GetParticleColor(aByte, p.Variant);
                if (p.HasHalo)
                {
                    var haloCol = GetThemeShadowColor(ClampByte((int)(alpha * (_theme == VisualTheme.WinterFrost ? 82 : 95))));
                    var haloBrush = new RadialGradientBrush(
                        haloCol,
                        System.Windows.Media.Color.FromArgb(0, haloCol.R, haloCol.G, haloCol.B));
                    haloBrush.Freeze();
                    dc.DrawEllipse(haloBrush, null, center, p.Size * 2.2, p.Size * 2.2);
                }

                var stdBrush = new SolidColorBrush(dotCol);
                stdBrush.Freeze();
                dc.DrawEllipse(stdBrush, null, center, p.Size * 0.60, p.Size * 0.60);
            }
        }

        private static void DrawSnowflakeCrystal(DrawingContext dc, System.Windows.Point c, double r, double angle, byte alpha)
        {
            byte outerA = ClampByte((int)(alpha * 0.44));
            var outerBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(outerA, 128, 160, 196));
            outerBrush.Freeze();
            var outerPen = new System.Windows.Media.Pen(outerBrush, Math.Max(1.3, r * 0.26));
            outerPen.StartLineCap = PenLineCap.Round;
            outerPen.EndLineCap = PenLineCap.Round;
            outerPen.Freeze();

            var innerBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(alpha, 255, 255, 255));
            innerBrush.Freeze();
            var innerPen = new System.Windows.Media.Pen(innerBrush, Math.Max(0.8, r * 0.16));
            innerPen.StartLineCap = PenLineCap.Round;
            innerPen.EndLineCap = PenLineCap.Round;
            innerPen.Freeze();

            dc.PushTransform(new TranslateTransform(c.X, c.Y));
            dc.PushTransform(new RotateTransform(angle * 180.0 / Math.PI));
            for (int arm = 0; arm < 6; arm++)
            {
                double a = arm * Math.PI / 3.0;
                double cos = Math.Cos(a);
                double sin = Math.Sin(a);
                var p0 = new System.Windows.Point(0, 0);
                var p1 = new System.Windows.Point(cos * r, sin * r);

                double mid = r * 0.58;
                double tick = r * 0.36;
                double mx = cos * mid;
                double my = sin * mid;
                var pm = new System.Windows.Point(mx, my);
                var pt1 = new System.Windows.Point(mx + Math.Cos(a + 0.65) * tick, my + Math.Sin(a + 0.65) * tick);
                var pt2 = new System.Windows.Point(mx + Math.Cos(a - 0.65) * tick, my + Math.Sin(a - 0.65) * tick);

                dc.DrawLine(outerPen, p0, p1);
                dc.DrawLine(outerPen, pm, pt1);
                dc.DrawLine(outerPen, pm, pt2);

                dc.DrawLine(innerPen, p0, p1);
                dc.DrawLine(innerPen, pm, pt1);
                dc.DrawLine(innerPen, pm, pt2);
            }
            dc.Pop();
            dc.Pop();
        }

        private static void DrawSakuraPetal(DrawingContext dc, System.Windows.Point c, double size, double angle, double flipPhase, System.Windows.Media.Color col, System.Windows.Media.Color outlineCol)
        {
            double scaleX = 0.35 + 0.65 * Math.Abs(Math.Cos(flipPhase));
            var fig = new PathFigure { StartPoint = new System.Windows.Point(0, -size), IsClosed = true };
            fig.Segments.Add(new BezierSegment(
                new System.Windows.Point(size * 0.78, -size * 0.45),
                new System.Windows.Point(size * 0.72, size * 0.45),
                new System.Windows.Point(size * 0.18, size * 0.92), false));
            fig.Segments.Add(new LineSegment(new System.Windows.Point(0, size * 0.66), false));
            fig.Segments.Add(new LineSegment(new System.Windows.Point(-size * 0.18, size * 0.92), false));
            fig.Segments.Add(new BezierSegment(
                new System.Windows.Point(-size * 0.72, size * 0.45),
                new System.Windows.Point(-size * 0.78, -size * 0.45),
                new System.Windows.Point(0, -size), false));

            var geo = new PathGeometry(new[] { fig });
            geo.Freeze();
            var brush = new SolidColorBrush(col);
            brush.Freeze();
            var penBrush = new SolidColorBrush(outlineCol);
            penBrush.Freeze();
            var pen = new System.Windows.Media.Pen(penBrush, 0.65);
            pen.Freeze();

            dc.PushTransform(new TranslateTransform(c.X, c.Y));
            dc.PushTransform(new RotateTransform(angle * 180.0 / Math.PI));
            dc.PushTransform(new ScaleTransform(scaleX, 1.0));
            dc.DrawGeometry(brush, pen, geo);
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        private static void DrawAutumnLeaf(DrawingContext dc, System.Windows.Point c, double size, double angle, double flipPhase, System.Windows.Media.Color col, System.Windows.Media.Color outlineCol)
        {
            double scaleX = 0.40 + 0.60 * Math.Abs(Math.Cos(flipPhase));
            var fig = new PathFigure { StartPoint = new System.Windows.Point(0, -size * 1.15), IsClosed = true };
            fig.Segments.Add(new QuadraticBezierSegment(
                new System.Windows.Point(size * 0.95, -size * 0.15),
                new System.Windows.Point(0, size * 0.95), false));
            fig.Segments.Add(new QuadraticBezierSegment(
                new System.Windows.Point(-size * 0.95, -size * 0.15),
                new System.Windows.Point(0, -size * 1.15), false));

            var geo = new PathGeometry(new[] { fig });
            geo.Freeze();
            var brush = new SolidColorBrush(col);
            brush.Freeze();
            var penBrush = new SolidColorBrush(outlineCol);
            penBrush.Freeze();
            var pen = new System.Windows.Media.Pen(penBrush, 0.65);
            pen.Freeze();

            dc.PushTransform(new TranslateTransform(c.X, c.Y));
            dc.PushTransform(new RotateTransform(angle * 180.0 / Math.PI));
            dc.PushTransform(new ScaleTransform(scaleX, 1.0));
            dc.DrawGeometry(brush, pen, geo);
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        private static void DrawFourPointSparkle(DrawingContext dc, System.Windows.Point c, double r, double angle, System.Windows.Media.Color col)
        {
            double inner = r * 0.22;
            var fig = new PathFigure { StartPoint = new System.Windows.Point(0, -r), IsClosed = true };
            fig.Segments.Add(new LineSegment(new System.Windows.Point(inner, -inner), false));
            fig.Segments.Add(new LineSegment(new System.Windows.Point(r, 0), false));
            fig.Segments.Add(new LineSegment(new System.Windows.Point(inner, inner), false));
            fig.Segments.Add(new LineSegment(new System.Windows.Point(0, r), false));
            fig.Segments.Add(new LineSegment(new System.Windows.Point(-inner, inner), false));
            fig.Segments.Add(new LineSegment(new System.Windows.Point(-r, 0), false));
            fig.Segments.Add(new LineSegment(new System.Windows.Point(-inner, -inner), false));

            var geo = new PathGeometry(new[] { fig });
            geo.Freeze();

            var brush = new SolidColorBrush(col);
            brush.Freeze();

            dc.PushTransform(new TranslateTransform(c.X, c.Y));
            dc.PushTransform(new RotateTransform(angle * 180.0 / Math.PI));
            dc.DrawGeometry(brush, null, geo);
            dc.Pop();
            dc.Pop();
        }

        private System.Windows.Media.Color GetParticleColor(byte aByte, int variant)
        {
            System.Windows.Media.Color raw;
            switch (_theme)
            {
                case VisualTheme.DawnMist:
                    raw = variant == 0 ? System.Windows.Media.Color.FromArgb(aByte, 255, 235, 205)
                         : variant == 1 ? System.Windows.Media.Color.FromArgb(aByte, 255, 218, 224)
                         : System.Windows.Media.Color.FromArgb(aByte, 255, 248, 236);
                    break;
                case VisualTheme.MorningBreeze:
                    raw = variant == 0 ? System.Windows.Media.Color.FromArgb(aByte, 222, 252, 255)
                         : System.Windows.Media.Color.FromArgb(aByte, 245, 255, 255);
                    break;
                case VisualTheme.AfternoonSun:
                    raw = variant == 0 ? System.Windows.Media.Color.FromArgb(aByte, 255, 240, 188)
                         : variant == 1 ? System.Windows.Media.Color.FromArgb(aByte, 255, 224, 150)
                         : System.Windows.Media.Color.FromArgb(aByte, 255, 250, 225);
                    break;
                case VisualTheme.SunsetGlow:
                    raw = variant == 0 ? System.Windows.Media.Color.FromArgb(aByte, 255, 212, 184)
                         : variant == 1 ? System.Windows.Media.Color.FromArgb(aByte, 250, 178, 205)
                         : System.Windows.Media.Color.FromArgb(aByte, 218, 192, 255);
                    break;
                case VisualTheme.StarryNight:
                    raw = variant == 0 ? System.Windows.Media.Color.FromArgb(aByte, 238, 246, 255)
                         : variant == 1 ? System.Windows.Media.Color.FromArgb(aByte, 205, 228, 255)
                         : System.Windows.Media.Color.FromArgb(aByte, 255, 246, 222);
                    break;
                case VisualTheme.MidnightAurora:
                    raw = variant == 0 ? System.Windows.Media.Color.FromArgb(aByte, 165, 245, 220)
                         : variant == 1 ? System.Windows.Media.Color.FromArgb(aByte, 168, 208, 255)
                         : System.Windows.Media.Color.FromArgb(aByte, 205, 182, 255);
                    break;
                case VisualTheme.PrismShimmer:
                    raw = variant == 0 ? System.Windows.Media.Color.FromArgb(aByte, 255, 218, 240)
                         : variant == 1 ? System.Windows.Media.Color.FromArgb(aByte, 205, 255, 240)
                         : variant == 2 ? System.Windows.Media.Color.FromArgb(aByte, 208, 234, 255)
                         : System.Windows.Media.Color.FromArgb(aByte, 255, 242, 205);
                    break;
                case VisualTheme.SakuraMoon:
                    raw = System.Windows.Media.Color.FromArgb(aByte, 242, 235, 255);
                    break;
                case VisualTheme.EmberLantern:
                    raw = variant == 0 ? System.Windows.Media.Color.FromArgb(aByte, 255, 208, 138)
                         : variant == 1 ? System.Windows.Media.Color.FromArgb(aByte, 255, 168, 128)
                         : System.Windows.Media.Color.FromArgb(aByte, 255, 235, 175);
                    break;
                case VisualTheme.SummerFireflies:
                    raw = variant == 0 ? System.Windows.Media.Color.FromArgb(aByte, 225, 255, 165)
                         : System.Windows.Media.Color.FromArgb(aByte, 175, 255, 225);
                    break;
                default:
                    raw = System.Windows.Media.Color.FromArgb(aByte, 255, 255, 255);
                    break;
            }
            return _theme == VisualTheme.WinterFrost ? raw : SoftenColor(raw, 0.16);
        }

        private void UpdateAndDrawShootingStars(DrawingContext dc, double logicalW, double skyLogical, double mult)
        {
            for (int i = 0; i < _shootingStars.Length; i++)
            {
                var st = _shootingStars[i];
                if (!st.Active)
                {
                    st.Cooldown -= 0.033;
                    if (st.Cooldown <= 0)
                    {
                        st.Active = true;
                        st.X = logicalW * (0.15 + _rng.NextDouble() * 0.70);
                        st.Y = 8.0 + _rng.NextDouble() * (skyLogical * 0.35);
                        double dir = _rng.NextDouble() < 0.5 ? 1.0 : -1.0;
                        st.Vx = dir * (6.5 + _rng.NextDouble() * 4.0);
                        st.Vy = 2.4 + _rng.NextDouble() * 1.8;
                        st.Life = 0.0;
                        st.MaxLife = 0.55 + _rng.NextDouble() * 0.35;
                    }
                    _shootingStars[i] = st;
                    continue;
                }

                st.Life += 0.033;
                st.X += st.Vx;
                st.Y += st.Vy;

                if (st.Life >= st.MaxLife || st.Y > skyLogical - 4)
                {
                    st.Active = false;
                    st.Cooldown = 4.0 + _rng.NextDouble() * 5.0;
                    _shootingStars[i] = st;
                    continue;
                }
                _shootingStars[i] = st;

                double norm = st.Life / st.MaxLife;
                double fade = Math.Sin(norm * Math.PI);
                byte outerA = ClampByte((int)(145 * fade * mult));
                byte headA = ClampByte((int)(235 * fade * mult));
                var head = new System.Windows.Point(st.X, st.Y);
                var tail = new System.Windows.Point(st.X - st.Vx * 5.5, st.Y - st.Vy * 5.5);

                var outerBrush = new System.Windows.Media.LinearGradientBrush(
                    System.Windows.Media.Color.FromArgb(outerA, 118, 162, 232),
                    System.Windows.Media.Color.FromArgb(0, 118, 162, 232),
                    head, tail);
                outerBrush.Freeze();
                var outerPen = new System.Windows.Media.Pen(outerBrush, 3.0);
                outerPen.StartLineCap = PenLineCap.Round;
                outerPen.EndLineCap = PenLineCap.Round;
                outerPen.Freeze();
                dc.DrawLine(outerPen, tail, head);

                var trailBrush = new System.Windows.Media.LinearGradientBrush(
                    System.Windows.Media.Color.FromArgb(headA, 250, 252, 255),
                    System.Windows.Media.Color.FromArgb(0, 190, 218, 255),
                    head, tail);
                trailBrush.Freeze();
                var pen = new System.Windows.Media.Pen(trailBrush, 1.4);
                pen.StartLineCap = PenLineCap.Round;
                pen.EndLineCap = PenLineCap.Round;
                pen.Freeze();
                dc.DrawLine(pen, tail, head);

                var headBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(headA, 255, 255, 255));
                headBrush.Freeze();
                dc.DrawEllipse(headBrush, null, head, 1.8, 1.8);
            }
        }

        private static byte ClampByte(int v)
        {
            if (v < 0) return 0;
            if (v > 255) return 255;
            return (byte)v;
        }
    }
}