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
        private enum CritterState
        {
            Perch,
            Hop,
            FlyArc,
            DiveTaskbar,
            FloorHop
        }

        private CritterState _critterState = CritterState.Perch;
        private double _critterX = 520.0;
        private double _critterY = 0.0;
        private double _critterDir = -1.0;
        private double _critterTimer = 0.0;
        private double _critterDuration = 2.4;
        private double _critterStartX = 520.0;
        private double _critterStartY = 0.0;
        private double _critterEndX = 520.0;
        private double _critterEndY = 0.0;
        private double _critterArcH = 18.0;
        private bool _critterInitialized = false;

        private void InitCritter()
        {
            double logicalW = Math.Max(400.0, _widthPx / Math.Max(0.5, _dpiScaleX));
            _critterX = (_groundProps.Count > 2) ? _groundProps[2].X : (logicalW * 0.55);
            _critterY = 0.0;
            _critterDir = -1.0;
            _critterState = CritterState.Perch;
            _critterTimer = 0.0;
            _critterDuration = 2.2;
            _critterInitialized = true;
        }

        private void UpdateAndDrawCritter(DrawingContext dc, double logicalW, double logicalH, double baseY, double mult)
        {
            if (!_critterInitialized) InitCritter();

            const double dt = 0.033;
            double floorDrop = Math.Max(20.0, logicalH - baseY - 2.0);
            _critterTimer += dt;
            double t = _critterDuration > 0.0 ? Math.Min(1.0, _critterTimer / _critterDuration) : 1.0;

            if (_critterState == CritterState.Perch)
            {
                _critterY = 0.0;
                if (t >= 1.0)
                {
                    _critterTimer = 0.0;
                    double roll = _rng.NextDouble();
                    if (roll < 0.35)
                    {
                        _critterStartX = _critterX;
                        _critterEndX = Math.Max(40.0, Math.Min(logicalW - 40.0, _critterX + (_rng.NextDouble() < 0.5 ? 1 : -1) * (24.0 + _rng.NextDouble() * 32.0)));
                        _critterDir = (_critterEndX >= _critterStartX) ? 1.0 : -1.0;
                        _critterState = CritterState.Hop;
                        _critterDuration = 0.55;
                    }
                    else if (roll < 0.78 || _groundProps.Count == 0)
                    {
                        _critterStartX = _critterX;
                        _critterStartY = 0.0;
                        if (_groundProps.Count > 0 && _rng.NextDouble() < 0.75)
                        {
                            _critterEndX = _groundProps[_rng.Next(_groundProps.Count)].X;
                        }
                        else
                        {
                            _critterEndX = logicalW * (0.10 + _rng.NextDouble() * 0.80);
                        }
                        _critterEndY = 0.0;
                        _critterArcH = 16.0 + _rng.NextDouble() * 20.0;
                        _critterDir = (_critterEndX >= _critterStartX) ? 1.0 : -1.0;
                        _critterState = CritterState.FlyArc;
                        _critterDuration = Math.Max(1.0, Math.Abs(_critterEndX - _critterStartX) / 85.0);
                    }
                    else
                    {
                        _critterStartX = _critterX;
                        _critterStartY = 0.0;
                        _critterEndX = Math.Max(60.0, Math.Min(logicalW - 60.0, _critterX + (_rng.NextDouble() - 0.5) * 90.0));
                        _critterEndY = floorDrop;
                        _critterArcH = 12.0;
                        _critterDir = (_critterEndX >= _critterStartX) ? 1.0 : -1.0;
                        _critterState = CritterState.DiveTaskbar;
                        _critterDuration = 0.85;
                    }
                }
            }
            else if (_critterState == CritterState.Hop)
            {
                _critterX = _critterStartX + (_critterEndX - _critterStartX) * t;
                _critterY = -Math.Sin(t * Math.PI) * 5.2;
                if (t >= 1.0)
                {
                    _critterY = 0.0;
                    _critterState = CritterState.Perch;
                    _critterTimer = 0.0;
                    _critterDuration = 1.6 + _rng.NextDouble() * 2.4;
                }
            }
            else if (_critterState == CritterState.FlyArc)
            {
                _critterX = _critterStartX + (_critterEndX - _critterStartX) * t;
                _critterY = _critterStartY + (_critterEndY - _critterStartY) * t - Math.Sin(t * Math.PI) * _critterArcH;
                if (t >= 1.0)
                {
                    _critterY = _critterEndY;
                    _critterState = (_critterEndY > 5.0) ? CritterState.FloorHop : CritterState.Perch;
                    _critterTimer = 0.0;
                    _critterDuration = 1.6 + _rng.NextDouble() * 2.2;
                }
            }
            else if (_critterState == CritterState.DiveTaskbar)
            {
                _critterX = _critterStartX + (_critterEndX - _critterStartX) * t;
                _critterY = floorDrop * (t * t) - Math.Sin(t * Math.PI) * _critterArcH;
                if (t >= 1.0)
                {
                    _critterY = floorDrop;
                    _critterState = CritterState.FloorHop;
                    _critterTimer = 0.0;
                    _critterDuration = 2.8 + _rng.NextDouble() * 2.0;
                    SpawnPropBursts(GetBurstKindForTheme(), _critterX, baseY + floorDrop - 2.0, 2);
                }
            }
            else if (_critterState == CritterState.FloorHop)
            {
                double hopCycle = (_critterTimer * 2.2) % 1.0;
                _critterX += _critterDir * 16.0 * dt;
                if (_critterX < 40.0) { _critterX = 40.0; _critterDir = 1.0; }
                else if (_critterX > logicalW - 40.0) { _critterX = logicalW - 40.0; _critterDir = -1.0; }
                _critterY = floorDrop - Math.Sin(hopCycle * Math.PI) * 3.8;

                if (t >= 1.0)
                {
                    _critterStartX = _critterX;
                    _critterStartY = floorDrop;
                    _critterEndX = Math.Max(65.0, Math.Min(logicalW - 65.0, _critterX + (_rng.NextDouble() - 0.5) * 110.0));
                    _critterEndY = 0.0;
                    _critterArcH = 22.0;
                    _critterDir = (_critterEndX >= _critterStartX) ? 1.0 : -1.0;
                    _critterState = CritterState.FlyArc;
                    _critterTimer = 0.0;
                    _critterDuration = 1.05;
                }
            }

            DrawCritterSprite(dc, baseY, floorDrop, mult);
        }

        private void DrawCritterSprite(DrawingContext dc, double baseY, double floorDrop, double mult)
        {
            double cy = baseY - 3.6 + _critterY;
            double cx = _critterX;
            bool isFlying = (_critterState == CritterState.FlyArc || _critterState == CritterState.DiveTaskbar);
            double effectiveMult = (_critterY > 4.0) ? (mult * 0.90) : mult;

            var outlineBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(205 * effectiveMult)), 72, 88, 114));
            outlineBrush.Freeze();
            var outlinePen = new System.Windows.Media.Pen(outlineBrush, 0.8);
            outlinePen.Freeze();

            if (!isFlying)
            {
                double groundY = (_critterState == CritterState.FloorHop) ? (baseY + floorDrop - 1.2) : (baseY - 1.2);
                var shBrush = new SolidColorBrush(GetThemeShadowColor(ClampByte((int)(85 * effectiveMult))));
                shBrush.Freeze();
                dc.DrawEllipse(shBrush, null, new System.Windows.Point(cx, groundY), 2.8, 0.9);
            }

            PropKind kind = GetThemePropKind();
            if (kind == PropKind.PetalPile)
            {
                // Pastel Butterfly
                double flap = 0.30 + 0.70 * Math.Abs(Math.Sin(_time * (isFlying ? 18.0 : 5.5)));
                var wingBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(228 * effectiveMult)), 244, 178, 218));
                wingBrush.Freeze();
                dc.DrawEllipse(wingBrush, outlinePen, new System.Windows.Point(cx - 2.0 * flap, cy - 1.0), 2.4 * flap, 2.0);
                dc.DrawEllipse(wingBrush, outlinePen, new System.Windows.Point(cx + 2.0 * flap, cy - 1.0), 2.4 * flap, 2.0);
                var bodyBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(230 * effectiveMult)), 88, 78, 102));
                bodyBrush.Freeze();
                dc.DrawEllipse(bodyBrush, null, new System.Windows.Point(cx, cy), 0.7, 2.2);
                return;
            }

            if (kind == PropKind.LeafPile)
            {
                // Cute Squirrel with fluffy curved C-tail
                var furBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(235 * effectiveMult)), 210, 124, 78));
                furBrush.Freeze();
                var bellyBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(238 * effectiveMult)), 250, 234, 214));
                bellyBrush.Freeze();

                var tailFig = new PathFigure { StartPoint = new System.Windows.Point(cx - _critterDir * 1.8, cy + 1.0), IsClosed = false };
                tailFig.Segments.Add(new QuadraticBezierSegment(
                    new System.Windows.Point(cx - _critterDir * 6.2, cy - 1.0),
                    new System.Windows.Point(cx - _critterDir * 3.8, cy - 4.2), true));
                var tailGeo = new PathGeometry(new[] { tailFig });
                tailGeo.Freeze();
                var tailOutline = new System.Windows.Media.Pen(outlineBrush, 3.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                tailOutline.Freeze();
                var tailPen = new System.Windows.Media.Pen(furBrush, 2.1) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                tailPen.Freeze();
                dc.DrawGeometry(null, tailOutline, tailGeo);
                dc.DrawGeometry(null, tailPen, tailGeo);

                dc.DrawEllipse(furBrush, outlinePen, new System.Windows.Point(cx, cy), 3.0, 2.4);
                dc.DrawEllipse(bellyBrush, null, new System.Windows.Point(cx + _critterDir * 0.8, cy + 0.5), 1.5, 1.4);
                dc.DrawEllipse(furBrush, outlinePen, new System.Windows.Point(cx + _critterDir * 2.2, cy - 2.2), 2.1, 1.9);
                dc.DrawEllipse(outlineBrush, null, new System.Windows.Point(cx + _critterDir * 2.9, cy - 2.4), 0.5, 0.5);
                return;
            }

            if (kind == PropKind.Puddle)
            {
                // Golden Duckling
                var duckBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(240 * effectiveMult)), 246, 220, 120));
                duckBrush.Freeze();
                var billBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(240 * effectiveMult)), 238, 138, 68));
                billBrush.Freeze();
                dc.DrawEllipse(duckBrush, outlinePen, new System.Windows.Point(cx, cy), 3.1, 2.3);
                dc.DrawEllipse(duckBrush, outlinePen, new System.Windows.Point(cx + _critterDir * 2.2, cy - 2.1), 2.0, 1.9);
                dc.DrawEllipse(billBrush, outlinePen, new System.Windows.Point(cx + _critterDir * 4.0, cy - 1.9), 1.25, 0.65);
                dc.DrawEllipse(outlineBrush, null, new System.Windows.Point(cx + _critterDir * 2.7, cy - 2.4), 0.45, 0.45);
                return;
            }

            if (kind == PropKind.GrassTuft)
            {
                // Glowing Meadow Firefly-Bird
                var glowBrush = new RadialGradientBrush(
                    System.Windows.Media.Color.FromArgb(ClampByte((int)(130 * effectiveMult)), 190, 255, 175),
                    System.Windows.Media.Color.FromArgb(0, 190, 255, 175));
                glowBrush.Freeze();
                dc.DrawEllipse(glowBrush, null, new System.Windows.Point(cx, cy), 7.5, 7.5);
                var mintBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(238 * effectiveMult)), 162, 238, 195));
                mintBrush.Freeze();
                dc.DrawEllipse(mintBrush, outlinePen, new System.Windows.Point(cx, cy), 2.8, 2.3);
                dc.DrawEllipse(outlineBrush, null, new System.Windows.Point(cx + _critterDir * 1.4, cy - 0.5), 0.48, 0.48);
                return;
            }

            // Winter Robin (SnowMound)
            var bellyWhite = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(244 * effectiveMult)), 255, 255, 255));
            bellyWhite.Freeze();
            var robinChest = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(236 * effectiveMult)), 217, 124, 100));
            robinChest.Freeze();
            var wingSlate = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(225 * effectiveMult)), 126, 152, 186));
            wingSlate.Freeze();
            var beakOrange = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(240 * effectiveMult)), 238, 148, 72));
            beakOrange.Freeze();

            double wingYOff = isFlying ? Math.Sin(_time * 24.0) * 2.2 : 0.0;
            dc.DrawEllipse(bellyWhite, outlinePen, new System.Windows.Point(cx, cy), 3.1, 2.6);
            dc.DrawEllipse(robinChest, null, new System.Windows.Point(cx + _critterDir * 1.1, cy - 0.1), 1.8, 1.8);
            dc.DrawEllipse(wingSlate, outlinePen, new System.Windows.Point(cx - _critterDir * 0.8, cy - 0.3 + wingYOff), 2.1, 1.3);

            // Beak & eye
            dc.DrawEllipse(beakOrange, null, new System.Windows.Point(cx + _critterDir * 3.5, cy - 0.7), 1.05, 0.55);
            dc.DrawEllipse(outlineBrush, null, new System.Windows.Point(cx + _critterDir * 1.8, cy - 1.1), 0.48, 0.48);

            if (_critterState == CritterState.Perch && _critterTimer < 0.70)
            {
                DrawMiniEmote(dc, 2, cx + _critterDir * 2.2, cy - 5.2, effectiveMult * (1.0 - _critterTimer / 0.70));
            }
        }
    }
}