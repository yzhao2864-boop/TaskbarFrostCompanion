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
        private static System.Windows.Media.Color SoftenColor(System.Windows.Media.Color c, double neutralBlend)
        {
            byte r = ClampByte((int)Math.Round(c.R * (1.0 - neutralBlend) + 246 * neutralBlend));
            byte g = ClampByte((int)Math.Round(c.G * (1.0 - neutralBlend) + 249 * neutralBlend));
            byte b = ClampByte((int)Math.Round(c.B * (1.0 - neutralBlend) + 255 * neutralBlend));
            return System.Windows.Media.Color.FromArgb(c.A, r, g, b);
        }

        private System.Windows.Media.Color BlendWithDailyMood(System.Windows.Media.Color baseCol, double amount)
        {
            System.Windows.Media.Color tint = DailyMoodTints[Math.Abs(_daySeed) % DailyMoodTints.Length];
            byte r = ClampByte((int)Math.Round(baseCol.R * (1.0 - amount) + tint.R * amount));
            byte g = ClampByte((int)Math.Round(baseCol.G * (1.0 - amount) + tint.G * amount));
            byte b = ClampByte((int)Math.Round(baseCol.B * (1.0 - amount) + tint.B * amount));
            return System.Windows.Media.Color.FromArgb(baseCol.A, r, g, b);
        }

        private void GetThemeColors(out System.Drawing.Color mistCol, out System.Drawing.Color lineCol,
            out System.Windows.Media.Color rimTop, out System.Windows.Media.Color rimBot)
        {
            switch (_theme)
            {
                case VisualTheme.DawnMist:
                    mistCol = System.Drawing.Color.FromArgb(110, 255, 214, 198);
                    lineCol = System.Drawing.Color.FromArgb(135, 255, 228, 218);
                    rimTop = System.Windows.Media.Color.FromRgb(255, 232, 220);
                    rimBot = System.Windows.Media.Color.FromRgb(235, 195, 215);
                    break;
                case VisualTheme.MorningBreeze:
                    mistCol = System.Drawing.Color.FromArgb(105, 200, 245, 255);
                    lineCol = System.Drawing.Color.FromArgb(135, 215, 250, 255);
                    rimTop = System.Windows.Media.Color.FromRgb(230, 252, 255);
                    rimBot = System.Windows.Media.Color.FromRgb(175, 230, 245);
                    break;
                case VisualTheme.AfternoonSun:
                    mistCol = System.Drawing.Color.FromArgb(112, 255, 232, 185);
                    lineCol = System.Drawing.Color.FromArgb(142, 255, 240, 205);
                    rimTop = System.Windows.Media.Color.FromRgb(255, 246, 222);
                    rimBot = System.Windows.Media.Color.FromRgb(248, 214, 152);
                    break;
                case VisualTheme.SunsetGlow:
                    mistCol = System.Drawing.Color.FromArgb(115, 255, 192, 188);
                    lineCol = System.Drawing.Color.FromArgb(140, 245, 188, 225);
                    rimTop = System.Windows.Media.Color.FromRgb(255, 218, 195);
                    rimBot = System.Windows.Media.Color.FromRgb(195, 158, 235);
                    break;
                case VisualTheme.StarryNight:
                    mistCol = System.Drawing.Color.FromArgb(105, 195, 218, 255);
                    lineCol = System.Drawing.Color.FromArgb(140, 218, 232, 255);
                    rimTop = System.Windows.Media.Color.FromRgb(232, 242, 255);
                    rimBot = System.Windows.Media.Color.FromRgb(168, 198, 245);
                    break;
                case VisualTheme.MidnightAurora:
                    mistCol = System.Drawing.Color.FromArgb(85, 145, 235, 215);
                    lineCol = System.Drawing.Color.FromArgb(110, 170, 200, 255);
                    rimTop = System.Windows.Media.Color.FromRgb(150, 240, 218);
                    rimBot = System.Windows.Media.Color.FromRgb(165, 145, 245);
                    break;
                case VisualTheme.CloudyMist:
                    mistCol = System.Drawing.Color.FromArgb(110, 218, 226, 240);
                    lineCol = System.Drawing.Color.FromArgb(125, 232, 238, 248);
                    rimTop = System.Windows.Media.Color.FromRgb(236, 242, 250);
                    rimBot = System.Windows.Media.Color.FromRgb(196, 208, 225);
                    break;
                case VisualTheme.PrismShimmer:
                    mistCol = System.Drawing.Color.FromArgb(108, 235, 228, 255);
                    lineCol = System.Drawing.Color.FromArgb(140, 242, 238, 255);
                    rimTop = System.Windows.Media.Color.FromRgb(255, 225, 242);
                    rimBot = System.Windows.Media.Color.FromRgb(200, 238, 255);
                    break;
                case VisualTheme.SakuraMoon:
                    mistCol = System.Drawing.Color.FromArgb(105, 212, 204, 245);
                    lineCol = System.Drawing.Color.FromArgb(135, 240, 218, 242);
                    rimTop = System.Windows.Media.Color.FromRgb(242, 232, 255);
                    rimBot = System.Windows.Media.Color.FromRgb(215, 188, 232);
                    break;
                case VisualTheme.EmberLantern:
                    mistCol = System.Drawing.Color.FromArgb(115, 255, 198, 155);
                    lineCol = System.Drawing.Color.FromArgb(140, 255, 210, 170);
                    rimTop = System.Windows.Media.Color.FromRgb(255, 226, 185);
                    rimBot = System.Windows.Media.Color.FromRgb(245, 155, 128);
                    break;
                case VisualTheme.SpringBlossom:
                    mistCol = System.Drawing.Color.FromArgb(110, 255, 224, 236);
                    lineCol = System.Drawing.Color.FromArgb(140, 255, 232, 242);
                    rimTop = System.Windows.Media.Color.FromRgb(255, 238, 245);
                    rimBot = System.Windows.Media.Color.FromRgb(245, 200, 220);
                    break;
                case VisualTheme.SummerFireflies:
                    mistCol = System.Drawing.Color.FromArgb(105, 190, 255, 232);
                    lineCol = System.Drawing.Color.FromArgb(130, 205, 255, 238);
                    rimTop = System.Windows.Media.Color.FromRgb(222, 255, 242);
                    rimBot = System.Windows.Media.Color.FromRgb(165, 238, 215);
                    break;
                case VisualTheme.AutumnLeaves:
                    mistCol = System.Drawing.Color.FromArgb(110, 255, 222, 175);
                    lineCol = System.Drawing.Color.FromArgb(140, 255, 225, 180);
                    rimTop = System.Windows.Media.Color.FromRgb(255, 240, 212);
                    rimBot = System.Windows.Media.Color.FromRgb(240, 195, 130);
                    break;
                case VisualTheme.RainRipples:
                    mistCol = System.Drawing.Color.FromArgb(105, 195, 226, 255);
                    lineCol = System.Drawing.Color.FromArgb(135, 215, 236, 255);
                    rimTop = System.Windows.Media.Color.FromRgb(228, 244, 255);
                    rimBot = System.Windows.Media.Color.FromRgb(165, 205, 245);
                    break;
                default:
                    mistCol = System.Drawing.Color.FromArgb(125, 242, 248, 255);
                    lineCol = System.Drawing.Color.FromArgb(200, 255, 255, 255);
                    rimTop = System.Windows.Media.Color.FromRgb(255, 255, 255);
                    rimBot = System.Windows.Media.Color.FromRgb(230, 240, 252);
                    break;
            }

            if (_theme != VisualTheme.WinterFrost)
            {
                rimTop = SoftenColor(BlendWithDailyMood(rimTop, 0.14), 0.16);
                rimBot = SoftenColor(BlendWithDailyMood(rimBot, 0.14), 0.16);
                System.Windows.Media.Color mBlend = SoftenColor(BlendWithDailyMood(System.Windows.Media.Color.FromArgb(mistCol.A, mistCol.R, mistCol.G, mistCol.B), 0.14), 0.16);
                System.Windows.Media.Color lBlend = SoftenColor(BlendWithDailyMood(System.Windows.Media.Color.FromArgb(lineCol.A, lineCol.R, lineCol.G, lineCol.B), 0.14), 0.16);
                mistCol = System.Drawing.Color.FromArgb(ClampByte((int)(mBlend.A * 0.68)), mBlend.R, mBlend.G, mBlend.B);
                lineCol = System.Drawing.Color.FromArgb(ClampByte((int)(lBlend.A * 0.90)), lBlend.R, lBlend.G, lBlend.B);
            }
        }

        private System.Windows.Media.Color GetThemeShadowColor(byte alpha)
        {
            switch (_theme)
            {
                case VisualTheme.DawnMist:
                case VisualTheme.SunsetGlow:
                case VisualTheme.EmberLantern:
                    return System.Windows.Media.Color.FromArgb(alpha, 168, 92, 86);
                case VisualTheme.SpringBlossom:
                case VisualTheme.SakuraMoon:
                    return System.Windows.Media.Color.FromArgb(alpha, 182, 98, 134);
                case VisualTheme.AutumnLeaves:
                case VisualTheme.AfternoonSun:
                    return System.Windows.Media.Color.FromArgb(alpha, 168, 114, 52);
                case VisualTheme.SummerFireflies:
                case VisualTheme.MorningBreeze:
                    return System.Windows.Media.Color.FromArgb(alpha, 56, 138, 132);
                case VisualTheme.StarryNight:
                case VisualTheme.MidnightAurora:
                case VisualTheme.PrismShimmer:
                    return System.Windows.Media.Color.FromArgb(alpha, 92, 114, 178);
                case VisualTheme.WinterFrost:
                    return System.Windows.Media.Color.FromArgb(alpha, 128, 154, 186);
                default:
                    return System.Windows.Media.Color.FromArgb(alpha, 102, 146, 198);
            }
        }

        private void RebuildStaticLayer()
        {
            if (_widthPx <= 0 || _heightPx <= 0) return;

            double mult = _intensity == EffectIntensity.Subtle ? 0.62 :
                          _intensity == EffectIntensity.Standard ? 1.00 : 1.30;

            System.Drawing.Color mistCol, lineCol;
            System.Windows.Media.Color unused1, unused2;
            GetThemeColors(out mistCol, out lineCol, out unused1, out unused2);

            using (var bmp = new Bitmap(_widthPx, _heightPx, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);

                int tbTop = _skyHeightPx;
                int tbBottom = _heightPx;
                int tbH = _taskbarHeightPx;

                DrawFullBarMist(g, tbTop, tbH, mult, mistCol);
                DrawCornerMist(g, 0, tbTop, tbH, isLeft: true, mult: mult, mistCol: mistCol);
                DrawCornerMist(g, _widthPx, tbTop, tbH, isLeft: false, mult: mult, mistCol: mistCol);

                var crystalRng = new Random(20261204 + (_daySeed % 97));
                DrawHoarfrostGrain(g, tbTop, tbBottom, tbH, mult, mistCol, lineCol, crystalRng);
                DrawFrostFernPlumes(g, tbTop, tbBottom, tbH, mult, lineCol, crystalRng);

                int borderAlpha = ClampByte((int)(75 * mult));
                using (var borderBrush = new System.Drawing.Drawing2D.LinearGradientBrush(
                    new PointF(0, tbTop),
                    new PointF(_widthPx * 0.5f, tbTop),
                    System.Drawing.Color.FromArgb(ClampByte((int)(120 * mult)), lineCol.R, lineCol.G, lineCol.B),
                    System.Drawing.Color.FromArgb(borderAlpha, lineCol.R, lineCol.G, lineCol.B)))
                {
                    borderBrush.WrapMode = WrapMode.TileFlipX;
                    using (var pen = new System.Drawing.Pen(borderBrush, (float)(1.0 * _dpiScaleY)))
                    {
                        g.DrawLine(pen, 0, tbBottom - 1, _widthPx, tbBottom - 1);
                    }
                }

                var hBitmap = bmp.GetHbitmap();
                try
                {
                    _staticFrostLayer = Imaging.CreateBitmapSourceFromHBitmap(
                        hBitmap, IntPtr.Zero, Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    _staticFrostLayer.Freeze();
                }
                finally
                {
                    DeleteObject(hBitmap);
                }
            }
        }

        private void DrawFullBarMist(Graphics g, int tbTop, int tbH, double mult, System.Drawing.Color mistCol)
        {
            g.SetClip(new RectangleF(0, tbTop, _widthPx, tbH));

            using (var bandBrush = new System.Drawing.Drawing2D.LinearGradientBrush(
                new PointF(0, tbTop),
                new PointF(0, tbTop + tbH),
                System.Drawing.Color.FromArgb(ClampByte((int)(24 * mult)), mistCol.R, mistCol.G, mistCol.B),
                System.Drawing.Color.FromArgb(ClampByte((int)(34 * mult)), mistCol.R, mistCol.G, mistCol.B)))
            {
                var blend = new ColorBlend(3);
                blend.Colors = new[]
                {
                    System.Drawing.Color.FromArgb(ClampByte((int)(24 * mult)), mistCol.R, mistCol.G, mistCol.B),
                    System.Drawing.Color.FromArgb(ClampByte((int)(8 * mult)), mistCol.R, mistCol.G, mistCol.B),
                    System.Drawing.Color.FromArgb(ClampByte((int)(34 * mult)), mistCol.R, mistCol.G, mistCol.B)
                };
                blend.Positions = new[] { 0.0f, 0.50f, 1.0f };
                bandBrush.InterpolationColors = blend;
                g.FillRectangle(bandBrush, 0, tbTop, _widthPx, tbH);
            }

            int patches = 7;
            float rx = Math.Max(140f, _widthPx / (float)(patches + 1));
            float ry = tbH * 0.95f;
            for (int i = 1; i <= patches; i++)
            {
                float cx = (_widthPx * (float)i) / (patches + 1);
                float cy = (i % 2 == 0) ? (tbTop + tbH * 0.88f) : (tbTop + tbH * 0.14f);
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(cx - rx, cy - ry, rx * 2f, ry * 2f);
                    using (var pgb = new PathGradientBrush(path))
                    {
                        pgb.CenterPoint = new PointF(cx, cy);
                        pgb.CenterColor = System.Drawing.Color.FromArgb(ClampByte((int)(28 * mult)), mistCol.R, mistCol.G, mistCol.B);
                        pgb.SurroundColors = new[] { System.Drawing.Color.FromArgb(0, mistCol.R, mistCol.G, mistCol.B) };
                        g.FillPath(pgb, path);
                    }
                }
            }

            g.ResetClip();
        }

        private void DrawCornerMist(Graphics g, int cornerX, int tbTop, int tbH, bool isLeft, double mult, System.Drawing.Color mistCol)
        {
            float mistW = Math.Min((float)(220.0 * _dpiScaleX), _widthPx * 0.20f);
            float mistH = tbH * 1.25f;
            float cx = isLeft ? 0 : _widthPx;
            float cy = tbTop + tbH;

            using (var path = new GraphicsPath())
            {
                path.AddEllipse(cx - mistW, cy - mistH, mistW * 2f, mistH * 2f);
                using (var pgb = new PathGradientBrush(path))
                {
                    pgb.CenterPoint = new PointF(cx, cy);
                    pgb.CenterColor = System.Drawing.Color.FromArgb(ClampByte((int)(62 * mult)), mistCol.R, mistCol.G, mistCol.B);
                    pgb.SurroundColors = new[] { System.Drawing.Color.FromArgb(0, mistCol.R, mistCol.G, mistCol.B) };
                    g.SetClip(new RectangleF(0, tbTop, _widthPx, tbH));
                    g.FillPath(pgb, path);
                    g.ResetClip();
                }
            }
        }

        private void DrawHoarfrostGrain(Graphics g, int tbTop, int tbBottom, int tbH, double mult, System.Drawing.Color mistCol, System.Drawing.Color lineCol, Random rng)
        {
            g.SetClip(new RectangleF(0, tbTop, _widthPx, tbH));
            double s = _dpiScaleX;
            float cornerW = Math.Min((float)(240.0 * s), _widthPx * 0.22f);

            var frostBrushes = new[]
            {
                new SolidBrush(System.Drawing.Color.FromArgb(ClampByte((int)(28 * mult)), lineCol.R, lineCol.G, lineCol.B)),
                new SolidBrush(System.Drawing.Color.FromArgb(ClampByte((int)(48 * mult)), lineCol.R, lineCol.G, lineCol.B)),
                new SolidBrush(System.Drawing.Color.FromArgb(ClampByte((int)(74 * mult)), lineCol.R, lineCol.G, lineCol.B)),
                new SolidBrush(System.Drawing.Color.FromArgb(ClampByte((int)(96 * mult)), lineCol.R, lineCol.G, lineCol.B)),
                new SolidBrush(System.Drawing.Color.FromArgb(ClampByte((int)(34 * mult)), mistCol.R, mistCol.G, mistCol.B)),
                new SolidBrush(System.Drawing.Color.FromArgb(ClampByte((int)(62 * mult)), mistCol.R, mistCol.G, mistCol.B))
            };
            var speckBrushes = new[]
            {
                new SolidBrush(System.Drawing.Color.FromArgb(ClampByte((int)(115 * mult)), 255, 255, 255)),
                new SolidBrush(System.Drawing.Color.FromArgb(ClampByte((int)(152 * mult)), 255, 255, 255)),
                new SolidBrush(System.Drawing.Color.FromArgb(ClampByte((int)(185 * mult)), 255, 255, 255))
            };

            try
            {
                // Corner powdery frost beds fading gently inward
                for (int side = 0; side < 2; side++)
                {
                    bool isLeft = (side == 0);
                    for (int i = 0; i < 620; i++)
                    {
                        double distFrac = Math.Pow(rng.NextDouble(), 1.85);
                        double dx = distFrac * cornerW;
                        double x = isLeft ? dx : (_widthPx - dx);
                        double yBias = Math.Pow(rng.NextDouble(), 1.45);
                        double y = (rng.NextDouble() < 0.72)
                            ? (tbBottom - yBias * tbH * 0.92)
                            : (tbTop + yBias * tbH * 0.62);
                        double d = (0.8 + rng.NextDouble() * 1.4) * s;

                        double density = 1.0 - distFrac;
                        int bIdx;
                        if (rng.NextDouble() < 0.34)
                        {
                            bIdx = (density > 0.55) ? 5 : 4;
                        }
                        else
                        {
                            double tone = density * 0.7 + rng.NextDouble() * 0.3;
                            bIdx = tone > 0.72 ? 3 : tone > 0.48 ? 2 : tone > 0.24 ? 1 : 0;
                        }
                        g.FillEllipse(frostBrushes[bIdx], (float)(x - d * 0.5), (float)(y - d * 0.5), (float)d, (float)d);
                    }
                }

                // Full-bar edge frost rime along bottom and top rims
                for (int i = 0; i < 900; i++)
                {
                    double x = rng.NextDouble() * _widthPx;
                    bool isBottomRim = rng.NextDouble() < 0.65;
                    double yDist = Math.Pow(rng.NextDouble(), 2.0) * (isBottomRim ? 14.0 : 9.0) * s;
                    double y = isBottomRim ? (tbBottom - yDist) : (tbTop + yDist);
                    double d = (0.7 + rng.NextDouble() * 1.1) * s;
                    int bIdx = (rng.NextDouble() < 0.35) ? (rng.NextDouble() < 0.5 ? 4 : 5) : rng.Next(3);
                    g.FillEllipse(frostBrushes[bIdx], (float)(x - d * 0.5), (float)(y - d * 0.5), (float)d, (float)d);
                }

                // Crisp pinpoint crystalline ice specks
                for (int i = 0; i < 280; i++)
                {
                    double x;
                    double y;
                    if (rng.NextDouble() < 0.58)
                    {
                        bool isLeft = rng.NextDouble() < 0.5;
                        double dx = Math.Pow(rng.NextDouble(), 1.7) * cornerW;
                        x = isLeft ? dx : (_widthPx - dx);
                        y = tbBottom - Math.Pow(rng.NextDouble(), 1.5) * tbH * 0.85;
                    }
                    else
                    {
                        x = rng.NextDouble() * _widthPx;
                        bool bottom = rng.NextDouble() < 0.65;
                        double dy = Math.Pow(rng.NextDouble(), 2.0) * (bottom ? 12.0 : 7.0) * s;
                        y = bottom ? (tbBottom - dy) : (tbTop + dy);
                    }
                    double d = (0.65 + rng.NextDouble() * 0.60) * s;
                    g.FillEllipse(speckBrushes[rng.Next(speckBrushes.Length)], (float)(x - d * 0.5), (float)(y - d * 0.5), (float)d, (float)d);
                }
            }
            finally
            {
                for (int i = 0; i < frostBrushes.Length; i++) frostBrushes[i].Dispose();
                for (int i = 0; i < speckBrushes.Length; i++) speckBrushes[i].Dispose();
                g.ResetClip();
            }
        }

        private void DrawFrostFernPlumes(Graphics g, int tbTop, int tbBottom, int tbH, double mult, System.Drawing.Color lineCol, Random rng)
        {
            g.SetClip(new RectangleF(0, tbTop, _widthPx, tbH));
            double s = _dpiScaleX;

            // 9 short curved feathery frost-fern curls per corner
            for (int side = 0; side < 2; side++)
            {
                bool isLeft = (side == 0);
                double dirX = isLeft ? 1.0 : -1.0;
                double cornerX = isLeft ? 0.0 : _widthPx;
                for (int i = 0; i < 9; i++)
                {
                    float x0 = (float)(cornerX + dirX * (rng.NextDouble() * 130.0 * s));
                    float y0 = (float)(tbBottom - rng.NextDouble() * 6.0 * s);
                    double baseAngle = (16.0 + rng.NextDouble() * 52.0) * Math.PI / 180.0;
                    double curlRad = (rng.NextDouble() < 0.5 ? 1.0 : -1.0) * (0.28 + rng.NextDouble() * 0.25);
                    double length = (16.0 + rng.NextDouble() * 22.0) * s;
                    int alpha = ClampByte((int)((42 + rng.Next(36)) * mult));
                    DrawCurvedFeatherPlume(g, x0, y0, dirX, baseAngle, curlRad, length, (float)(0.78 * s), alpha, lineCol, rng);
                }
            }

            // Sparse tiny curved frost plumes along the bottom edge across the full bar
            double tx = (45.0 + rng.NextDouble() * 30.0) * s;
            while (tx < _widthPx - 45.0 * s)
            {
                double dirX = (rng.NextDouble() < 0.5) ? 1.0 : -1.0;
                float x0 = (float)tx;
                float y0 = (float)(tbBottom - rng.NextDouble() * 3.5 * s);
                double baseAngle = (22.0 + rng.NextDouble() * 48.0) * Math.PI / 180.0;
                double curlRad = (rng.NextDouble() < 0.5 ? 1.0 : -1.0) * (0.24 + rng.NextDouble() * 0.22);
                double length = (10.0 + rng.NextDouble() * 11.0) * s;
                int alpha = ClampByte((int)((32 + rng.Next(26)) * mult));
                DrawCurvedFeatherPlume(g, x0, y0, dirX, baseAngle, curlRad, length, (float)(0.68 * s), alpha, lineCol, rng);
                tx += (75.0 + rng.NextDouble() * 50.0) * s;
            }

            g.ResetClip();
        }

        private void DrawCurvedFeatherPlume(Graphics g, float x0, float y0, double dirX, double baseAngleRad, double curlRad, double length, float width, int alpha, System.Drawing.Color lineCol, Random rng)
        {
            if (alpha < 8 || length < 4.0) return;

            double vx = dirX * Math.Cos(baseAngleRad);
            double vy = -Math.Sin(baseAngleRad);
            float x2 = x0 + (float)(vx * length);
            float y2 = y0 + (float)(vy * length);
            if (Math.Abs(x2 - x0) + Math.Abs(y2 - y0) < 1.0f) return;

            double midLen = length * 0.52;
            double cosC = Math.Cos(curlRad);
            double sinC = Math.Sin(curlRad);
            double cvx = vx * cosC - vy * sinC;
            double cvy = vx * sinC + vy * cosC;
            float cx = x0 + (float)(cvx * midLen);
            float cy = y0 + (float)(cvy * midLen);

            float c1x = x0 + (2.0f / 3.0f) * (cx - x0);
            float c1y = y0 + (2.0f / 3.0f) * (cy - y0);
            float c2x = x2 + (2.0f / 3.0f) * (cx - x2);
            float c2y = y2 + (2.0f / 3.0f) * (cy - y2);

            using (var path = new GraphicsPath())
            using (var brush = new System.Drawing.Drawing2D.LinearGradientBrush(
                new PointF(x0, y0), new PointF(x2, y2),
                System.Drawing.Color.FromArgb(alpha, lineCol.R, lineCol.G, lineCol.B),
                System.Drawing.Color.FromArgb(Math.Max(0, alpha / 5), lineCol.R, lineCol.G, lineCol.B)))
            using (var pen = new System.Drawing.Pen(brush, width))
            {
                pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                path.AddBezier(x0, y0, c1x, c1y, c2x, c2y, x2, y2);
                g.DrawPath(pen, path);
            }

            int barbSteps = 5 + rng.Next(3);
            int barbAlpha = ClampByte((int)(alpha * 0.65));
            float barbWidth = Math.Max(0.45f, width * 0.62f);
            using (var barbPen = new System.Drawing.Pen(
                System.Drawing.Color.FromArgb(barbAlpha, lineCol.R, lineCol.G, lineCol.B), barbWidth))
            {
                barbPen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                barbPen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                for (int i = 0; i < barbSteps; i++)
                {
                    double t = 0.22 + (double)i / Math.Max(1, barbSteps - 1) * 0.64;
                    double omt = 1.0 - t;
                    float px = (float)(omt * omt * x0 + 2.0 * omt * t * cx + t * t * x2);
                    float py = (float)(omt * omt * y0 + 2.0 * omt * t * cy + t * t * y2);
                    double tx = 2.0 * omt * (cx - x0) + 2.0 * t * (x2 - cx);
                    double ty = 2.0 * omt * (cy - y0) + 2.0 * t * (y2 - cy);
                    double tangAngle = Math.Atan2(ty, tx);
                    double sign = (i % 2 == 0) ? 1.0 : -1.0;
                    double barbAngle = tangAngle + sign * 0.52;
                    double barbLen = (2.8 + rng.NextDouble() * 4.0) * _dpiScaleX * (1.0 - t * 0.35);
                    g.DrawLine(barbPen, px, py,
                        px + (float)(Math.Cos(barbAngle) * barbLen),
                        py + (float)(Math.Sin(barbAngle) * barbLen));
                }
            }
        }

        private void DrawFlowingRibbons(DrawingContext dc, double logicalW, double baseY, double mult)
        {
            System.Drawing.Color unused1, unused2;
            System.Windows.Media.Color rimTop, rimBot;
            GetThemeColors(out unused1, out unused2, out rimTop, out rimBot);

            System.Windows.Media.Color c0 = rimTop;
            System.Windows.Media.Color c1 = rimBot;
            System.Windows.Media.Color c2 = GetThemeShadowColor(255);

            if (_theme == VisualTheme.MidnightAurora)
            {
                c0 = SoftenColor(System.Windows.Media.Color.FromRgb(110, 235, 200), 0.18);
                c1 = SoftenColor(System.Windows.Media.Color.FromRgb(120, 180, 255), 0.18);
                c2 = SoftenColor(System.Windows.Media.Color.FromRgb(178, 138, 255), 0.18);
            }
            else if (_theme == VisualTheme.PrismShimmer)
            {
                c0 = SoftenColor(System.Windows.Media.Color.FromRgb(255, 196, 228), 0.18);
                c1 = SoftenColor(System.Windows.Media.Color.FromRgb(178, 242, 235), 0.18);
                c2 = SoftenColor(System.Windows.Media.Color.FromRgb(198, 212, 255), 0.18);
            }

            for (int r = 0; r < 2; r++)
            {
                double yOffset = (r == 0) ? 14.0 : 24.0;
                double speed = (r == 0) ? 0.90 : -0.70;
                double freq = (r == 0) ? 0.011 : 0.016;
                var fig = new PathFigure { StartPoint = new System.Windows.Point(0, baseY), IsClosed = true };
                for (double x = 0; x <= logicalW; x += 12.0)
                {
                    double y = baseY - yOffset - Math.Sin(x * freq + _time * speed + r * 1.4) * 7.5 - Math.Cos(x * freq * 0.5 - _time * 0.4) * 3.5;
                    fig.Segments.Add(new LineSegment(new System.Windows.Point(x, y), false));
                }
                fig.Segments.Add(new LineSegment(new System.Windows.Point(logicalW, baseY), false));

                var geo = new PathGeometry(new[] { fig });
                geo.Freeze();

                byte a = ClampByte((int)((r == 0 ? 58 : 42) * mult));
                double shift = 0.5 + 0.5 * Math.Sin(_time * 0.25 + r);
                var brush = new System.Windows.Media.LinearGradientBrush();
                brush.StartPoint = new System.Windows.Point(0, 0);
                brush.EndPoint = new System.Windows.Point(1, 0);
                brush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(a, c0.R, c0.G, c0.B), 0.0));
                brush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(a, c1.R, c1.G, c1.B), 0.25 + shift * 0.45));
                brush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(a, c2.R, c2.G, c2.B), 1.0));
                brush.Freeze();
                dc.DrawGeometry(brush, null, geo);
            }
        }

        private void DrawTaskbarDynamicSheen(DrawingContext dc, double logicalW, double logicalH, double skyLogical, double mult)
        {
            System.Drawing.Color unused1, unused2;
            System.Windows.Media.Color rimTop, rimBot;
            GetThemeColors(out unused1, out unused2, out rimTop, out rimBot);

            double barH = logicalH - skyLogical;
            if (barH <= 0) return;

            dc.PushClip(new RectangleGeometry(new Rect(0, skyLogical, logicalW, barH)));

            // 1. Periodic slanted white glass reflection sweep across the entire taskbar
            double cycle = (_time % 8.0) / 8.0;
            if (cycle < 0.42)
            {
                double t = cycle / 0.42;
                double sweepW = 160.0;
                double sweepX = -sweepW + t * (logicalW + sweepW * 2.0);
                byte sheenA = ClampByte((int)(36 * mult));
                var sheenBrush = new System.Windows.Media.LinearGradientBrush();
                sheenBrush.StartPoint = new System.Windows.Point(0, 0);
                sheenBrush.EndPoint = new System.Windows.Point(1, 0.25);
                sheenBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0, 255, 255, 255), 0.0));
                sheenBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(sheenA, 255, 255, 255), 0.5));
                sheenBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0, 255, 255, 255), 1.0));
                sheenBrush.Freeze();

                dc.PushTransform(new SkewTransform(-22.0, 0.0, sweepX, skyLogical));
                dc.DrawRectangle(sheenBrush, null, new Rect(sweepX, skyLogical, sweepW, barH));
                dc.Pop();
            }

            // 2. 10 crisp twinkling white crystal glints along the ice crystals
            int glintCount = 10;
            for (int i = 0; i < glintCount; i++)
            {
                double fracX = (i + 0.5) / glintCount + Math.Sin(i * 19.3 + _daySeed) * 0.02;
                double gx = fracX * logicalW;
                double gy = logicalH - 6.0 - (i % 3) * 5.0;
                double speed = 1.2 + (i % 4) * 0.35;
                double phase = i * 1.47 + (_daySeed % 17);
                double pulse = Math.Pow(0.5 + 0.5 * Math.Sin(_time * speed + phase), 3.0);
                byte a = ClampByte((int)(145 * pulse * mult));
                if (a > 8)
                {
                    double r = 1.6 + (i % 3) * 0.35;
                    DrawFourPointSparkle(dc, new System.Windows.Point(gx, gy), r, _time * 0.35 + i,
                        System.Windows.Media.Color.FromArgb(a, 255, 255, 255));
                }
            }

            // 3. Subtle white cursor-reactive top-edge glint
            POINT pt;
            if (GetCursorPos(out pt))
            {
                double cursorX = (pt.X - _trayLeftPx) / _dpiScaleX;
                double cursorY = (pt.Y - (_trayTopPx - _skyHeightPx)) / _dpiScaleY;
                if (cursorY >= skyLogical - 80.0 && cursorY <= logicalH + 10.0 && cursorX >= -40.0 && cursorX <= logicalW + 40.0)
                {
                    double dist = Math.Max(0.0, Math.Abs(cursorY - skyLogical));
                    double proximity = Math.Max(0.0, 1.0 - dist / 80.0);
                    byte glowA = ClampByte((int)(68 * proximity * mult));
                    if (glowA > 4)
                    {
                        var hoverBrush = new RadialGradientBrush(
                            System.Windows.Media.Color.FromArgb(glowA, 255, 255, 255),
                            System.Windows.Media.Color.FromArgb(0, rimTop.R, rimTop.G, rimTop.B));
                        hoverBrush.Freeze();
                        dc.DrawEllipse(hoverBrush, null, new System.Windows.Point(cursorX, skyLogical + 2.0), 75.0, 16.0);
                    }
                }
            }

            dc.Pop();
        }

        private void DrawWavyTopRim(DrawingContext dc, double logicalW, double baseY, double mult)
        {
            System.Drawing.Color unused1, unused2;
            System.Windows.Media.Color rimTop, rimBot;
            GetThemeColors(out unused1, out unused2, out rimTop, out rimBot);

            int step = 5;
            var fig = new PathFigure { StartPoint = new System.Windows.Point(0, baseY + 2.5), IsClosed = true };
            var ridgeFig = new PathFigure { IsClosed = false };

            double dailyWaveScale = 0.90 + ((_daySeed % 3) * 0.12);
            double waveSpeed = (_theme == VisualTheme.RainRipples || _theme == VisualTheme.SummerFireflies) ? 2.30 :
                               (_theme == VisualTheme.WinterFrost) ? 0.42 :
                               (_theme == VisualTheme.MidnightAurora || _theme == VisualTheme.CloudyMist) ? 1.20 : 1.65;

            for (double x = 0; x <= logicalW; x += step)
            {
                double wave;
                if (_theme == VisualTheme.WinterFrost)
                {
                    wave =
                        Math.Sin(x * 0.013 + _time * waveSpeed) * 1.65 * dailyWaveScale +
                        Math.Sin(x * 0.029 - _time * waveSpeed * 0.65) * 0.95 * dailyWaveScale +
                        Math.Cos(x * 0.062 + _time * waveSpeed * 0.9) * 0.35;
                }
                else
                {
                    wave =
                        Math.Sin(x * 0.026 + _time * waveSpeed) * 1.95 * dailyWaveScale +
                        Math.Sin(x * 0.062 - _time * waveSpeed * 0.7) * 1.10 * dailyWaveScale +
                        Math.Cos(x * 0.13 + _time * waveSpeed * 1.4) * 0.55;
                }
                double y = baseY - 3.6 - Math.Abs(wave) * 1.15 - wave * 0.40;
                var pt = new System.Windows.Point(x, y);
                fig.Segments.Add(new LineSegment(pt, false));
                if (x == 0) ridgeFig.StartPoint = pt;
                else ridgeFig.Segments.Add(new LineSegment(pt, true));
            }
            fig.Segments.Add(new LineSegment(new System.Windows.Point(logicalW, baseY + 2.5), false));

            var geo = new PathGeometry(new[] { fig });
            geo.Freeze();

            var ridgeGeo = new PathGeometry(new[] { ridgeFig });
            ridgeGeo.Freeze();

            // Subtle deeper-tinted shadow halo edge behind the wave so it stands out on pure white pages
            var shadowBrush = new SolidColorBrush(GetThemeShadowColor(ClampByte((int)(58 * mult))));
            shadowBrush.Freeze();
            var shadowPen = new System.Windows.Media.Pen(shadowBrush, 2.4);
            shadowPen.Freeze();
            dc.DrawGeometry(null, shadowPen, ridgeGeo);

            if (_theme == VisualTheme.PrismShimmer)
            {
                double shift = 0.5 + 0.5 * Math.Sin(_time * 0.35);
                var p0 = SoftenColor(System.Windows.Media.Color.FromRgb(255, 198, 228), 0.16);
                var p1 = SoftenColor(System.Windows.Media.Color.FromRgb(175, 245, 232), 0.16);
                var p2 = SoftenColor(System.Windows.Media.Color.FromRgb(178, 216, 255), 0.16);
                var p3 = SoftenColor(System.Windows.Media.Color.FromRgb(255, 224, 175), 0.16);
                byte gA = ClampByte((int)(46 * mult));
                byte rA = ClampByte((int)(225 * mult));

                var glowBrush = new System.Windows.Media.LinearGradientBrush();
                glowBrush.StartPoint = new System.Windows.Point(0, 0);
                glowBrush.EndPoint = new System.Windows.Point(1, 0);
                glowBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(gA, p0.R, p0.G, p0.B), 0.0));
                glowBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(gA, p1.R, p1.G, p1.B), 0.25 + shift * 0.25));
                glowBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(gA, p2.R, p2.G, p2.B), 0.60 + shift * 0.2));
                glowBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(gA, p3.R, p3.G, p3.B), 1.0));
                glowBrush.Freeze();
                dc.DrawRectangle(glowBrush, null, new Rect(0, baseY - 8, logicalW, 8));

                var rimBrush = new System.Windows.Media.LinearGradientBrush();
                rimBrush.StartPoint = new System.Windows.Point(0, 0);
                rimBrush.EndPoint = new System.Windows.Point(1, 0);
                rimBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(rA, p0.R, p0.G, p0.B), 0.0));
                rimBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(rA, p1.R, p1.G, p1.B), 0.25 + shift * 0.25));
                rimBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(rA, p2.R, p2.G, p2.B), 0.60 + shift * 0.2));
                rimBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(rA, p3.R, p3.G, p3.B), 1.0));
                rimBrush.Freeze();
                dc.DrawGeometry(rimBrush, null, geo);
                DrawRidgeSpecularAndCrest(dc, geo, ridgeGeo, logicalW, baseY, rimTop, mult);
                return;
            }

            if (_theme == VisualTheme.SunsetGlow || _theme == VisualTheme.EmberLantern)
            {
                var s0 = SoftenColor(System.Windows.Media.Color.FromRgb(255, 206, 172), 0.16);
                var s1 = SoftenColor(System.Windows.Media.Color.FromRgb(245, 148, 178), 0.16);
                var s2 = SoftenColor(System.Windows.Media.Color.FromRgb(182, 148, 228), 0.16);
                byte gA = ClampByte((int)(46 * mult));
                byte rA = ClampByte((int)(225 * mult));

                var glowBrush = new System.Windows.Media.LinearGradientBrush();
                glowBrush.StartPoint = new System.Windows.Point(0, 0);
                glowBrush.EndPoint = new System.Windows.Point(1, 0);
                glowBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(gA, s0.R, s0.G, s0.B), 0.0));
                glowBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(gA, s1.R, s1.G, s1.B), 0.5));
                glowBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(gA, s2.R, s2.G, s2.B), 1.0));
                glowBrush.Freeze();
                dc.DrawRectangle(glowBrush, null, new Rect(0, baseY - 8, logicalW, 8));

                var rimBrush = new System.Windows.Media.LinearGradientBrush();
                rimBrush.StartPoint = new System.Windows.Point(0, 0);
                rimBrush.EndPoint = new System.Windows.Point(1, 0);
                rimBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(rA, s0.R, s0.G, s0.B), 0.0));
                rimBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(rA, s1.R, s1.G, s1.B), 0.5));
                rimBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(rA, s2.R, s2.G, s2.B), 1.0));
                rimBrush.Freeze();
                dc.DrawGeometry(rimBrush, null, geo);
                DrawRidgeSpecularAndCrest(dc, geo, ridgeGeo, logicalW, baseY, rimTop, mult);
                return;
            }

            if (_theme == VisualTheme.MidnightAurora)
            {
                double shift = 0.5 + 0.5 * Math.Sin(_time * 0.28);
                var a0 = SoftenColor(System.Windows.Media.Color.FromRgb(115, 236, 200), 0.16);
                var a1 = SoftenColor(System.Windows.Media.Color.FromRgb(122, 178, 255), 0.16);
                var a2 = SoftenColor(System.Windows.Media.Color.FromRgb(180, 140, 250), 0.16);
                byte gA = ClampByte((int)(42 * mult));
                byte rA = ClampByte((int)(205 * mult));

                var glowBrush = new System.Windows.Media.LinearGradientBrush();
                glowBrush.StartPoint = new System.Windows.Point(0, 0);
                glowBrush.EndPoint = new System.Windows.Point(1, 0);
                glowBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(gA, a0.R, a0.G, a0.B), 0.0));
                glowBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(gA, a1.R, a1.G, a1.B), 0.25 + shift * 0.5));
                glowBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(gA, a2.R, a2.G, a2.B), 1.0));
                glowBrush.Freeze();
                dc.DrawRectangle(glowBrush, null, new Rect(0, baseY - 8, logicalW, 8));

                var rimBrush = new System.Windows.Media.LinearGradientBrush();
                rimBrush.StartPoint = new System.Windows.Point(0, 0);
                rimBrush.EndPoint = new System.Windows.Point(1, 0);
                rimBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(rA, a0.R, a0.G, a0.B), 0.0));
                rimBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(rA, a1.R, a1.G, a1.B), 0.25 + shift * 0.5));
                rimBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(rA, a2.R, a2.G, a2.B), 1.0));
                rimBrush.Freeze();
                dc.DrawGeometry(rimBrush, null, geo);
                DrawRidgeSpecularAndCrest(dc, geo, ridgeGeo, logicalW, baseY, rimTop, mult);
                return;
            }

            var stdGlow = new System.Windows.Media.LinearGradientBrush(
                System.Windows.Media.Color.FromArgb(ClampByte((int)(46 * mult)), rimTop.R, rimTop.G, rimTop.B),
                System.Windows.Media.Color.FromArgb(0, rimTop.R, rimTop.G, rimTop.B),
                new System.Windows.Point(0, 1),
                new System.Windows.Point(0, 0));
            stdGlow.Freeze();
            dc.DrawRectangle(stdGlow, null, new Rect(0, baseY - 8, logicalW, 8));

            var stdRim = new System.Windows.Media.LinearGradientBrush(
                System.Windows.Media.Color.FromArgb(ClampByte((int)(225 * mult)), rimTop.R, rimTop.G, rimTop.B),
                System.Windows.Media.Color.FromArgb(ClampByte((int)(110 * mult)), rimBot.R, rimBot.G, rimBot.B),
                new System.Windows.Point(0, 0),
                new System.Windows.Point(0, 1));
            stdRim.Freeze();
            dc.DrawGeometry(stdRim, null, geo);
            DrawRidgeSpecularAndCrest(dc, geo, ridgeGeo, logicalW, baseY, rimTop, mult);
        }

        private void DrawRidgeSpecularAndCrest(DrawingContext dc, PathGeometry rimGeo, PathGeometry ridgeGeo, double logicalW, double baseY, System.Windows.Media.Color rimTop, double mult)
        {
            var specBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(195 * mult)), 255, 255, 255));
            specBrush.Freeze();
            var specPen = new System.Windows.Media.Pen(specBrush, 1.2);
            specPen.Freeze();
            dc.DrawGeometry(null, specPen, ridgeGeo);

            double crestW = 190.0;
            double highlightX = ((_time * 105.0) % (logicalW + 240.0)) - 120.0;
            byte crestA = ClampByte((int)(96 * mult));
            var crestBrush = new RadialGradientBrush(
                System.Windows.Media.Color.FromArgb(crestA, 255, 255, 255),
                System.Windows.Media.Color.FromArgb(0, rimTop.R, rimTop.G, rimTop.B));
            crestBrush.Freeze();

            dc.PushClip(rimGeo);
            dc.DrawEllipse(crestBrush, null, new System.Windows.Point(highlightX, baseY - 2.5), crestW * 0.5, 7.5);
            dc.Pop();
        }
    }
}