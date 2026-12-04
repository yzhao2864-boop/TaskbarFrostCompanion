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
        private PropKind GetThemePropKind()
        {
            switch (_theme)
            {
                case VisualTheme.RainRipples:
                    return PropKind.Puddle;
                case VisualTheme.AutumnLeaves:
                case VisualTheme.AfternoonSun:
                case VisualTheme.SunsetGlow:
                case VisualTheme.EmberLantern:
                    return PropKind.LeafPile;
                case VisualTheme.SpringBlossom:
                case VisualTheme.SakuraMoon:
                case VisualTheme.DawnMist:
                case VisualTheme.MorningBreeze:
                case VisualTheme.PrismShimmer:
                    return PropKind.PetalPile;
                case VisualTheme.SummerFireflies:
                    return PropKind.GrassTuft;
                default:
                    return PropKind.SnowMound;
            }
        }

        private void InitGroundProps()
        {
            _groundProps.Clear();
            _propBursts.Clear();
            _footprints.Clear();

            PropKind kind = GetThemePropKind();
            double logicalW = Math.Max(400.0, _widthPx / Math.Max(0.5, _dpiScaleX));
            var propRng = new Random(20261204 + (_daySeed % 131) + (int)_theme * 17);

            int count = (logicalW >= 1200.0) ? 9 : 7;
            double startX = logicalW * 0.08;
            double endX = logicalW * 0.92;
            double span = (endX - startX) / Math.Max(1, count - 1);

            int variantMod = (kind == PropKind.SnowMound) ? 10 : 6;
            var variants = new int[count];
            for (int i = 0; i < count; i++) variants[i] = i % variantMod;
            for (int i = count - 1; i > 0; i--)
            {
                int j = propRng.Next(i + 1);
                int tmp = variants[i];
                variants[i] = variants[j];
                variants[j] = tmp;
            }

            for (int i = 0; i < count; i++)
            {
                double jitter = (propRng.NextDouble() - 0.5) * Math.Min(36.0, span * 0.28);
                double px = Math.Max(64.0, Math.Min(logicalW - 64.0, startX + i * span + jitter));
                int v = variants[i];
                double w = (kind == PropKind.Puddle) ? (24.0 + propRng.NextDouble() * 14.0) : (20.0 + propRng.NextDouble() * 16.0);
                double h = (kind == PropKind.Puddle && (v == 0 || v == 2)) ? (3.5 + propRng.NextDouble() * 1.6) : (5.5 + propRng.NextDouble() * 3.5);
                if (v == 3) { w = 16.0; h = 15.0; }
                else if (kind == PropKind.SnowMound && v == 2) { w = 18.0; h = 13.5; }
                else if (kind == PropKind.SnowMound && v == 4) { w = 14.0; h = 7.5; }
                else if (kind == PropKind.SnowMound && v == 6) { w = 22.0; h = 10.5; }
                else if (kind == PropKind.SnowMound && (v == 7 || v == 8 || v == 9)) { w = 16.0; h = 11.0; }

                _groundProps.Add(new GroundProp
                {
                    X = px,
                    Width = w,
                    Height = h,
                    Kind = kind,
                    Variant = v,
                    Seed = propRng.Next(10000),
                    Cooldown = 0.0,
                    ShakeTimer = 0.0,
                    RipplePhase = 0.0,
                    SnowmanProgress = (kind == PropKind.SnowMound && v == 1) ? 1.0 : ((kind == PropKind.SnowMound && v == 0 && i < 2) ? 0.45 : 0.0)
                });
            }

            if (_walkerX < 56.0 || _walkerX > logicalW - 56.0)
            {
                _walkerX = Math.Max(56.0, Math.Min(logicalW - 56.0, logicalW * 0.22));
            }
            _walkerState = WalkerState.PeekUp;
            _walkerJumpY = 0.0;
            _walkerFallY = 14.0;
            _walkerTiltDeg = 0.0;
            _walkerInVehicle = false;
            _walkerOnBottomFloor = false;
            _walkerFloorTimer = 0.0;
            _walkerVerticalOffset = 0.0;
            _walkerClimbStartOffset = 7.5;
            _snowballRadius = 0.0;
            _thrownBall = new ThrownBall { Active = false };
            _walkerDriveCooldown = 9.5;
            _walkerSpecialCooldown = 5.5;
            _walkerDriveTrailTimer = 0.0;
            _recentActions.Clear();
            _walkerTargetPropIdx = -1;
            _walkerStateTime = 0.0;
            _walkerStateDuration = 1.6;
            _walkerActionFired = false;
            InitCritter();
        }

        private void UpdateAndDrawGroundProps(DrawingContext dc, double logicalW, double baseY, double mult)
        {
            const double dt = 0.033;

            for (int i = _footprints.Count - 1; i >= 0; i--)
            {
                var fp = _footprints[i];
                fp.Life += dt;
                if (fp.Life >= fp.MaxLife)
                {
                    _footprints.RemoveAt(i);
                    continue;
                }
                _footprints[i] = fp;

                double t = fp.Life / fp.MaxLife;
                byte a = ClampByte((int)((1.0 - t) * 115 * mult));
                var fpBrush = new SolidColorBrush(GetThemeShadowColor(a));
                fpBrush.Freeze();
                dc.DrawEllipse(fpBrush, null, new System.Windows.Point(fp.X, baseY - 1.0), 2.1, 0.85);
            }

            for (int i = 0; i < _groundProps.Count; i++)
            {
                var prop = _groundProps[i];
                if (prop.Cooldown > 0.0) prop.Cooldown = Math.Max(0.0, prop.Cooldown - dt);
                if (prop.ShakeTimer > 0.0) prop.ShakeTimer = Math.Max(0.0, prop.ShakeTimer - dt);
                if (prop.RipplePhase > 0.0)
                {
                    prop.RipplePhase += dt * 1.15;
                    if (prop.RipplePhase >= 1.0) prop.RipplePhase = 0.0;
                }
                _groundProps[i] = prop;

                double shakeX = (prop.ShakeTimer > 0.0) ? Math.Sin(prop.ShakeTimer * 38.0) * 1.6 * (prop.ShakeTimer / 0.65) : 0.0;
                if (prop.Variant == 3 && prop.Kind != PropKind.GrassTuft)
                {
                    DrawMiniLampProp(dc, prop, baseY, mult);
                    continue;
                }

                switch (prop.Kind)
                {
                    case PropKind.SnowMound:
                        if (prop.Variant == 1) DrawStandaloneSnowmanProp(dc, prop, baseY, mult, shakeX);
                        else if (prop.Variant == 2) DrawMiniPineTreeProp(dc, prop, baseY, mult, shakeX);
                        else if (prop.Variant == 4) DrawMiniGiftBoxProp(dc, prop, baseY, mult, shakeX);
                        else if (prop.Variant == 5) DrawSnowLogProp(dc, prop, baseY, mult, shakeX);
                        else if (prop.Variant == 6) DrawMiniIglooProp(dc, prop, baseY, mult, shakeX);
                        else if (prop.Variant == 7) DrawSignpostProp(dc, prop, baseY, mult, shakeX, true);
                        else if (prop.Variant == 8) DrawCampfireProp(dc, prop, baseY, mult);
                        else if (prop.Variant == 9) DrawCandyCaneProp(dc, prop, baseY, mult, shakeX);
                        else DrawSnowMoundProp(dc, prop, baseY, mult, shakeX);
                        break;
                    case PropKind.Puddle:
                        if (prop.Variant == 1) DrawMushroomClusterProp(dc, prop, baseY, mult, shakeX);
                        else if (prop.Variant == 2)
                        {
                            DrawPuddleProp(dc, prop, baseY, mult);
                            DrawTinyPaperBoat(dc, prop.X + Math.Sin(_time * 1.4 + prop.Seed) * 2.0, baseY - 0.8 + Math.Sin(_time * 2.5 + prop.Seed) * 0.5, mult);
                        }
                        else if (prop.Variant == 4) DrawFrogLilypadProp(dc, prop, baseY, mult, shakeX);
                        else if (prop.Variant == 5) DrawParkBenchProp(dc, prop, baseY, mult, shakeX);
                        else DrawPuddleProp(dc, prop, baseY, mult);
                        break;
                    case PropKind.LeafPile:
                        if (prop.Variant == 1) DrawMiniPumpkinProp(dc, prop, baseY, mult, shakeX);
                        else if (prop.Variant == 2) DrawMushroomClusterProp(dc, prop, baseY, mult, shakeX);
                        else if (prop.Variant == 4) DrawCampfireProp(dc, prop, baseY, mult);
                        else if (prop.Variant == 5) DrawSignpostProp(dc, prop, baseY, mult, shakeX, false);
                        else DrawLeafPileProp(dc, prop, baseY, mult, shakeX);
                        break;
                    case PropKind.PetalPile:
                        if (prop.Variant == 1) DrawFlowerSproutProp(dc, prop, baseY, mult, shakeX);
                        else if (prop.Variant == 2) DrawSnowLogProp(dc, prop, baseY, mult, shakeX);
                        else if (prop.Variant == 4) DrawParkBenchProp(dc, prop, baseY, mult, shakeX);
                        else if (prop.Variant == 5) DrawSpinningPinwheelProp(dc, prop, baseY, mult);
                        else DrawPetalPileProp(dc, prop, baseY, mult, shakeX);
                        break;
                    case PropKind.GrassTuft:
                        if (prop.Variant == 1) DrawFireflyJarProp(dc, prop, baseY, mult, shakeX);
                        else if (prop.Variant == 2) DrawParkBenchProp(dc, prop, baseY, mult, shakeX);
                        else if (prop.Variant == 3) DrawFlowerSproutProp(dc, prop, baseY, mult, shakeX);
                        else if (prop.Variant == 4) DrawCampfireProp(dc, prop, baseY, mult);
                        else if (prop.Variant == 5) DrawSpinningPinwheelProp(dc, prop, baseY, mult);
                        else DrawGrassTuftProp(dc, prop, baseY, mult, shakeX);
                        break;
                }
            }
        }

        private void DrawMiniIglooProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX)
        {
            double cx = prop.X + shakeX;
            double rx = 10.5;
            double ry = 8.6;
            double groundY = baseY + 0.8;

            var outlineBrush = new SolidColorBrush(GetThemeShadowColor(ClampByte((int)(145 * mult))));
            outlineBrush.Freeze();
            var outlinePen = new System.Windows.Media.Pen(outlineBrush, 0.8);
            outlinePen.Freeze();

            var domeFig = new PathFigure { StartPoint = new System.Windows.Point(cx - rx, groundY), IsClosed = true };
            domeFig.Segments.Add(new QuadraticBezierSegment(
                new System.Windows.Point(cx - rx * 0.85, groundY - ry * 1.45),
                new System.Windows.Point(cx, groundY - ry * 1.25), false));
            domeFig.Segments.Add(new QuadraticBezierSegment(
                new System.Windows.Point(cx + rx * 0.85, groundY - ry * 1.45),
                new System.Windows.Point(cx + rx, groundY), false));
            var domeGeo = new PathGeometry(new[] { domeFig });
            domeGeo.Freeze();

            var fill = new System.Windows.Media.LinearGradientBrush(
                System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * mult)), 255, 255, 255),
                System.Windows.Media.Color.FromArgb(ClampByte((int)(210 * mult)), 222, 238, 255),
                new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            fill.Freeze();
            dc.DrawGeometry(fill, outlinePen, domeGeo);

            var seamPen = new System.Windows.Media.Pen(GetThemeShadowColorBrush(ClampByte((int)(75 * mult))), 0.6);
            seamPen.Freeze();
            dc.DrawLine(seamPen, new System.Windows.Point(cx - rx * 0.72, groundY - ry * 0.52), new System.Windows.Point(cx + rx * 0.72, groundY - ry * 0.52));

            var archFill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(220 * mult)), 58, 72, 96));
            archFill.Freeze();
            dc.DrawEllipse(archFill, outlinePen, new System.Windows.Point(cx + 1.5, groundY - 2.2), 2.8, 3.0);

            double flicker = 0.75 + 0.25 * Math.Sin(_time * 4.5 + prop.Seed);
            var warmGlow = new RadialGradientBrush(
                System.Windows.Media.Color.FromArgb(ClampByte((int)(145 * flicker * mult)), 255, 212, 128),
                System.Windows.Media.Color.FromArgb(0, 255, 212, 128));
            warmGlow.Freeze();
            dc.DrawEllipse(warmGlow, null, new System.Windows.Point(cx + 1.5, groundY - 2.0), 6.5, 5.0);
        }

        private SolidColorBrush GetThemeShadowColorBrush(byte a)
        {
            var b = new SolidColorBrush(GetThemeShadowColor(a));
            b.Freeze();
            return b;
        }

        private void DrawSignpostProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX, bool snowCap)
        {
            double cx = prop.X + shakeX;
            var outlinePen = new System.Windows.Media.Pen(GetThemeShadowColorBrush(ClampByte((int)(165 * mult))), 0.75);
            outlinePen.Freeze();
            var woodBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(225 * mult)), 162, 122, 88));
            woodBrush.Freeze();

            dc.DrawRectangle(woodBrush, outlinePen, new Rect(cx - 1.1, baseY - 11.5, 2.2, 11.8));
            var boardFig = new PathFigure { StartPoint = new System.Windows.Point(cx - 4.5, baseY - 10.6), IsClosed = true };
            boardFig.Segments.Add(new LineSegment(new System.Windows.Point(cx + 4.8, baseY - 10.6), false));
            boardFig.Segments.Add(new LineSegment(new System.Windows.Point(cx + 6.4, baseY - 9.1), false));
            boardFig.Segments.Add(new LineSegment(new System.Windows.Point(cx + 4.8, baseY - 7.6), false));
            boardFig.Segments.Add(new LineSegment(new System.Windows.Point(cx - 4.5, baseY - 7.6), false));
            var boardGeo = new PathGeometry(new[] { boardFig });
            boardGeo.Freeze();
            dc.DrawGeometry(woodBrush, outlinePen, boardGeo);

            if (snowCap)
            {
                var snowBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * mult)), 255, 255, 255));
                snowBrush.Freeze();
                dc.DrawEllipse(snowBrush, null, new System.Windows.Point(cx + 0.5, baseY - 10.9), 4.6, 0.9);
            }
        }

        private void DrawCampfireProp(DrawingContext dc, GroundProp prop, double baseY, double mult)
        {
            double cx = prop.X;
            double flicker = 0.82 + 0.18 * Math.Sin(_time * 8.5 + prop.Seed);
            var outlinePen = new System.Windows.Media.Pen(GetThemeShadowColorBrush(ClampByte((int)(165 * mult))), 0.7);
            outlinePen.Freeze();

            var glowBrush = new RadialGradientBrush(
                System.Windows.Media.Color.FromArgb(ClampByte((int)(118 * flicker * mult)), 255, 192, 108),
                System.Windows.Media.Color.FromArgb(0, 255, 192, 108));
            glowBrush.Freeze();
            dc.DrawEllipse(glowBrush, null, new System.Windows.Point(cx, baseY - 3.5), 14.0 * flicker, 10.0 * flicker);

            var logBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(225 * mult)), 138, 92, 64));
            logBrush.Freeze();
            dc.PushTransform(new RotateTransform(22.0, cx, baseY - 1.2));
            dc.DrawRoundedRectangle(logBrush, outlinePen, new Rect(cx - 4.2, baseY - 2.0, 8.4, 1.8), 0.7, 0.7);
            dc.Pop();
            dc.PushTransform(new RotateTransform(-22.0, cx, baseY - 1.2));
            dc.DrawRoundedRectangle(logBrush, outlinePen, new Rect(cx - 4.2, baseY - 2.0, 8.4, 1.8), 0.7, 0.7);
            dc.Pop();

            double fh = (5.2 + Math.Sin(_time * 11.0 + prop.Seed) * 1.1) * flicker;
            var outerFlame = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(230 * mult)), 242, 132, 64));
            outerFlame.Freeze();
            var innerFlame = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * mult)), 255, 224, 128));
            innerFlame.Freeze();
            dc.DrawEllipse(outerFlame, null, new System.Windows.Point(cx, baseY - 2.2 - fh * 0.4), 2.4, fh * 0.62);
            dc.DrawEllipse(innerFlame, null, new System.Windows.Point(cx, baseY - 2.0 - fh * 0.28), 1.3, fh * 0.42);
        }

        private void DrawCandyCaneProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX)
        {
            double cx = prop.X + shakeX;
            var caneFig = new PathFigure { StartPoint = new System.Windows.Point(cx - 1.2, baseY + 0.2), IsClosed = false };
            caneFig.Segments.Add(new LineSegment(new System.Windows.Point(cx - 1.2, baseY - 8.2), true));
            caneFig.Segments.Add(new QuadraticBezierSegment(
                new System.Windows.Point(cx - 1.2, baseY - 11.8),
                new System.Windows.Point(cx + 2.5, baseY - 9.8), true));
            var caneGeo = new PathGeometry(new[] { caneFig });
            caneGeo.Freeze();

            var borderPen = new System.Windows.Media.Pen(GetThemeShadowColorBrush(ClampByte((int)(175 * mult))), 3.1)
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            borderPen.Freeze();
            var whitePen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(245 * mult)), 255, 255, 255)), 2.1)
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            whitePen.Freeze();
            var redPen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(235 * mult)), 222, 86, 92)), 2.1)
            { DashStyle = new System.Windows.Media.DashStyle(new[] { 1.4, 1.4 }, 0.0), StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            redPen.Freeze();

            dc.DrawGeometry(null, borderPen, caneGeo);
            dc.DrawGeometry(null, whitePen, caneGeo);
            dc.DrawGeometry(null, redPen, caneGeo);

            var moundBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(240 * mult)), 255, 255, 255));
            moundBrush.Freeze();
            dc.DrawEllipse(moundBrush, new System.Windows.Media.Pen(GetThemeShadowColorBrush(ClampByte((int)(135 * mult))), 0.65),
                new System.Windows.Point(cx - 1.0, baseY - 0.5), 4.0, 1.6);
        }

        private void DrawFrogLilypadProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX)
        {
            double cx = prop.X + shakeX;
            double hopY = (prop.ShakeTimer > 0.0) ? Math.Abs(Math.Sin(prop.ShakeTimer * 16.0)) * 3.5 : 0.0;
            var outlinePen = new System.Windows.Media.Pen(GetThemeShadowColorBrush(ClampByte((int)(155 * mult))), 0.7);
            outlinePen.Freeze();
            var padBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(225 * mult)), 112, 196, 138));
            padBrush.Freeze();
            dc.DrawEllipse(padBrush, outlinePen, new System.Windows.Point(cx, baseY - 0.6), 7.2, 1.8);

            var frogBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(235 * mult)), 138, 214, 132));
            frogBrush.Freeze();
            dc.DrawEllipse(frogBrush, outlinePen, new System.Windows.Point(cx, baseY - 2.2 - hopY), 2.8, 1.9);
            dc.DrawEllipse(frogBrush, outlinePen, new System.Windows.Point(cx - 1.1, baseY - 3.9 - hopY), 0.9, 0.9);
            dc.DrawEllipse(frogBrush, outlinePen, new System.Windows.Point(cx + 1.1, baseY - 3.9 - hopY), 0.9, 0.9);
        }

        private void DrawParkBenchProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX)
        {
            double cx = prop.X + shakeX;
            var outlinePen = new System.Windows.Media.Pen(GetThemeShadowColorBrush(ClampByte((int)(165 * mult))), 0.75);
            outlinePen.Freeze();
            var woodBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(225 * mult)), 178, 134, 96));
            woodBrush.Freeze();

            dc.DrawLine(outlinePen, new System.Windows.Point(cx - 6.0, baseY - 3.5), new System.Windows.Point(cx - 6.0, baseY + 0.2));
            dc.DrawLine(outlinePen, new System.Windows.Point(cx + 6.0, baseY - 3.5), new System.Windows.Point(cx + 6.0, baseY + 0.2));
            dc.DrawRoundedRectangle(woodBrush, outlinePen, new Rect(cx - 7.5, baseY - 7.4, 15.0, 2.8), 0.6, 0.6);
            dc.DrawRoundedRectangle(woodBrush, outlinePen, new Rect(cx - 8.2, baseY - 3.8, 16.4, 1.6), 0.6, 0.6);
        }

        private void DrawSpinningPinwheelProp(DrawingContext dc, GroundProp prop, double baseY, double mult)
        {
            double cx = prop.X;
            double wy = baseY - 10.5;
            var outlinePen = new System.Windows.Media.Pen(GetThemeShadowColorBrush(ClampByte((int)(165 * mult))), 0.7);
            outlinePen.Freeze();
            dc.DrawLine(outlinePen, new System.Windows.Point(cx, baseY + 0.3), new System.Windows.Point(cx, wy));

            double speed = (prop.ShakeTimer > 0.0) ? 7.5 : 2.1;
            double rotDeg = (_time * speed * 57.2958 + prop.Seed) % 360.0;
            dc.PushTransform(new RotateTransform(rotDeg, cx, wy));
            System.Windows.Media.Color[] cols =
            {
                System.Windows.Media.Color.FromArgb(ClampByte((int)(235 * mult)), 246, 174, 202),
                System.Windows.Media.Color.FromArgb(ClampByte((int)(235 * mult)), 178, 226, 246),
                System.Windows.Media.Color.FromArgb(ClampByte((int)(235 * mult)), 252, 224, 156),
                System.Windows.Media.Color.FromArgb(ClampByte((int)(235 * mult)), 178, 236, 202)
            };
            for (int b = 0; b < 4; b++)
            {
                dc.PushTransform(new RotateTransform(b * 90.0, cx, wy));
                var bFig = new PathFigure { StartPoint = new System.Windows.Point(cx, wy), IsClosed = true };
                bFig.Segments.Add(new LineSegment(new System.Windows.Point(cx + 4.4, wy - 1.8), false));
                bFig.Segments.Add(new LineSegment(new System.Windows.Point(cx + 3.6, wy + 1.4), false));
                var bGeo = new PathGeometry(new[] { bFig });
                bGeo.Freeze();
                var bb = new SolidColorBrush(cols[b]);
                bb.Freeze();
                dc.DrawGeometry(bb, outlinePen, bGeo);
                dc.Pop();
            }
            dc.Pop();
            dc.DrawEllipse(new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * mult)), 255, 255, 255)), outlinePen, new System.Windows.Point(cx, wy), 0.95, 0.95);
        }

        private void DrawStandaloneSnowmanProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX)
        {
            double cx = prop.X + shakeX;
            double r1 = 3.9;
            double r2 = 2.7;
            double c1Y = baseY - r1 * 0.68;
            double c2Y = c1Y - r1 - r2 * 0.65;

            var outlineBrush = new SolidColorBrush(GetThemeShadowColor(ClampByte((int)(145 * mult))));
            outlineBrush.Freeze();
            var outlinePen = new System.Windows.Media.Pen(outlineBrush, 0.85);
            outlinePen.Freeze();

            var snowFill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(244 * mult)), 255, 255, 255));
            snowFill.Freeze();

            // Twig arms
            var twigPen = new System.Windows.Media.Pen(outlineBrush, 0.75);
            twigPen.StartLineCap = PenLineCap.Round;
            twigPen.EndLineCap = PenLineCap.Round;
            twigPen.Freeze();
            dc.DrawLine(twigPen, new System.Windows.Point(cx - r1 * 0.85, c1Y - 0.8), new System.Windows.Point(cx - r1 * 1.55, c1Y - 2.6));
            dc.DrawLine(twigPen, new System.Windows.Point(cx + r1 * 0.85, c1Y - 0.8), new System.Windows.Point(cx + r1 * 1.55, c1Y - 2.6));

            dc.DrawEllipse(snowFill, outlinePen, new System.Windows.Point(cx, c1Y), r1, r1 * 0.90);
            dc.DrawEllipse(snowFill, outlinePen, new System.Windows.Point(cx, c2Y), r2, r2 * 0.92);

            // Cozy red scarf strip + tail
            var scarfBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(225 * mult)), 218, 98, 98));
            scarfBrush.Freeze();
            var scarfPen = new System.Windows.Media.Pen(scarfBrush, 1.35);
            scarfPen.StartLineCap = PenLineCap.Round;
            scarfPen.EndLineCap = PenLineCap.Round;
            scarfPen.Freeze();
            dc.DrawLine(scarfPen, new System.Windows.Point(cx - r2 * 0.82, c2Y + r2 * 0.72), new System.Windows.Point(cx + r2 * 0.82, c2Y + r2 * 0.72));
            dc.DrawLine(scarfPen, new System.Windows.Point(cx + r2 * 0.55, c2Y + r2 * 0.75), new System.Windows.Point(cx + r2 * 1.05, c1Y - 0.3));

            var eyeBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(225 * mult)), 48, 56, 72));
            eyeBrush.Freeze();
            dc.DrawEllipse(eyeBrush, null, new System.Windows.Point(cx - 0.95, c2Y - 0.35), 0.5, 0.5);
            dc.DrawEllipse(eyeBrush, null, new System.Windows.Point(cx + 0.95, c2Y - 0.35), 0.5, 0.5);

            var noseBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(230 * mult)), 238, 128, 72));
            noseBrush.Freeze();
            dc.DrawEllipse(noseBrush, null, new System.Windows.Point(cx + 0.35, c2Y + 0.45), 0.75, 0.45);
        }

        private void DrawMiniPineTreeProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX)
        {
            double cx = prop.X + shakeX;
            double h = prop.Height;

            var outlineBrush = new SolidColorBrush(GetThemeShadowColor(ClampByte((int)(145 * mult))));
            outlineBrush.Freeze();
            var outlinePen = new System.Windows.Media.Pen(outlineBrush, 0.75);
            outlinePen.Freeze();

            var trunkBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(210 * mult)), 138, 98, 72));
            trunkBrush.Freeze();
            dc.DrawRectangle(trunkBrush, outlinePen, new Rect(cx - 1.3, baseY - 2.6, 2.6, 3.0));

            var pineBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(228 * mult)), 94, 158, 126));
            pineBrush.Freeze();
            var snowCapBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(238 * mult)), 255, 255, 255));
            snowCapBrush.Freeze();

            for (int tier = 0; tier < 3; tier++)
            {
                double tFrac = tier / 3.0;
                double yBot = baseY - 2.2 - tier * (h * 0.25);
                double yTop = yBot - (h * 0.36);
                double halfW = 6.2 - tier * 1.45;
                var fig = new PathFigure { StartPoint = new System.Windows.Point(cx, yTop), IsClosed = true };
                fig.Segments.Add(new LineSegment(new System.Windows.Point(cx + halfW, yBot), false));
                fig.Segments.Add(new LineSegment(new System.Windows.Point(cx - halfW, yBot), false));
                var geo = new PathGeometry(new[] { fig });
                geo.Freeze();
                dc.DrawGeometry(pineBrush, outlinePen, geo);

                // Snow tip
                var capFig = new PathFigure { StartPoint = new System.Windows.Point(cx, yTop), IsClosed = true };
                capFig.Segments.Add(new LineSegment(new System.Windows.Point(cx + halfW * 0.48, yTop + (yBot - yTop) * 0.45), false));
                capFig.Segments.Add(new LineSegment(new System.Windows.Point(cx - halfW * 0.48, yTop + (yBot - yTop) * 0.45), false));
                var capGeo = new PathGeometry(new[] { capFig });
                capGeo.Freeze();
                dc.DrawGeometry(snowCapBrush, null, capGeo);
            }

            double twinkle = 0.55 + 0.45 * Math.Sin(_time * 2.6 + prop.Seed);
            var orn1 = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(230 * twinkle * mult)), 232, 108, 108));
            orn1.Freeze();
            var orn2 = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(230 * (1.2 - twinkle * 0.5) * mult)), 245, 208, 118));
            orn2.Freeze();
            dc.DrawEllipse(orn1, null, new System.Windows.Point(cx - 1.8, baseY - h * 0.36), 0.75, 0.75);
            dc.DrawEllipse(orn2, null, new System.Windows.Point(cx + 1.5, baseY - h * 0.58), 0.75, 0.75);
        }

        private void DrawMiniLampProp(DrawingContext dc, GroundProp prop, double baseY, double mult)
        {
            double cx = prop.X;
            double topY = baseY - 14.5;
            double pulse = 0.85 + 0.15 * Math.Sin(_time * 2.2 + prop.Seed) + (prop.ShakeTimer > 0 ? 0.25 : 0.0);

            var postBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(220 * mult)), 76, 92, 118));
            postBrush.Freeze();
            var postPen = new System.Windows.Media.Pen(postBrush, 1.35);
            postPen.StartLineCap = PenLineCap.Round;
            postPen.EndLineCap = PenLineCap.Round;
            postPen.Freeze();

            dc.DrawLine(postPen, new System.Windows.Point(cx, baseY + 0.4), new System.Windows.Point(cx, topY));
            dc.DrawLine(postPen, new System.Windows.Point(cx - 2.2, baseY + 0.2), new System.Windows.Point(cx + 2.2, baseY + 0.2));
            dc.DrawLine(postPen, new System.Windows.Point(cx, topY), new System.Windows.Point(cx + 3.0, topY));

            var bulbPos = new System.Windows.Point(cx + 3.0, topY + 2.1);
            var glowBrush = new RadialGradientBrush(
                System.Windows.Media.Color.FromArgb(ClampByte((int)(Math.Min(160, 105 * pulse) * mult)), 255, 218, 132),
                System.Windows.Media.Color.FromArgb(0, 255, 218, 132));
            glowBrush.Freeze();
            dc.DrawEllipse(glowBrush, null, bulbPos, 15.0 * pulse, 15.0 * pulse);

            var bulbFill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * mult)), 255, 236, 168));
            bulbFill.Freeze();
            var outlinePen = new System.Windows.Media.Pen(postBrush, 0.75);
            outlinePen.Freeze();
            dc.DrawEllipse(bulbFill, outlinePen, bulbPos, 1.75, 2.05);

            if (prop.Kind == PropKind.SnowMound)
            {
                var capBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(240 * mult)), 255, 255, 255));
                capBrush.Freeze();
                dc.DrawEllipse(capBrush, null, new System.Windows.Point(cx + 3.0, topY + 0.15), 2.1, 0.75);
            }
        }

        private void DrawMiniGiftBoxProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX)
        {
            double cx = prop.X + shakeX;
            double bounceY = (prop.ShakeTimer > 0.0) ? Math.Abs(Math.Sin(prop.ShakeTimer * 18.0)) * 2.5 : 0.0;
            var outlineBrush = new SolidColorBrush(GetThemeShadowColor(ClampByte((int)(165 * mult))));
            outlineBrush.Freeze();
            var outlinePen = new System.Windows.Media.Pen(outlineBrush, 0.75);
            outlinePen.Freeze();

            var boxBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(235 * mult)), 218, 108, 118));
            boxBrush.Freeze();
            var ribBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * mult)), 238, 204, 118));
            ribBrush.Freeze();

            var rect = new Rect(cx - 3.6, baseY - 5.8 - bounceY, 7.2, 6.0);
            dc.DrawRoundedRectangle(boxBrush, outlinePen, rect, 0.8, 0.8);
            dc.DrawRectangle(ribBrush, null, new Rect(cx - 0.65, rect.Top, 1.3, rect.Height));
            dc.DrawRectangle(ribBrush, null, new Rect(rect.Left, rect.Top + 2.3, rect.Width, 1.2));
            dc.DrawEllipse(ribBrush, outlinePen, new System.Windows.Point(cx - 1.2, rect.Top - 0.6), 1.3, 0.8);
            dc.DrawEllipse(ribBrush, outlinePen, new System.Windows.Point(cx + 1.2, rect.Top - 0.6), 1.3, 0.8);
        }

        private void DrawSnowLogProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX)
        {
            double cx = prop.X + shakeX;
            var outlineBrush = new SolidColorBrush(GetThemeShadowColor(ClampByte((int)(145 * mult))));
            outlineBrush.Freeze();
            var outlinePen = new System.Windows.Media.Pen(outlineBrush, 0.75);
            outlinePen.Freeze();

            var logBrush = (prop.Kind == PropKind.PetalPile)
                ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(210 * mult)), 198, 206, 218))
                : new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(215 * mult)), 142, 106, 82));
            logBrush.Freeze();
            dc.DrawRoundedRectangle(logBrush, outlinePen, new Rect(cx - 7.5, baseY - 3.6, 15.0, 4.2), 1.8, 1.8);

            if (prop.Kind == PropKind.SnowMound)
            {
                var capBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * mult)), 255, 255, 255));
                capBrush.Freeze();
                dc.DrawEllipse(capBrush, outlinePen, new System.Windows.Point(cx, baseY - 3.5), 6.8, 1.45);
            }
        }

        private void DrawMushroomClusterProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX)
        {
            double cx = prop.X + shakeX;
            var outlineBrush = new SolidColorBrush(GetThemeShadowColor(ClampByte((int)(155 * mult))));
            outlineBrush.Freeze();
            var outlinePen = new System.Windows.Media.Pen(outlineBrush, 0.65);
            outlinePen.Freeze();
            var stemBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * mult)), 252, 246, 236));
            stemBrush.Freeze();
            var capColor = (prop.Kind == PropKind.Puddle)
                ? System.Windows.Media.Color.FromArgb(ClampByte((int)(225 * mult)), 155, 198, 238)
                : System.Windows.Media.Color.FromArgb(ClampByte((int)(225 * mult)), 222, 118, 92);
            var capBrush = new SolidColorBrush(capColor);
            capBrush.Freeze();

            double[] ox = { -3.5, 2.2 };
            double[] mh = { 5.2, 3.8 };
            for (int i = 0; i < 2; i++)
            {
                double mx = cx + ox[i];
                double h = mh[i];
                dc.DrawRoundedRectangle(stemBrush, outlinePen, new Rect(mx - 1.1, baseY - h * 0.65, 2.2, h * 0.72), 0.7, 0.7);
                var fig = new PathFigure { StartPoint = new System.Windows.Point(mx - h * 0.62, baseY - h * 0.55), IsClosed = true };
                fig.Segments.Add(new QuadraticBezierSegment(
                    new System.Windows.Point(mx, baseY - h * 1.35),
                    new System.Windows.Point(mx + h * 0.62, baseY - h * 0.55), false));
                var geo = new PathGeometry(new[] { fig });
                geo.Freeze();
                dc.DrawGeometry(capBrush, outlinePen, geo);
            }
        }

        private void DrawMiniPumpkinProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX)
        {
            double cx = prop.X + shakeX;
            var outlineBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(175 * mult)), 138, 72, 28));
            outlineBrush.Freeze();
            var outlinePen = new System.Windows.Media.Pen(outlineBrush, 0.75);
            outlinePen.Freeze();

            var stemBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(220 * mult)), 96, 132, 72));
            stemBrush.Freeze();
            dc.DrawLine(new System.Windows.Media.Pen(stemBrush, 1.35), new System.Windows.Point(cx, baseY - 5.2), new System.Windows.Point(cx + 0.8, baseY - 7.0));

            var pumpBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(235 * mult)), 235, 138, 62));
            pumpBrush.Freeze();
            dc.DrawEllipse(pumpBrush, outlinePen, new System.Windows.Point(cx, baseY - 2.8), 4.8, 3.2);
            dc.DrawEllipse(null, outlinePen, new System.Windows.Point(cx, baseY - 2.8), 2.3, 3.15);
        }

        private void DrawFlowerSproutProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX)
        {
            double cx = prop.X;
            double sway = Math.Sin(_time * 2.0 + prop.Seed) * 1.2 + shakeX;
            var stemBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(210 * mult)), 108, 178, 132));
            stemBrush.Freeze();
            var stemPen = new System.Windows.Media.Pen(stemBrush, 1.15);
            stemPen.StartLineCap = PenLineCap.Round;
            stemPen.EndLineCap = PenLineCap.Round;
            stemPen.Freeze();
            var topPt = new System.Windows.Point(cx + sway, baseY - 7.6);
            dc.DrawLine(stemPen, new System.Windows.Point(cx, baseY + 0.4), topPt);

            var petalColor = (prop.Kind == PropKind.GrassTuft)
                ? System.Windows.Media.Color.FromArgb(ClampByte((int)(230 * mult)), 246, 238, 168)
                : System.Windows.Media.Color.FromArgb(ClampByte((int)(230 * mult)), 252, 188, 214);
            var petalBrush = new SolidColorBrush(petalColor);
            petalBrush.Freeze();
            for (int p = 0; p < 5; p++)
            {
                double a = p * (Math.PI * 2.0 / 5.0);
                dc.DrawEllipse(petalBrush, null, new System.Windows.Point(topPt.X + Math.Cos(a) * 1.6, topPt.Y + Math.Sin(a) * 1.6), 1.15, 1.15);
            }
            var centerBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(240 * mult)), 252, 224, 128));
            centerBrush.Freeze();
            dc.DrawEllipse(centerBrush, null, topPt, 1.0, 1.0);
        }

        private void DrawFireflyJarProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX)
        {
            double cx = prop.X + shakeX;
            var outlineBrush = new SolidColorBrush(GetThemeShadowColor(ClampByte((int)(160 * mult))));
            outlineBrush.Freeze();
            var outlinePen = new System.Windows.Media.Pen(outlineBrush, 0.75);
            outlinePen.Freeze();

            var jarGlow = new RadialGradientBrush(
                System.Windows.Media.Color.FromArgb(ClampByte((int)(135 * mult)), 198, 255, 175),
                System.Windows.Media.Color.FromArgb(0, 198, 255, 175));
            jarGlow.Freeze();
            dc.DrawEllipse(jarGlow, null, new System.Windows.Point(cx, baseY - 3.5), 11.0, 9.0);

            var glassFill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(135 * mult)), 228, 252, 245));
            glassFill.Freeze();
            dc.DrawRoundedRectangle(glassFill, outlinePen, new Rect(cx - 2.6, baseY - 6.0, 5.2, 6.2), 1.4, 1.4);
            dc.DrawRectangle(outlineBrush, null, new Rect(cx - 1.9, baseY - 6.8, 3.8, 1.0));

            var ffBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(235 * mult)), 225, 255, 155));
            ffBrush.Freeze();
            dc.DrawEllipse(ffBrush, null, new System.Windows.Point(cx + Math.Sin(_time * 3.1 + prop.Seed) * 1.2, baseY - 3.4 + Math.Cos(_time * 2.4) * 1.1), 0.75, 0.75);
        }

        private void DrawTinyPaperBoat(DrawingContext dc, double cx, double groundY, double mult)
        {
            var outlineBrush = new SolidColorBrush(GetThemeShadowColor(ClampByte((int)(155 * mult))));
            outlineBrush.Freeze();
            var outlinePen = new System.Windows.Media.Pen(outlineBrush, 0.65);
            outlinePen.Freeze();
            var boatBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(238 * mult)), 245, 250, 255));
            boatBrush.Freeze();

            var fig = new PathFigure { StartPoint = new System.Windows.Point(cx - 4.2, groundY - 1.6), IsClosed = true };
            fig.Segments.Add(new LineSegment(new System.Windows.Point(cx + 4.2, groundY - 1.6), false));
            fig.Segments.Add(new LineSegment(new System.Windows.Point(cx + 2.8, groundY), false));
            fig.Segments.Add(new LineSegment(new System.Windows.Point(cx - 2.8, groundY), false));
            var geo = new PathGeometry(new[] { fig });
            geo.Freeze();
            dc.DrawGeometry(boatBrush, outlinePen, geo);

            var sailFig = new PathFigure { StartPoint = new System.Windows.Point(cx - 1.6, groundY - 1.6), IsClosed = true };
            sailFig.Segments.Add(new LineSegment(new System.Windows.Point(cx, groundY - 4.0), false));
            sailFig.Segments.Add(new LineSegment(new System.Windows.Point(cx + 1.6, groundY - 1.6), false));
            var sailGeo = new PathGeometry(new[] { sailFig });
            sailGeo.Freeze();
            dc.DrawGeometry(boatBrush, outlinePen, sailGeo);
        }

        private void DrawSnowMoundProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX)
        {
            double cx = prop.X + shakeX;
            double hw = prop.Width * 0.5;
            double h = prop.Height;
            double groundY = baseY + 1.2;

            var fig = new PathFigure { StartPoint = new System.Windows.Point(cx - hw, groundY), IsClosed = true };
            fig.Segments.Add(new QuadraticBezierSegment(
                new System.Windows.Point(cx - hw * 0.45, groundY - h * 1.15),
                new System.Windows.Point(cx + hw * 0.08, groundY - h * 0.62), false));
            fig.Segments.Add(new QuadraticBezierSegment(
                new System.Windows.Point(cx + hw * 0.55, groundY - h * 0.92),
                new System.Windows.Point(cx + hw, groundY), false));
            var geo = new PathGeometry(new[] { fig });
            geo.Freeze();

            byte topA = ClampByte((int)(235 * mult));
            byte botA = ClampByte((int)(195 * mult));
            var fill = new System.Windows.Media.LinearGradientBrush(
                System.Windows.Media.Color.FromArgb(topA, 255, 255, 255),
                System.Windows.Media.Color.FromArgb(botA, 230, 242, 255),
                new System.Windows.Point(0, 0), new System.Windows.Point(0, 1));
            fill.Freeze();

            var outlineBrush = new SolidColorBrush(GetThemeShadowColor(ClampByte((int)(125 * mult))));
            outlineBrush.Freeze();
            var outlinePen = new System.Windows.Media.Pen(outlineBrush, 0.85);
            outlinePen.Freeze();

            dc.DrawGeometry(fill, outlinePen, geo);

            if (prop.SnowmanProgress > 0.05)
            {
                double sc = prop.SnowmanProgress;
                double smX = cx + hw * 0.62;
                double r1 = 3.1 * sc;
                double r2 = 2.2 * sc;
                double c1Y = baseY - r1 * 0.65;
                double c2Y = c1Y - r1 - r2 * 0.68;

                var snowFill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * mult)), 255, 255, 255));
                snowFill.Freeze();
                var smPen = new System.Windows.Media.Pen(outlineBrush, 0.75);
                smPen.Freeze();

                dc.DrawEllipse(snowFill, smPen, new System.Windows.Point(smX, c1Y), r1, r1 * 0.92);
                dc.DrawEllipse(snowFill, smPen, new System.Windows.Point(smX, c2Y), r2, r2 * 0.94);

                if (sc >= 0.45)
                {
                    var eyeBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(220 * mult)), 48, 56, 72));
                    eyeBrush.Freeze();
                    dc.DrawEllipse(eyeBrush, null, new System.Windows.Point(smX - r2 * 0.36, c2Y - r2 * 0.15), 0.48, 0.48);
                    dc.DrawEllipse(eyeBrush, null, new System.Windows.Point(smX + r2 * 0.36, c2Y - r2 * 0.15), 0.48, 0.48);

                    var noseBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(220 * mult)), 238, 128, 72));
                    noseBrush.Freeze();
                    dc.DrawEllipse(noseBrush, null, new System.Windows.Point(smX + 0.3, c2Y + r2 * 0.15), 0.65, 0.45);
                }
            }
        }

        private void DrawPuddleProp(DrawingContext dc, GroundProp prop, double baseY, double mult)
        {
            double cx = prop.X;
            double cy = baseY - 0.5;
            double rx = prop.Width * 0.5;
            double ry = prop.Height * 0.46;

            var puddleBrush = new RadialGradientBrush(
                System.Windows.Media.Color.FromArgb(ClampByte((int)(145 * mult)), 195, 228, 255),
                System.Windows.Media.Color.FromArgb(ClampByte((int)(95 * mult)), 135, 185, 232));
            puddleBrush.Freeze();

            var borderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(135 * mult)), 102, 154, 212));
            borderBrush.Freeze();
            var borderPen = new System.Windows.Media.Pen(borderBrush, 0.8);
            borderPen.Freeze();

            dc.DrawEllipse(puddleBrush, borderPen, new System.Windows.Point(cx, cy), rx, ry);

            var glintBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(165 * mult)), 255, 255, 255));
            glintBrush.Freeze();
            var glintPen = new System.Windows.Media.Pen(glintBrush, 0.85);
            glintPen.StartLineCap = PenLineCap.Round;
            glintPen.EndLineCap = PenLineCap.Round;
            glintPen.Freeze();
            dc.DrawLine(glintPen,
                new System.Windows.Point(cx - rx * 0.45, cy - ry * 0.18),
                new System.Windows.Point(cx + rx * 0.25, cy - ry * 0.18));

            if (prop.RipplePhase > 0.0)
            {
                double t = prop.RipplePhase;
                for (int r = 0; r < 2; r++)
                {
                    double rt = t - r * 0.25;
                    if (rt <= 0.0 || rt >= 1.0) continue;
                    byte ra = ClampByte((int)((1.0 - rt) * 185 * mult));
                    var rBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ra, 238, 248, 255));
                    rBrush.Freeze();
                    var rPen = new System.Windows.Media.Pen(rBrush, 0.9);
                    rPen.Freeze();
                    dc.DrawEllipse(null, rPen, new System.Windows.Point(cx, cy), rx * (0.28 + rt * 0.72), ry * (0.28 + rt * 0.72));
                }
            }
        }

        private void DrawLeafPileProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX)
        {
            var prng = new Random(prop.Seed);
            double cx = prop.X + shakeX;
            double hw = prop.Width * 0.48;
            int n = 8;

            var shadowBase = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(65 * mult)), 138, 72, 28));
            shadowBase.Freeze();
            dc.DrawEllipse(shadowBase, null, new System.Windows.Point(cx, baseY - 0.5), hw * 0.95, 2.2);

            var outlineBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(145 * mult)), 136, 68, 24));
            outlineBrush.Freeze();
            var outlinePen = new System.Windows.Media.Pen(outlineBrush, 0.6);
            outlinePen.Freeze();

            for (int i = 0; i < n; i++)
            {
                double u = ((double)i / (n - 1)) - 0.5;
                double lx = cx + u * hw * 1.45 + (prng.NextDouble() - 0.5) * 3.0;
                double arch = 1.0 - Math.Min(1.0, Math.Abs(u) * 1.9);
                double ly = baseY - 1.2 - arch * prop.Height * 0.55 - prng.NextDouble() * 1.6;
                double angle = (prng.NextDouble() - 0.5) * 95.0;
                double rx = 3.2 + prng.NextDouble() * 1.8;
                double ry = 1.7 + prng.NextDouble() * 0.9;

                System.Windows.Media.Color lc = (i % 3 == 0)
                    ? System.Windows.Media.Color.FromArgb(ClampByte((int)(218 * mult)), 228, 132, 56)
                    : (i % 3 == 1)
                        ? System.Windows.Media.Color.FromArgb(ClampByte((int)(218 * mult)), 238, 178, 74)
                        : System.Windows.Media.Color.FromArgb(ClampByte((int)(218 * mult)), 198, 92, 48);
                var lb = new SolidColorBrush(lc);
                lb.Freeze();

                dc.PushTransform(new RotateTransform(angle, lx, ly));
                dc.DrawEllipse(lb, outlinePen, new System.Windows.Point(lx, ly), rx, ry);
                dc.Pop();
            }
        }

        private void DrawPetalPileProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX)
        {
            var prng = new Random(prop.Seed);
            double cx = prop.X + shakeX;
            double hw = prop.Width * 0.46;
            int n = 9;

            var outlineBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(125 * mult)), 198, 118, 148));
            outlineBrush.Freeze();
            var outlinePen = new System.Windows.Media.Pen(outlineBrush, 0.55);
            outlinePen.Freeze();

            for (int i = 0; i < n; i++)
            {
                double u = ((double)i / (n - 1)) - 0.5;
                double px = cx + u * hw * 1.45 + (prng.NextDouble() - 0.5) * 2.8;
                double arch = 1.0 - Math.Min(1.0, Math.Abs(u) * 1.9);
                double py = baseY - 1.0 - arch * prop.Height * 0.48 - prng.NextDouble() * 1.4;
                double angle = (prng.NextDouble() - 0.5) * 110.0;
                double rx = 2.8 + prng.NextDouble() * 1.5;
                double ry = 1.5 + prng.NextDouble() * 0.8;

                System.Windows.Media.Color pc = (i % 2 == 0)
                    ? System.Windows.Media.Color.FromArgb(ClampByte((int)(215 * mult)), 252, 206, 224)
                    : System.Windows.Media.Color.FromArgb(ClampByte((int)(215 * mult)), 255, 240, 246);
                var pb = new SolidColorBrush(pc);
                pb.Freeze();

                dc.PushTransform(new RotateTransform(angle, px, py));
                dc.DrawEllipse(pb, outlinePen, new System.Windows.Point(px, py), rx, ry);
                dc.Pop();
            }
        }

        private void DrawGrassTuftProp(DrawingContext dc, GroundProp prop, double baseY, double mult, double shakeX)
        {
            var prng = new Random(prop.Seed);
            double cx = prop.X;
            int blades = 7;

            for (int i = 0; i < blades; i++)
            {
                double u = ((double)i / (blades - 1)) - 0.5;
                double bx = cx + u * prop.Width * 0.42;
                double h = prop.Height * (0.75 + prng.NextDouble() * 0.45);
                double sway = Math.Sin(_time * 1.8 + prop.Seed + i * 0.55) * 1.8 + shakeX * 1.4;
                double tipX = bx + u * 4.5 + sway;
                double tipY = baseY - h;

                var bladeCol = (i % 2 == 0)
                    ? System.Windows.Media.Color.FromArgb(ClampByte((int)(185 * mult)), 98, 198, 152)
                    : System.Windows.Media.Color.FromArgb(ClampByte((int)(185 * mult)), 138, 226, 178);
                var bladeBrush = new SolidColorBrush(bladeCol);
                bladeBrush.Freeze();
                var bladePen = new System.Windows.Media.Pen(bladeBrush, 1.1);
                bladePen.StartLineCap = PenLineCap.Round;
                bladePen.EndLineCap = PenLineCap.Round;
                bladePen.Freeze();

                var fig = new PathFigure { StartPoint = new System.Windows.Point(bx, baseY + 0.5), IsClosed = false };
                fig.Segments.Add(new QuadraticBezierSegment(
                    new System.Windows.Point(bx + u * 1.5, baseY - h * 0.55),
                    new System.Windows.Point(tipX, tipY), true));
                var geo = new PathGeometry(new[] { fig });
                geo.Freeze();
                dc.DrawGeometry(null, bladePen, geo);
            }
        }

        private void SpawnPropBursts(int kind, double x, double y, int count)
        {
            for (int i = 0; i < count; i++)
            {
                double spread = (_rng.NextDouble() - 0.5);
                double speedY = (kind == 4)
                    ? -(0.35 + _rng.NextDouble() * 0.55)
                    : -(0.95 + _rng.NextDouble() * 1.35);
                _propBursts.Add(new PropBurst
                {
                    X = x + spread * 8.0,
                    Y = y,
                    Vx = spread * 1.85,
                    Vy = speedY,
                    Size = (kind == 2 || kind == 3) ? (3.2 + _rng.NextDouble() * 1.8) : (1.3 + _rng.NextDouble() * 1.4),
                    Life = 0.0,
                    MaxLife = (kind == 4) ? (1.1 + _rng.NextDouble() * 0.6) : (0.65 + _rng.NextDouble() * 0.45),
                    Angle = _rng.NextDouble() * Math.PI * 2.0,
                    Spin = (_rng.NextDouble() - 0.5) * 0.16,
                    Kind = kind,
                    Variant = _rng.Next(3)
                });
            }
        }
    }
}