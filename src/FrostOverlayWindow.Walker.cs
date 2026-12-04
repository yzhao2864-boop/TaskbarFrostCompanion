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
        private void RecordAction(WalkerState st)
        {
            _recentActions.Enqueue(st);
            while (_recentActions.Count > 5) _recentActions.Dequeue();
        }

        private bool WasRecent(WalkerState st)
        {
            foreach (var item in _recentActions)
            {
                if (item == st) return true;
            }
            return false;
        }

        private WalkerState PickNextTopSpecialAction()
        {
            var pool = new List<WalkerState>
            {
                WalkerState.DriveVehicle,
                WalkerState.DropIntoTaskbar,
                WalkerState.ShimmyAlongRim,
                WalkerState.SwingRope,
                WalkerState.Cartwheel,
                WalkerState.FlyBalloon,
                WalkerState.SipCocoa,
                WalkerState.Handstand,
                WalkerState.DanceTwirl,
                WalkerState.SleepyNap,
                WalkerState.LookUp,
                WalkerState.SitRest,
                WalkerState.ParachuteDrop
            };
            if (GetThemePropKind() == PropKind.SnowMound)
            {
                pool.Add(WalkerState.RollSnowball);
                pool.Add(WalkerState.ThrowSnowball);
                pool.Add(WalkerState.SnowAngel);
            }

            var filtered = new List<WalkerState>();
            for (int i = 0; i < pool.Count; i++)
            {
                if (!WasRecent(pool[i])) filtered.Add(pool[i]);
            }
            List<WalkerState> choices = filtered.Count > 0 ? filtered : pool;
            WalkerState chosen = choices[_rng.Next(choices.Count)];
            RecordAction(chosen);
            return chosen;
        }

        private void UpdateAndDrawWalker(DrawingContext dc, double logicalW, double logicalH, double baseY, double mult)
        {
            const double dt = 0.033;
            double floorDrop = Math.Max(20.0, logicalH - baseY - 2.0);
            _walkerIdleCooldown = Math.Max(0.0, _walkerIdleCooldown - dt);
            _walkerCursorCooldown = Math.Max(0.0, _walkerCursorCooldown - dt);
            _walkerFootprintTimer = Math.Max(0.0, _walkerFootprintTimer - dt);
            _walkerDriveCooldown = Math.Max(0.0, _walkerDriveCooldown - dt);
            _walkerDriveTrailTimer = Math.Max(0.0, _walkerDriveTrailTimer - dt);
            _walkerSpecialCooldown = Math.Max(0.0, _walkerSpecialCooldown - dt);
            if (_walkerOnBottomFloor) _walkerFloorTimer = Math.Max(0.0, _walkerFloorTimer - dt);

            if (_thrownBall.Active)
            {
                _thrownBall.X += _thrownBall.Vx;
                _thrownBall.Y += _thrownBall.Vy;
                _thrownBall.Vy += 0.14;
                if (_thrownBall.Y >= baseY - 1.5 || _thrownBall.X < 6.0 || _thrownBall.X > logicalW - 6.0)
                {
                    _thrownBall.Active = false;
                    SpawnPropBursts(0, _thrownBall.X, baseY - 2.5, 6);
                }
            }

            if ((_walkerState == WalkerState.Walking || _walkerState == WalkerState.TaskbarFloorWalk) && _walkerCursorCooldown <= 0.0)
            {
                POINT pt;
                if (GetCursorPos(out pt))
                {
                    double cursorX = (pt.X - _trayLeftPx) / _dpiScaleX;
                    double cursorY = (pt.Y - (_trayTopPx - _skyHeightPx)) / _dpiScaleY;
                    double curCharY = baseY + _walkerVerticalOffset;
                    if (Math.Abs(cursorX - _walkerX) < 34.0 && cursorY >= curCharY - 46.0 && cursorY <= curCharY + 14.0)
                    {
                        _walkerState = WalkerState.WaveCursor;
                        _walkerDir = (cursorX >= _walkerX) ? 1.0 : -1.0;
                        _walkerStateTime = 0.0;
                        _walkerStateDuration = 1.45;
                        _walkerCursorCooldown = 9.0;
                        _walkerActionFired = false;
                    }
                }
            }

            if (_walkerState == WalkerState.Walking)
            {
                _walkerOnBottomFloor = false;
                _walkerVerticalOffset = 0.0;
                _walkerX += _walkerDir * 21.0 * dt;
                _walkerPhase += dt * 7.2;
                _walkerJumpY = 0.0;
                _walkerFallY = 0.0;
                _walkerTiltDeg = 0.0;
                _walkerInVehicle = false;

                if (_walkerX < 46.0)
                {
                    _walkerX = 46.0;
                    _walkerDir = 1.0;
                }
                else if (_walkerX > logicalW - 46.0)
                {
                    _walkerX = logicalW - 46.0;
                    _walkerDir = -1.0;
                }

                if (_walkerSpecialCooldown <= 0.0 && _walkerX > 90.0 && _walkerX < logicalW - 90.0)
                {
                    WalkerState special = PickNextTopSpecialAction();
                    _walkerSpecialCooldown = 7.5 + _rng.NextDouble() * 5.5;
                    _walkerStateTime = 0.0;
                    _walkerActionFired = false;
                    _walkerTargetPropIdx = -1;

                    switch (special)
                    {
                        case WalkerState.DriveVehicle:
                            _walkerState = WalkerState.DriveVehicle;
                            _walkerInVehicle = true;
                            _snowplowLivery = (_snowplowLivery + 1) % 4;
                            _walkerStateDuration = 9.0;
                            _walkerDriveCooldown = 14.0;
                            SpawnPropBursts(GetBurstKindForTheme(), _walkerX, baseY - 4.0, 4);
                            break;
                        case WalkerState.ParachuteDrop:
                            _walkerState = WalkerState.ParachuteDrop;
                            _walkerStateDuration = 3.2;
                            _walkerJumpY = 56.0;
                            break;
                        case WalkerState.DropIntoTaskbar:
                            _walkerState = WalkerState.DropIntoTaskbar;
                            _walkerStateDuration = 0.72;
                            break;
                        case WalkerState.ShimmyAlongRim:
                            _walkerState = WalkerState.ShimmyAlongRim;
                            _walkerStateDuration = 2.8;
                            break;
                        case WalkerState.SwingRope:
                            _ropeAnchorX = _walkerX;
                            _walkerState = WalkerState.SwingRope;
                            _walkerStateDuration = 2.5;
                            break;
                        case WalkerState.Cartwheel:
                            _walkerState = WalkerState.Cartwheel;
                            _walkerStateDuration = 1.45;
                            break;
                        case WalkerState.FlyBalloon:
                            _walkerState = WalkerState.FlyBalloon;
                            _walkerStateDuration = 3.6;
                            break;
                        case WalkerState.SipCocoa:
                            _walkerState = WalkerState.SipCocoa;
                            _walkerStateDuration = 2.8;
                            break;
                        case WalkerState.Handstand:
                            _walkerState = WalkerState.Handstand;
                            _walkerStateDuration = 1.9;
                            break;
                        case WalkerState.SnowAngel:
                            _walkerState = WalkerState.SnowAngel;
                            _walkerStateDuration = 2.6;
                            break;
                        case WalkerState.RollSnowball:
                            _walkerState = WalkerState.RollSnowball;
                            _walkerStateDuration = 2.6;
                            _snowballRadius = 1.8;
                            break;
                        case WalkerState.ThrowSnowball:
                            _walkerState = WalkerState.ThrowSnowball;
                            _walkerStateDuration = 1.35;
                            break;
                        case WalkerState.DanceTwirl:
                            _walkerState = WalkerState.DanceTwirl;
                            _walkerStateDuration = 2.0;
                            break;
                        case WalkerState.SleepyNap:
                            _walkerState = WalkerState.SleepyNap;
                            _walkerStateDuration = 3.8;
                            break;
                        case WalkerState.LookUp:
                            _walkerState = WalkerState.LookUp;
                            _walkerStateDuration = 2.4;
                            break;
                        default:
                            _walkerState = WalkerState.SitRest;
                            _walkerStateDuration = 3.4;
                            break;
                    }
                }
                else
                {
                    if ((_theme == VisualTheme.WinterFrost || _theme == VisualTheme.RainRipples) && _walkerFootprintTimer <= 0.0)
                    {
                        _footprints.Add(new Footprint { X = _walkerX, Life = 0.0, MaxLife = 3.2 });
                        if (_footprints.Count > 28) _footprints.RemoveAt(0);
                        _walkerFootprintTimer = 0.42;
                    }

                    for (int i = 0; i < _groundProps.Count; i++)
                    {
                        var prop = _groundProps[i];
                        if (prop.Cooldown > 0.0) continue;
                        double dx = prop.X - _walkerX;
                        if (Math.Abs(dx) <= prop.Width * 0.45 + 6.0 && dx * _walkerDir >= -4.0)
                        {
                            prop.Cooldown = 14.0;
                            _groundProps[i] = prop;
                            _walkerTargetPropIdx = i;
                            _walkerStateTime = 0.0;
                            _walkerActionFired = false;

                            if (prop.Variant == 3 && prop.Kind != PropKind.GrassTuft)
                            {
                                if (_rng.NextDouble() < 0.65) { _walkerState = WalkerState.WarmHands; _walkerStateDuration = 2.6; }
                                else { _walkerState = WalkerState.SipCocoa; _walkerStateDuration = 2.8; }
                            }
                            else if ((prop.Kind == PropKind.SnowMound && prop.Variant == 8) ||
                                     (prop.Kind == PropKind.LeafPile && prop.Variant == 4) ||
                                     (prop.Kind == PropKind.GrassTuft && prop.Variant == 4))
                            {
                                if (_rng.NextDouble() < 0.60) { _walkerState = WalkerState.WarmHands; _walkerStateDuration = 2.6; }
                                else { _walkerState = WalkerState.SipCocoa; _walkerStateDuration = 2.8; }
                            }
                            else if (prop.Kind == PropKind.SnowMound && prop.Variant == 6)
                            {
                                if (_rng.NextDouble() < 0.55) { _walkerState = WalkerState.SipCocoa; _walkerStateDuration = 2.8; }
                                else { _walkerState = WalkerState.WaveCursor; _walkerStateDuration = 1.5; }
                            }
                            else if ((prop.Kind == PropKind.SnowMound && (prop.Variant == 7 || prop.Variant == 9)) ||
                                     (prop.Kind == PropKind.LeafPile && prop.Variant == 5))
                            {
                                double rp = _rng.NextDouble();
                                if (rp < 0.35) { _walkerState = WalkerState.Cartwheel; _walkerStateDuration = 1.45; }
                                else if (rp < 0.70) { _walkerState = WalkerState.Handstand; _walkerStateDuration = 1.9; }
                                else { _walkerState = WalkerState.HopOver; _walkerStateDuration = 0.78; }
                            }
                            else if ((prop.Kind == PropKind.Puddle && prop.Variant == 5) ||
                                     (prop.Kind == PropKind.PetalPile && prop.Variant == 4) ||
                                     (prop.Kind == PropKind.GrassTuft && prop.Variant == 2))
                            {
                                if (_rng.NextDouble() < 0.60) { _walkerState = WalkerState.SitRest; _walkerStateDuration = 3.2; }
                                else { _walkerState = WalkerState.SipCocoa; _walkerStateDuration = 2.8; }
                            }
                            else if ((prop.Kind == PropKind.PetalPile || prop.Kind == PropKind.GrassTuft) && prop.Variant == 5)
                            {
                                var pp = _groundProps[i];
                                pp.ShakeTimer = 2.2;
                                _groundProps[i] = pp;
                                _walkerState = WalkerState.DanceTwirl;
                                _walkerStateDuration = 2.0;
                            }
                            else if (prop.Kind == PropKind.Puddle && prop.Variant == 4)
                            {
                                var pp = _groundProps[i];
                                pp.ShakeTimer = 1.1;
                                _groundProps[i] = pp;
                                _walkerState = WalkerState.SplashPuddle;
                                _walkerStateDuration = 1.45;
                            }
                            else if (prop.Kind == PropKind.SnowMound && prop.Variant == 2)
                            {
                                if (_rng.NextDouble() < 0.60) { _walkerState = WalkerState.KickPile; _walkerStateDuration = 1.35; }
                                else { _walkerState = WalkerState.SleepyNap; _walkerStateDuration = 3.4; }
                            }
                            else if (prop.Kind == PropKind.SnowMound && prop.Variant == 4)
                            {
                                if (_rng.NextDouble() < 0.60) { _walkerState = WalkerState.HopOver; _walkerStateDuration = 0.78; }
                                else { _walkerState = WalkerState.DanceTwirl; _walkerStateDuration = 2.0; }
                            }
                            else if (prop.Kind == PropKind.SnowMound && prop.Variant == 5)
                            {
                                if (_rng.NextDouble() < 0.65) { _walkerState = WalkerState.SitRest; _walkerStateDuration = 3.2; }
                                else { _walkerState = WalkerState.HopOver; _walkerStateDuration = 0.78; }
                            }
                            else if (prop.Kind == PropKind.SnowMound && prop.Variant == 1)
                            {
                                double r = _rng.NextDouble();
                                if (r < 0.35) { _walkerState = WalkerState.ThrowSnowball; _walkerStateDuration = 1.35; }
                                else if (r < 0.68) { _walkerState = WalkerState.DanceTwirl; _walkerStateDuration = 1.9; }
                                else { _walkerState = WalkerState.WaveCursor; _walkerStateDuration = 1.45; }
                            }
                            else
                            {
                                switch (prop.Kind)
                                {
                                    case PropKind.SnowMound:
                                        if (_rng.NextDouble() < 0.55) { _walkerState = WalkerState.PlaySnow; _walkerStateDuration = 2.3; }
                                        else { _walkerState = WalkerState.HopOver; _walkerStateDuration = 0.78; }
                                        break;
                                    case PropKind.Puddle:
                                        if (_rng.NextDouble() < 0.60) { _walkerState = WalkerState.SplashPuddle; _walkerStateDuration = 1.45; }
                                        else { _walkerState = WalkerState.HopOver; _walkerStateDuration = 0.78; }
                                        break;
                                    case PropKind.LeafPile:
                                    case PropKind.PetalPile:
                                        if (_rng.NextDouble() < 0.65) { _walkerState = WalkerState.KickPile; _walkerStateDuration = 1.35; }
                                        else { _walkerState = WalkerState.HopOver; _walkerStateDuration = 0.78; }
                                        break;
                                    case PropKind.GrassTuft:
                                        _walkerState = WalkerState.BrushGrass;
                                        _walkerStateDuration = 1.65;
                                        break;
                                }
                            }
                            break;
                        }
                    }

                    if (_walkerState == WalkerState.Walking && _walkerIdleCooldown <= 0.0)
                    {
                        double rIdle = _rng.NextDouble();
                        if (rIdle < 0.36) { _walkerState = WalkerState.LookUp; _walkerStateDuration = 2.4; }
                        else if (rIdle < 0.72) { _walkerState = WalkerState.SitRest; _walkerStateDuration = 3.4; }
                        else { _walkerState = WalkerState.DanceTwirl; _walkerStateDuration = 2.0; }
                        _walkerStateTime = 0.0;
                        _walkerActionFired = false;
                        _walkerIdleCooldown = 14.0 + _rng.NextDouble() * 10.0;
                    }
                }
            }
            else if (_walkerState == WalkerState.TaskbarFloorWalk)
            {
                _walkerOnBottomFloor = true;
                _walkerVerticalOffset = floorDrop;
                _walkerJumpY = 0.0;
                _walkerX += _walkerDir * 22.0 * dt;
                _walkerPhase += dt * 7.5;
                if (_walkerX < 42.0) { _walkerX = 42.0; _walkerDir = 1.0; }
                else if (_walkerX > logicalW - 42.0) { _walkerX = logicalW - 42.0; _walkerDir = -1.0; }

                if (_walkerFloorTimer <= 0.0)
                {
                    _walkerStateTime = 0.0;
                    _walkerActionFired = false;
                    if (_rng.NextDouble() < 0.50)
                    {
                        _walkerState = WalkerState.JumpUpToTop;
                        _walkerStateDuration = 0.82;
                    }
                    else
                    {
                        _walkerClimbStartOffset = floorDrop;
                        _walkerState = WalkerState.ClimbUp;
                        _walkerStateDuration = 1.25;
                    }
                }
                else if (_rng.NextDouble() < 0.022)
                {
                    _walkerStateTime = 0.0;
                    _walkerActionFired = false;
                    double pickFloor = _rng.NextDouble();
                    if (pickFloor < 0.45)
                    {
                        _walkerState = WalkerState.TaskbarIceSkate;
                        _walkerStateDuration = 3.6 + _rng.NextDouble() * 1.0;
                    }
                    else if (pickFloor < 0.78)
                    {
                        _walkerState = WalkerState.TaskbarSleighZoom;
                        _walkerInVehicle = true;
                        _walkerStateDuration = 3.8;
                    }
                    else
                    {
                        _walkerState = WalkerState.TaskbarPeekBottom;
                        _walkerStateDuration = 2.1;
                    }
                }
            }
            else
            {
                _walkerStateTime += dt;
                double t = _walkerStateDuration > 0.0 ? Math.Min(1.0, _walkerStateTime / _walkerStateDuration) : 1.0;

                if (_walkerState == WalkerState.DriveVehicle)
                {
                    _walkerInVehicle = true;
                    _walkerX += _walkerDir * 72.0 * dt;
                    _walkerJumpY = Math.Abs(Math.Sin(_time * 16.0)) * 1.1;
                    _walkerFallY = 0.0;
                    _walkerTiltDeg = 0.0;

                    if (_walkerDriveTrailTimer <= 0.0)
                    {
                        _walkerDriveTrailTimer = 0.11;
                        SpawnPropBursts(GetBurstKindForTheme(), _walkerX - _walkerDir * 12.0, baseY - 3.0, 2);
                    }

                    for (int i = 0; i < _groundProps.Count; i++)
                    {
                        var prop = _groundProps[i];
                        if (Math.Abs(prop.X - _walkerX) <= prop.Width * 0.45 && prop.ShakeTimer <= 0.05)
                        {
                            prop.ShakeTimer = 0.35;
                            if (prop.Kind == PropKind.Puddle && prop.RipplePhase <= 0.0) prop.RipplePhase = 0.01;
                            _groundProps[i] = prop;
                        }
                    }

                    bool atEdge = (_walkerDir < 0 && _walkerX <= 22.0) || (_walkerDir > 0 && _walkerX >= logicalW - 22.0);
                    if (atEdge)
                    {
                        _walkerStateTime = 0.0;
                        _walkerActionFired = false;
                        _walkerJumpY = 0.0;
                        if (_rng.NextDouble() < 0.60)
                        {
                            _walkerState = WalkerState.EdgeTumbleFall;
                            _walkerStateDuration = 2.1;
                            _walkerFallY = 0.0;
                            _walkerTiltDeg = 0.0;
                            SpawnPropBursts(GetBurstKindForTheme(), _walkerX, baseY - 3.0, 12);
                        }
                        else
                        {
                            _walkerState = WalkerState.EdgeHangClimb;
                            _walkerInVehicle = false;
                            _walkerStateDuration = 1.9;
                            _walkerFallY = 12.0;
                            _walkerTiltDeg = 0.0;
                            _walkerX = (_walkerX < logicalW * 0.5) ? 18.0 : (logicalW - 18.0);
                        }
                    }
                    else if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerState = WalkerState.Walking;
                        _walkerInVehicle = false;
                        _walkerJumpY = 0.0;
                        _walkerTiltDeg = 0.0;
                        _walkerTargetPropIdx = -1;
                        _walkerActionFired = false;
                    }
                }
                else if (_walkerState == WalkerState.EdgeTumbleFall)
                {
                    if (_walkerStateTime <= 0.85)
                    {
                        double tFall = Math.Min(1.0, _walkerStateTime / 0.85);
                        _walkerX = Math.Max(6.0, Math.Min(logicalW - 6.0, _walkerX + _walkerDir * 18.0 * dt));
                        _walkerFallY = tFall * tFall * 58.0;
                        _walkerTiltDeg = _walkerDir * Math.Min(82.0, tFall * 95.0);
                    }
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerX = logicalW * (0.18 + _rng.NextDouble() * 0.64);
                        _walkerDir = (_rng.NextDouble() < 0.5) ? 1.0 : -1.0;
                        _walkerInVehicle = false;
                        _walkerTiltDeg = 0.0;
                        _walkerJumpY = 0.0;
                        _walkerFallY = 14.0;
                        _walkerState = WalkerState.PeekUp;
                        _walkerStateTime = 0.0;
                        _walkerStateDuration = 1.6;
                        _walkerTargetPropIdx = -1;
                        _walkerActionFired = false;
                    }
                }
                else if (_walkerState == WalkerState.EdgeHangClimb)
                {
                    _walkerInVehicle = false;
                    _walkerJumpY = 0.0;
                    _walkerFallY = 12.0;
                    _walkerTiltDeg = 0.0;
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerDir = (_walkerX < logicalW * 0.5) ? 1.0 : -1.0;
                        _walkerClimbStartOffset = 7.5;
                        _walkerFallY = 7.5;
                        _walkerState = WalkerState.ClimbUp;
                        _walkerStateTime = 0.0;
                        _walkerStateDuration = 1.15;
                        _walkerActionFired = false;
                    }
                }
                else if (_walkerState == WalkerState.ShimmyAlongRim)
                {
                    _walkerInVehicle = false;
                    _walkerJumpY = 0.0;
                    _walkerFallY = 0.0;
                    _walkerVerticalOffset = 12.0;
                    _walkerX = Math.Max(36.0, Math.Min(logicalW - 36.0, _walkerX + _walkerDir * 24.0 * dt));
                    if (_walkerX <= 36.5) _walkerDir = 1.0;
                    else if (_walkerX >= logicalW - 36.5) _walkerDir = -1.0;
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerClimbStartOffset = 12.0;
                        _walkerState = WalkerState.ClimbUp;
                        _walkerStateTime = 0.0;
                        _walkerStateDuration = 1.15;
                        _walkerActionFired = false;
                    }
                }
                else if (_walkerState == WalkerState.PeekUp)
                {
                    _walkerInVehicle = false;
                    _walkerJumpY = 0.0;
                    _walkerTiltDeg = 0.0;
                    double peekProg = Math.Sin(Math.Min(1.0, t * 1.4) * Math.PI * 0.5);
                    _walkerFallY = 14.0 - peekProg * 6.5;
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerClimbStartOffset = 7.5;
                        _walkerState = WalkerState.ClimbUp;
                        _walkerStateTime = 0.0;
                        _walkerStateDuration = 1.15;
                        _walkerActionFired = false;
                    }
                }
                else if (_walkerState == WalkerState.ClimbUp)
                {
                    _walkerInVehicle = false;
                    _walkerTiltDeg = 0.0;
                    _walkerOnBottomFloor = false;
                    if (t < 0.75)
                    {
                        double cProg = t / 0.75;
                        double curOff = _walkerClimbStartOffset * (1.0 - cProg);
                        if (_walkerClimbStartOffset > 8.5)
                        {
                            _walkerVerticalOffset = curOff;
                            _walkerFallY = 0.0;
                        }
                        else
                        {
                            _walkerVerticalOffset = 0.0;
                            _walkerFallY = curOff;
                        }
                        _walkerJumpY = 0.0;
                    }
                    else
                    {
                        _walkerVerticalOffset = 0.0;
                        _walkerFallY = 0.0;
                        _walkerJumpY = Math.Sin(((t - 0.75) / 0.25) * Math.PI) * 5.0;
                    }
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerState = WalkerState.Walking;
                        _walkerVerticalOffset = 0.0;
                        _walkerFallY = 0.0;
                        _walkerJumpY = 0.0;
                        _walkerTiltDeg = 0.0;
                        _walkerTargetPropIdx = -1;
                        _walkerActionFired = false;
                    }
                }
                else if (_walkerState == WalkerState.DropIntoTaskbar)
                {
                    _walkerInVehicle = false;
                    _walkerFallY = 0.0;
                    _walkerX = Math.Max(42.0, Math.Min(logicalW - 42.0, _walkerX + _walkerDir * 18.0 * dt));
                    _walkerVerticalOffset = -Math.Sin(t * Math.PI) * 8.0 + t * t * floorDrop;
                    _walkerJumpY = 0.0;
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerOnBottomFloor = true;
                        _walkerVerticalOffset = floorDrop;
                        _walkerFloorTimer = 7.5 + _rng.NextDouble() * 5.0;
                        SpawnPropBursts(0, _walkerX, baseY + floorDrop - 2.0, 4);
                        _walkerStateTime = 0.0;
                        _walkerActionFired = false;
                        if (_rng.NextDouble() < 0.55)
                        {
                            _walkerState = WalkerState.TaskbarIceSkate;
                            _walkerStateDuration = 4.2;
                        }
                        else
                        {
                            _walkerState = WalkerState.TaskbarFloorWalk;
                            _walkerStateDuration = 4.0;
                        }
                    }
                }
                else if (_walkerState == WalkerState.TaskbarIceSkate)
                {
                    _walkerOnBottomFloor = true;
                    _walkerVerticalOffset = floorDrop;
                    _walkerJumpY = (t >= 0.42 && t <= 0.65) ? Math.Sin(((t - 0.42) / 0.23) * Math.PI) * 5.0 : 0.0;
                    _walkerX += _walkerDir * 52.0 * dt;
                    if (_walkerX <= 36.0) { _walkerX = 36.0; _walkerDir = 1.0; }
                    else if (_walkerX >= logicalW - 36.0) { _walkerX = logicalW - 36.0; _walkerDir = -1.0; }

                    if (_walkerDriveTrailTimer <= 0.0)
                    {
                        _walkerDriveTrailTimer = 0.10;
                        SpawnPropBursts(0, _walkerX - _walkerDir * 3.0, baseY + floorDrop - 1.5, 1);
                    }

                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerStateTime = 0.0;
                        _walkerActionFired = false;
                        _walkerJumpY = 0.0;
                        if (_walkerFloorTimer <= 0.0)
                        {
                            _walkerState = WalkerState.JumpUpToTop;
                            _walkerStateDuration = 0.82;
                        }
                        else
                        {
                            _walkerState = WalkerState.TaskbarFloorWalk;
                            _walkerStateDuration = 3.5;
                        }
                    }
                }
                else if (_walkerState == WalkerState.JumpUpToTop)
                {
                    _walkerOnBottomFloor = true;
                    _walkerFallY = 0.0;
                    _walkerJumpY = 0.0;
                    if (t < 0.18)
                    {
                        _walkerVerticalOffset = floorDrop;
                    }
                    else
                    {
                        double p = (t - 0.18) / 0.82;
                        _walkerVerticalOffset = floorDrop * (1.0 - p) - Math.Sin(p * Math.PI) * 14.0;
                    }
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerOnBottomFloor = false;
                        _walkerVerticalOffset = 0.0;
                        _walkerJumpY = 0.0;
                        _walkerState = WalkerState.Walking;
                        _walkerStateTime = 0.0;
                        _walkerActionFired = false;
                        SpawnPropBursts(GetBurstKindForTheme(), _walkerX, baseY - 2.0, 4);
                    }
                }
                else if (_walkerState == WalkerState.RollSnowball)
                {
                    _walkerX = Math.Max(48.0, Math.Min(logicalW - 48.0, _walkerX + _walkerDir * 16.0 * dt));
                    _walkerPhase += dt * 5.8;
                    _walkerJumpY = 0.0;
                    _snowballRadius = 1.8 + t * 3.4;
                    if (_walkerDriveTrailTimer <= 0.0)
                    {
                        _walkerDriveTrailTimer = 0.22;
                        SpawnPropBursts(0, _walkerX + _walkerDir * 6.0, baseY - 2.0, 1);
                    }
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        SpawnPropBursts(0, _walkerX + _walkerDir * (6.5 + _snowballRadius), baseY - _snowballRadius, 6);
                        _snowballRadius = 0.0;
                        _walkerState = WalkerState.Walking;
                        _walkerStateTime = 0.0;
                        _walkerActionFired = false;
                    }
                }
                else if (_walkerState == WalkerState.ThrowSnowball)
                {
                    _walkerJumpY = 0.0;
                    if (t >= 0.55 && !_walkerActionFired)
                    {
                        _walkerActionFired = true;
                        _thrownBall = new ThrownBall
                        {
                            Active = true,
                            X = _walkerX + _walkerDir * 4.5,
                            Y = baseY - 9.0,
                            Vx = _walkerDir * (3.2 + _rng.NextDouble() * 1.4),
                            Vy = -(2.4 + _rng.NextDouble() * 0.8),
                            Radius = 2.0
                        };
                    }
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerState = WalkerState.Walking;
                        _walkerStateTime = 0.0;
                        _walkerActionFired = false;
                    }
                }
                else if (_walkerState == WalkerState.WarmHands)
                {
                    _walkerJumpY = 0.0;
                    if (_walkerTargetPropIdx >= 0 && _walkerTargetPropIdx < _groundProps.Count)
                    {
                        var prop = _groundProps[_walkerTargetPropIdx];
                        prop.ShakeTimer = 0.25;
                        _groundProps[_walkerTargetPropIdx] = prop;
                    }
                    if (_walkerDriveTrailTimer <= 0.0)
                    {
                        _walkerDriveTrailTimer = 0.35;
                        SpawnPropBursts(4, _walkerX + _walkerDir * 3.0, baseY - 8.0, 1);
                    }
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerState = WalkerState.Walking;
                        _walkerStateTime = 0.0;
                        _walkerActionFired = false;
                    }
                }
                else if (_walkerState == WalkerState.DanceTwirl)
                {
                    _walkerJumpY = Math.Abs(Math.Sin(t * Math.PI * 2.0)) * 5.2;
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerJumpY = 0.0;
                        _walkerState = WalkerState.Walking;
                        _walkerStateTime = 0.0;
                        _walkerActionFired = false;
                    }
                }
                else if (_walkerState == WalkerState.SleepyNap)
                {
                    _walkerJumpY = (t > 0.84) ? Math.Sin(((t - 0.84) / 0.16) * Math.PI) * 6.5 : 0.0;
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerJumpY = 0.0;
                        _walkerState = WalkerState.Walking;
                        _walkerStateTime = 0.0;
                        _walkerActionFired = false;
                    }
                }
                else if (_walkerState == WalkerState.Cartwheel)
                {
                    _walkerX = Math.Max(36.0, Math.Min(logicalW - 36.0, _walkerX + _walkerDir * 48.0 * dt));
                    _walkerJumpY = Math.Sin(t * Math.PI) * 5.0;
                    _walkerTiltDeg = _walkerDir * (t * 360.0);
                    if (_walkerDriveTrailTimer <= 0.0)
                    {
                        _walkerDriveTrailTimer = 0.14;
                        SpawnPropBursts(GetBurstKindForTheme(), _walkerX, baseY - 4.0, 1);
                    }
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerTiltDeg = 0.0;
                        _walkerJumpY = 0.0;
                        _walkerState = WalkerState.Walking;
                        _walkerStateTime = 0.0;
                    }
                }
                else if (_walkerState == WalkerState.FlyBalloon)
                {
                    _walkerX = Math.Max(46.0, Math.Min(logicalW - 46.0, _walkerX + _walkerDir * 16.0 * dt));
                    _walkerJumpY = Math.Sin(t * Math.PI) * 16.5;
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerJumpY = 0.0;
                        _walkerState = WalkerState.Walking;
                        _walkerStateTime = 0.0;
                    }
                }
                else if (_walkerState == WalkerState.ParachuteDrop)
                {
                    _walkerX = Math.Max(46.0, Math.Min(logicalW - 46.0, _walkerX + Math.Sin(t * Math.PI * 3.0) * 26.0 * dt));
                    _walkerJumpY = Math.Max(0.0, (1.0 - t) * 56.0);
                    _walkerTiltDeg = Math.Sin(t * Math.PI * 3.0) * 10.0;
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerJumpY = 0.0;
                        _walkerTiltDeg = 0.0;
                        SpawnPropBursts(GetBurstKindForTheme(), _walkerX, baseY - 2.0, 6);
                        _walkerState = WalkerState.Walking;
                        _walkerStateTime = 0.0;
                    }
                }
                else if (_walkerState == WalkerState.SipCocoa)
                {
                    _walkerJumpY = 0.0;
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerState = WalkerState.Walking;
                        _walkerStateTime = 0.0;
                    }
                }
                else if (_walkerState == WalkerState.SnowAngel)
                {
                    _walkerJumpY = 0.0;
                    _walkerTiltDeg = -_walkerDir * 80.0;
                    if (_walkerDriveTrailTimer <= 0.0)
                    {
                        _walkerDriveTrailTimer = 0.20;
                        SpawnPropBursts(0, _walkerX + (_rng.NextDouble() - 0.5) * 10.0, baseY - 2.0, 1);
                    }
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerTiltDeg = 0.0;
                        _walkerState = WalkerState.Walking;
                        _walkerStateTime = 0.0;
                    }
                }
                else if (_walkerState == WalkerState.Handstand)
                {
                    _walkerJumpY = 0.0;
                    _walkerTiltDeg = 180.0;
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerTiltDeg = 0.0;
                        _walkerState = WalkerState.Walking;
                        _walkerStateTime = 0.0;
                    }
                }
                else if (_walkerState == WalkerState.TaskbarSleighZoom)
                {
                    _walkerOnBottomFloor = true;
                    _walkerInVehicle = true;
                    _walkerVerticalOffset = floorDrop;
                    _walkerX += _walkerDir * 68.0 * dt;
                    if (_walkerX <= 36.0) { _walkerX = 36.0; _walkerDir = 1.0; }
                    else if (_walkerX >= logicalW - 36.0) { _walkerX = logicalW - 36.0; _walkerDir = -1.0; }
                    _walkerJumpY = Math.Abs(Math.Sin(_time * 16.0)) * 1.0;
                    if (_walkerDriveTrailTimer <= 0.0)
                    {
                        _walkerDriveTrailTimer = 0.11;
                        SpawnPropBursts(GetBurstKindForTheme(), _walkerX - _walkerDir * 12.0, baseY + floorDrop - 2.0, 2);
                    }
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerInVehicle = false;
                        _walkerJumpY = 0.0;
                        _walkerState = WalkerState.TaskbarFloorWalk;
                        _walkerStateTime = 0.0;
                        _walkerStateDuration = 3.0;
                    }
                }
                else if (_walkerState == WalkerState.TaskbarPeekBottom)
                {
                    _walkerOnBottomFloor = true;
                    double dip = Math.Sin(t * Math.PI);
                    _walkerVerticalOffset = floorDrop + 12.0 - dip * 6.5;
                    _walkerJumpY = 0.0;
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerVerticalOffset = floorDrop;
                        _walkerState = WalkerState.TaskbarFloorWalk;
                        _walkerStateTime = 0.0;
                        _walkerStateDuration = 3.0;
                    }
                }
                else if (_walkerState == WalkerState.SwingRope)
                {
                    double swingAng = Math.Sin(t * Math.PI * 2.5) * 0.58 * _walkerDir;
                    double ropeLen = 13.5;
                    _walkerX = Math.Max(32.0, Math.Min(logicalW - 32.0, _ropeAnchorX + Math.Sin(swingAng) * ropeLen));
                    _walkerVerticalOffset = Math.Cos(swingAng) * ropeLen;
                    _walkerTiltDeg = -swingAng * 26.0;
                    _walkerJumpY = 0.0;
                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerTiltDeg = 0.0;
                        _walkerClimbStartOffset = _walkerVerticalOffset;
                        _walkerState = WalkerState.ClimbUp;
                        _walkerStateTime = 0.0;
                        _walkerStateDuration = 1.15;
                    }
                }
                else
                {
                    if (_walkerState == WalkerState.HopOver)
                    {
                        _walkerX += _walkerDir * 28.0 * dt;
                        _walkerJumpY = Math.Sin(t * Math.PI) * 11.5;
                        if (t >= 0.90 && !_walkerActionFired)
                        {
                            _walkerActionFired = true;
                            TriggerPropLandingBurst(_walkerTargetPropIdx, baseY);
                        }
                    }
                    else if (_walkerState == WalkerState.PlaySnow)
                    {
                        _walkerJumpY = 0.0;
                        if (_walkerTargetPropIdx >= 0 && _walkerTargetPropIdx < _groundProps.Count)
                        {
                            if ((t >= 0.45 && !_walkerActionFired) || (t >= 0.78 && _walkerStateTime - dt < _walkerStateDuration * 0.78))
                            {
                                _walkerActionFired = true;
                                var prop = _groundProps[_walkerTargetPropIdx];
                                prop.ShakeTimer = 0.40;
                                prop.SnowmanProgress = Math.Min(1.0, prop.SnowmanProgress + 0.35);
                                _groundProps[_walkerTargetPropIdx] = prop;
                                SpawnPropBursts(0, prop.X, baseY - prop.Height * 0.6, 4);
                            }
                        }
                    }
                    else if (_walkerState == WalkerState.SplashPuddle)
                    {
                        _walkerJumpY = Math.Abs(Math.Sin(t * Math.PI * 2.0)) * 7.5;
                        bool beat1 = (t >= 0.48 && (_walkerStateTime - dt) < _walkerStateDuration * 0.48);
                        bool beat2 = (t >= 0.95 && !_walkerActionFired);
                        if (beat1 || beat2)
                        {
                            if (beat2) _walkerActionFired = true;
                            if (_walkerTargetPropIdx >= 0 && _walkerTargetPropIdx < _groundProps.Count)
                            {
                                var prop = _groundProps[_walkerTargetPropIdx];
                                prop.RipplePhase = 0.01;
                                _groundProps[_walkerTargetPropIdx] = prop;
                                SpawnPropBursts(1, prop.X, baseY - 1.5, 5);
                            }
                        }
                    }
                    else if (_walkerState == WalkerState.KickPile)
                    {
                        _walkerJumpY = (t > 0.35 && t < 0.62) ? Math.Sin(((t - 0.35) / 0.27) * Math.PI) * 3.0 : 0.0;
                        if (t >= 0.48 && !_walkerActionFired)
                        {
                            _walkerActionFired = true;
                            if (_walkerTargetPropIdx >= 0 && _walkerTargetPropIdx < _groundProps.Count)
                            {
                                var prop = _groundProps[_walkerTargetPropIdx];
                                prop.ShakeTimer = 0.65;
                                _groundProps[_walkerTargetPropIdx] = prop;
                                int burstKind = (prop.Kind == PropKind.SnowMound) ? 0 : (prop.Kind == PropKind.PetalPile) ? 3 : 2;
                                SpawnPropBursts(burstKind, prop.X, baseY - prop.Height * 0.5, 8);
                            }
                        }
                    }
                    else if (_walkerState == WalkerState.BrushGrass)
                    {
                        _walkerJumpY = 0.0;
                        if (t >= 0.45 && !_walkerActionFired)
                        {
                            _walkerActionFired = true;
                            if (_walkerTargetPropIdx >= 0 && _walkerTargetPropIdx < _groundProps.Count)
                            {
                                var prop = _groundProps[_walkerTargetPropIdx];
                                prop.ShakeTimer = 0.55;
                                _groundProps[_walkerTargetPropIdx] = prop;
                                SpawnPropBursts(4, prop.X, baseY - prop.Height * 0.7, 4);
                            }
                        }
                    }
                    else
                    {
                        _walkerJumpY = 0.0;
                    }

                    if (_walkerStateTime >= _walkerStateDuration)
                    {
                        _walkerState = WalkerState.Walking;
                        _walkerJumpY = 0.0;
                        _walkerVerticalOffset = 0.0;
                        _walkerFallY = 0.0;
                        _walkerTiltDeg = 0.0;
                        _walkerTargetPropIdx = -1;
                        _walkerActionFired = false;
                    }
                }
            }

            if (_thrownBall.Active)
            {
                var bOutline = new SolidColorBrush(GetThemeShadowColor(ClampByte((int)(160 * mult))));
                bOutline.Freeze();
                var bFill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * mult)), 255, 255, 255));
                bFill.Freeze();
                var bPen = new System.Windows.Media.Pen(bOutline, 0.75);
                bPen.Freeze();
                dc.DrawEllipse(bFill, bPen, new System.Windows.Point(_thrownBall.X, _thrownBall.Y), _thrownBall.Radius, _thrownBall.Radius);
            }

            DrawWalkerSprite(dc, logicalW, baseY, mult);
        }

        private int GetBurstKindForTheme()
        {
            switch (GetThemePropKind())
            {
                case PropKind.Puddle: return 1;
                case PropKind.LeafPile: return 2;
                case PropKind.PetalPile: return 3;
                case PropKind.GrassTuft: return 4;
                default: return 0;
            }
        }

        private void TriggerPropLandingBurst(int idx, double baseY)
        {
            if (idx < 0 || idx >= _groundProps.Count) return;
            var prop = _groundProps[idx];
            switch (prop.Kind)
            {
                case PropKind.SnowMound:
                    SpawnPropBursts(0, _walkerX, baseY - prop.Height * 0.5, 5);
                    break;
                case PropKind.Puddle:
                    prop.RipplePhase = 0.01;
                    SpawnPropBursts(1, _walkerX, baseY - 1.5, 5);
                    break;
                case PropKind.LeafPile:
                    SpawnPropBursts(2, _walkerX, baseY - prop.Height * 0.4, 5);
                    break;
                case PropKind.PetalPile:
                    SpawnPropBursts(3, _walkerX, baseY - prop.Height * 0.4, 5);
                    break;
                case PropKind.GrassTuft:
                    SpawnPropBursts(4, _walkerX, baseY - prop.Height * 0.5, 4);
                    break;
            }
            prop.ShakeTimer = 0.45;
            _groundProps[idx] = prop;
        }

        private void DrawWalkerSprite(DrawingContext dc, double logicalW, double baseY, double mult)
        {
            if (_walkerState == WalkerState.EdgeTumbleFall && _walkerStateTime > 0.90)
            {
                return;
            }

            double t = _walkerStateDuration > 0.0 ? Math.Min(1.0, _walkerStateTime / _walkerStateDuration) : 0.0;
            bool isSitting = (_walkerState == WalkerState.SitRest || (_walkerState == WalkerState.SleepyNap && t <= 0.84));
            bool isGrippingLedge = (_walkerState == WalkerState.PeekUp ||
                                    _walkerState == WalkerState.EdgeHangClimb ||
                                    _walkerState == WalkerState.ShimmyAlongRim ||
                                    (_walkerState == WalkerState.ClimbUp && t < 0.72 && _walkerClimbStartOffset <= 8.5));
            bool isFloorMode = (_walkerOnBottomFloor || _walkerState == WalkerState.DropIntoTaskbar || _walkerState == WalkerState.JumpUpToTop || _walkerState == WalkerState.SwingRope);
            double effectiveMult = isFloorMode ? (mult * 0.88) : mult;

            bool pushedClip = false;
            bool pushedRotate = false;
            bool pushedSpin = false;

            if (_walkerState == WalkerState.PeekUp || (_walkerState == WalkerState.ClimbUp && t < 0.70 && _walkerClimbStartOffset <= 8.5))
            {
                dc.PushClip(new RectangleGeometry(new Rect(0, 0, logicalW, baseY + 1.5)));
                pushedClip = true;
            }
            else if (_walkerState == WalkerState.TaskbarPeekBottom)
            {
                dc.PushClip(new RectangleGeometry(new Rect(0, 0, logicalW, baseY + _walkerVerticalOffset + 12.0)));
                pushedClip = true;
            }

            if (_walkerState == WalkerState.SwingRope)
            {
                var ropePen = new System.Windows.Media.Pen(GetThemeShadowColorBrush(ClampByte((int)(165 * mult))), 0.85);
                ropePen.Freeze();
                dc.DrawLine(ropePen, new System.Windows.Point(_ropeAnchorX, baseY - 0.5),
                    new System.Windows.Point(_walkerX, baseY + _walkerVerticalOffset - 9.5));
            }

            double feetYBase = baseY - 2.2 - _walkerJumpY + _walkerVerticalOffset + _walkerFallY;

            if ((_walkerState == WalkerState.EdgeTumbleFall || _walkerState == WalkerState.Cartwheel ||
                 _walkerState == WalkerState.SnowAngel || _walkerState == WalkerState.Handstand ||
                 _walkerState == WalkerState.SwingRope) && Math.Abs(_walkerTiltDeg) > 0.1)
            {
                double pivY = (_walkerState == WalkerState.EdgeTumbleFall) ? (baseY - 5.0 + _walkerFallY) : (feetYBase - 5.5);
                dc.PushTransform(new RotateTransform(_walkerTiltDeg, _walkerX, pivY));
                pushedRotate = true;
            }

            double spinScaleX = 1.0;
            if (_walkerState == WalkerState.DanceTwirl)
            {
                spinScaleX = Math.Cos(t * Math.PI * 4.0);
                if (Math.Abs(spinScaleX) < 0.15) spinScaleX = spinScaleX >= 0 ? 0.15 : -0.15;
            }
            else if (_walkerState == WalkerState.TaskbarIceSkate && t >= 0.42 && t <= 0.65)
            {
                double st = (t - 0.42) / 0.23;
                spinScaleX = Math.Cos(st * Math.PI * 2.0);
                if (Math.Abs(spinScaleX) < 0.15) spinScaleX = spinScaleX >= 0 ? 0.15 : -0.15;
            }

            if (Math.Abs(spinScaleX - 1.0) > 0.01)
            {
                dc.PushTransform(new ScaleTransform(spinScaleX, 1.0, _walkerX, feetYBase));
                pushedSpin = true;
            }

            try
            {
                double crouch = (_walkerState == WalkerState.PlaySnow || _walkerState == WalkerState.BrushGrass ||
                                 (_walkerState == WalkerState.ThrowSnowball && t < 0.35) ||
                                 (_walkerState == WalkerState.JumpUpToTop && t < 0.18))
                    ? (1.6 + 0.8 * Math.Abs(Math.Sin(t * Math.PI * 2.0)))
                    : 0.0;
                double sitOffset = isSitting ? 2.4 : (_walkerInVehicle ? 2.2 : 0.0);

                if (_walkerFallY < 2.0 && _walkerState != WalkerState.ShimmyAlongRim)
                {
                    double groundShadowY = baseY + _walkerVerticalOffset - 1.5;
                    double shadowScale = Math.Max(0.45, 1.0 - _walkerJumpY / 16.0);
                    double shadowRx = _walkerInVehicle ? 11.0 * shadowScale : 4.0 * shadowScale;
                    var shadowBrush = new SolidColorBrush(GetThemeShadowColor(ClampByte((int)(105 * shadowScale * effectiveMult))));
                    shadowBrush.Freeze();
                    dc.DrawEllipse(shadowBrush, null, new System.Windows.Point(_walkerX, groundShadowY), shadowRx, 1.25 * shadowScale);
                }

                double feetY = feetYBase + sitOffset * 0.4;
                double hipY = feetY - 3.8 + crouch * 0.7 + sitOffset * 0.5;
                double shoulderY = hipY - 5.2 + crouch * 0.3;
                double headCenterY = shoulderY - 4.0;
                double leanX = _walkerDir * ((_walkerState == WalkerState.PlaySnow || _walkerState == WalkerState.BrushGrass || _walkerState == WalkerState.TaskbarIceSkate) ? 1.4 :
                                            (_walkerInVehicle || _walkerState == WalkerState.RollSnowball) ? 1.0 :
                                            (_walkerState == WalkerState.Walking || _walkerState == WalkerState.TaskbarFloorWalk) ? 0.45 : 0.0);

                var outlineCol = System.Windows.Media.Color.FromArgb(ClampByte((int)(205 * effectiveMult)), 78, 96, 122);
                var outlineBrush = new SolidColorBrush(outlineCol);
                outlineBrush.Freeze();
                var outlinePen = new System.Windows.Media.Pen(outlineBrush, 0.95);
                outlinePen.Freeze();

                System.Windows.Media.Color accentCol = GetWalkerAccentColor(ClampByte((int)(235 * effectiveMult)));
                var accentBrush = new SolidColorBrush(accentCol);
                accentBrush.Freeze();

                var bodyFill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * effectiveMult)), 255, 255, 255));
                bodyFill.Freeze();

                var legPen = new System.Windows.Media.Pen(outlineBrush, 1.55);
                legPen.StartLineCap = PenLineCap.Round;
                legPen.EndLineCap = PenLineCap.Round;
                legPen.Freeze();

                // Legs (hidden inside vehicle)
                if (!_walkerInVehicle)
                {
                    if (_walkerState == WalkerState.EdgeHangClimb || _walkerState == WalkerState.Handstand || _walkerState == WalkerState.FlyBalloon)
                    {
                        double kickLeg = Math.Sin(_time * (_walkerState == WalkerState.FlyBalloon ? 8.0 : 20.0)) * 2.3;
                        dc.DrawLine(legPen, new System.Windows.Point(_walkerX - 1.3, hipY),
                            new System.Windows.Point(_walkerX - 1.5 + kickLeg, feetY + 1.5));
                        dc.DrawLine(legPen, new System.Windows.Point(_walkerX + 1.3, hipY),
                            new System.Windows.Point(_walkerX + 1.5 - kickLeg, feetY + 1.5));
                    }
                    else if (_walkerState == WalkerState.SnowAngel)
                    {
                        double sp = 1.2 + Math.Abs(Math.Sin(_time * 8.0)) * 2.2;
                        dc.DrawLine(legPen, new System.Windows.Point(_walkerX - 1.2, hipY),
                            new System.Windows.Point(_walkerX - sp, feetY));
                        dc.DrawLine(legPen, new System.Windows.Point(_walkerX + 1.2, hipY),
                            new System.Windows.Point(_walkerX + sp, feetY));
                    }
                    else if (_walkerState == WalkerState.ShimmyAlongRim)
                    {
                        double swing = Math.Sin(_time * 10.0) * 1.8;
                        dc.DrawLine(legPen, new System.Windows.Point(_walkerX - 1.2, hipY),
                            new System.Windows.Point(_walkerX - 1.2 + swing, feetY + 1.4));
                        dc.DrawLine(legPen, new System.Windows.Point(_walkerX + 1.2, hipY),
                            new System.Windows.Point(_walkerX + 1.2 - swing, feetY + 1.4));
                    }
                    else if (_walkerState == WalkerState.TaskbarIceSkate)
                    {
                        dc.DrawLine(legPen, new System.Windows.Point(_walkerX - 1.5, hipY),
                            new System.Windows.Point(_walkerX - _walkerDir * 2.0, feetY));
                        dc.DrawLine(legPen, new System.Windows.Point(_walkerX + 1.2, hipY),
                            new System.Windows.Point(_walkerX + _walkerDir * 2.4, feetY));
                        var skateBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(240 * effectiveMult)), 235, 248, 255));
                        skateBrush.Freeze();
                        var skatePen = new System.Windows.Media.Pen(skateBrush, 1.0);
                        skatePen.Freeze();
                        dc.DrawLine(skatePen, new System.Windows.Point(_walkerX - _walkerDir * 3.4, feetY + 0.5), new System.Windows.Point(_walkerX - _walkerDir * 0.4, feetY + 0.5));
                        dc.DrawLine(skatePen, new System.Windows.Point(_walkerX + _walkerDir * 0.8, feetY + 0.5), new System.Windows.Point(_walkerX + _walkerDir * 3.8, feetY + 0.5));
                    }
                    else if (isSitting)
                    {
                        double swing = (_walkerState == WalkerState.SleepyNap) ? 0.3 : Math.Sin(_time * 4.2) * 1.4;
                        dc.DrawLine(legPen, new System.Windows.Point(_walkerX - 1.3, hipY),
                            new System.Windows.Point(_walkerX - 1.3 + _walkerDir * (2.6 + swing), feetY + 1.2));
                        dc.DrawLine(legPen, new System.Windows.Point(_walkerX + 1.3, hipY),
                            new System.Windows.Point(_walkerX + 1.3 + _walkerDir * (2.6 - swing), feetY + 1.2));
                    }
                    else if (_walkerState == WalkerState.KickPile)
                    {
                        double kick = (t < 0.48) ? -(t / 0.48) * 1.8 : Math.Sin(((t - 0.48) / 0.52) * Math.PI) * 3.8;
                        dc.DrawLine(legPen, new System.Windows.Point(_walkerX - 1.2, hipY),
                            new System.Windows.Point(_walkerX - 1.2, feetY));
                        dc.DrawLine(legPen, new System.Windows.Point(_walkerX + 1.2, hipY),
                            new System.Windows.Point(_walkerX + 1.2 + _walkerDir * kick, feetY - Math.Max(0.0, kick * 0.45)));
                    }
                    else
                    {
                        double stride = (_walkerState == WalkerState.Walking || _walkerState == WalkerState.TaskbarFloorWalk || _walkerState == WalkerState.RollSnowball) ? Math.Sin(_walkerPhase) * 2.2 : 0.0;
                        dc.DrawLine(legPen, new System.Windows.Point(_walkerX - 1.1, hipY),
                            new System.Windows.Point(_walkerX - 1.1 + stride, feetY));
                        dc.DrawLine(legPen, new System.Windows.Point(_walkerX + 1.1, hipY),
                            new System.Windows.Point(_walkerX + 1.1 - stride, feetY));
                    }
                }

                // Fluttering 2-segment scarf tail behind character
                double scarfFreq = (_walkerInVehicle || _walkerState == WalkerState.TaskbarIceSkate) ? 14.0 : 5.2;
                double scarfLen = (_walkerInVehicle || _walkerState == WalkerState.TaskbarIceSkate) ? 1.45 : 1.0;
                double scarfWave = Math.Sin(_time * scarfFreq + _walkerPhase * 0.5) * 1.3;
                var scarfPen = new System.Windows.Media.Pen(accentBrush, 1.8);
                scarfPen.StartLineCap = PenLineCap.Round;
                scarfPen.EndLineCap = PenLineCap.Round;
                scarfPen.Freeze();
                var scarfBorderPen = new System.Windows.Media.Pen(outlineBrush, 2.5);
                scarfBorderPen.StartLineCap = PenLineCap.Round;
                scarfBorderPen.EndLineCap = PenLineCap.Round;
                scarfBorderPen.Freeze();

                var s0 = new System.Windows.Point(_walkerX + leanX * 0.5 - _walkerDir * 1.2, shoulderY + 0.6);
                var s1 = new System.Windows.Point(s0.X - _walkerDir * 3.4 * scarfLen, s0.Y + 1.0 + scarfWave * 0.5);
                var s2 = new System.Windows.Point(s1.X - _walkerDir * 2.8 * scarfLen, s1.Y + 0.6 + scarfWave);
                dc.DrawLine(scarfBorderPen, s0, s1);
                dc.DrawLine(scarfBorderPen, s1, s2);
                dc.DrawLine(scarfPen, s0, s1);
                dc.DrawLine(scarfPen, s1, s2);

                // Coat / torso
                var torsoRect = new Rect(_walkerX + leanX * 0.5 - 3.0, shoulderY, 6.0, Math.Max(4.0, hipY - shoulderY + 0.8));
                dc.DrawRoundedRectangle(accentBrush, outlinePen, torsoRect, 2.6, 2.6);

                // Arms
                var armPen = new System.Windows.Media.Pen(outlineBrush, 1.3);
                armPen.StartLineCap = PenLineCap.Round;
                armPen.EndLineCap = PenLineCap.Round;
                armPen.Freeze();

                double armBaseX = _walkerX + leanX * 0.6 + _walkerDir * 1.8;
                double armBaseY = shoulderY + 1.3;
                if (isGrippingLedge)
                {
                    double lx = (_walkerState == WalkerState.ShimmyAlongRim) ? Math.Sin(_time * 10.0) * 1.6 : 0.0;
                    double rx = (_walkerState == WalkerState.ShimmyAlongRim) ? -Math.Sin(_time * 10.0) * 1.6 : 0.0;
                    dc.DrawLine(armPen, new System.Windows.Point(_walkerX - 2.4, armBaseY),
                        new System.Windows.Point(_walkerX - 3.6 + lx, baseY - 0.8));
                    dc.DrawLine(armPen, new System.Windows.Point(_walkerX + 2.4, armBaseY),
                        new System.Windows.Point(_walkerX + 3.6 + rx, baseY - 0.8));
                }
                else if (_walkerState == WalkerState.FlyBalloon)
                {
                    var strPen = new System.Windows.Media.Pen(outlineBrush, 0.75);
                    strPen.Freeze();
                    double bX = armBaseX + _walkerDir * 3.0 + Math.Sin(_time * 3.0) * 1.2;
                    double bY = armBaseY - 12.5;
                    dc.DrawLine(strPen, new System.Windows.Point(armBaseX, armBaseY), new System.Windows.Point(armBaseX + _walkerDir * 1.5, armBaseY - 3.0));
                    dc.DrawLine(strPen, new System.Windows.Point(armBaseX + _walkerDir * 1.5, armBaseY - 3.0), new System.Windows.Point(bX, bY + 3.8));
                    var bFill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(225 * effectiveMult)), 244, 152, 182));
                    bFill.Freeze();
                    dc.DrawEllipse(bFill, outlinePen, new System.Windows.Point(bX, bY), 3.4, 4.0);
                }
                else if (_walkerState == WalkerState.ParachuteDrop)
                {
                    var strPen = new System.Windows.Media.Pen(outlineBrush, 0.75);
                    strPen.Freeze();
                    double chuteTopY = headCenterY - 14.0;
                    dc.DrawLine(armPen, new System.Windows.Point(armBaseX, armBaseY), new System.Windows.Point(_walkerX, armBaseY - 4.0));
                    dc.DrawLine(strPen, new System.Windows.Point(_walkerX, armBaseY - 4.0), new System.Windows.Point(_walkerX - 7.5, chuteTopY + 3.5));
                    dc.DrawLine(strPen, new System.Windows.Point(_walkerX, armBaseY - 4.0), new System.Windows.Point(_walkerX + 7.5, chuteTopY + 3.5));
                    var chuteFig = new PathFigure { StartPoint = new System.Windows.Point(_walkerX - 8.0, chuteTopY + 3.5), IsClosed = true };
                    chuteFig.Segments.Add(new QuadraticBezierSegment(new System.Windows.Point(_walkerX, chuteTopY - 6.5), new System.Windows.Point(_walkerX + 8.0, chuteTopY + 3.5), false));
                    var chuteGeo = new PathGeometry(new[] { chuteFig });
                    chuteGeo.Freeze();
                    var chuteFill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(230 * effectiveMult)), 234, 108, 108));
                    chuteFill.Freeze();
                    dc.DrawGeometry(chuteFill, outlinePen, chuteGeo);
                }
                else if (_walkerState == WalkerState.SipCocoa)
                {
                    dc.DrawLine(armPen, new System.Windows.Point(armBaseX, armBaseY),
                        new System.Windows.Point(armBaseX + _walkerDir * 2.6, armBaseY - 0.6));
                    var mugBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(235 * effectiveMult)), 214, 112, 92));
                    mugBrush.Freeze();
                    dc.DrawRoundedRectangle(mugBrush, outlinePen, new Rect(armBaseX + _walkerDir * 2.2 - 1.2, armBaseY - 2.2, 2.4, 2.6), 0.5, 0.5);
                    double steam = (_time * 1.5) % 1.0;
                    var stBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)((1.0 - steam) * 175 * effectiveMult)), 255, 255, 255));
                    stBrush.Freeze();
                    dc.DrawEllipse(stBrush, null, new System.Windows.Point(armBaseX + _walkerDir * 2.2, armBaseY - 3.2 - steam * 3.2), 0.7, 0.9);
                }
                else if (_walkerState == WalkerState.SwingRope)
                {
                    dc.DrawLine(armPen, new System.Windows.Point(armBaseX, armBaseY),
                        new System.Windows.Point(_walkerX, headCenterY - 4.0));
                }
                else if (_walkerState == WalkerState.WaveCursor || _walkerState == WalkerState.DanceTwirl || _walkerState == WalkerState.SnowAngel)
                {
                    double waveAng = Math.Sin(_time * 12.0) * 1.9;
                    dc.DrawLine(armPen, new System.Windows.Point(armBaseX, armBaseY),
                        new System.Windows.Point(armBaseX + _walkerDir * 2.4 + waveAng, armBaseY - 4.4));
                }
                else if (_walkerState == WalkerState.WarmHands)
                {
                    double rub = Math.Sin(_time * 10.0) * 0.9;
                    dc.DrawLine(armPen, new System.Windows.Point(armBaseX, armBaseY),
                        new System.Windows.Point(armBaseX + _walkerDir * 3.4, armBaseY + 0.6 + rub));
                }
                else if (_walkerState == WalkerState.ThrowSnowball)
                {
                    double aimX = (t < 0.55) ? (-_walkerDir * 2.6) : (_walkerDir * 3.8);
                    double aimY = (t < 0.55) ? -2.2 : -1.8;
                    dc.DrawLine(armPen, new System.Windows.Point(armBaseX, armBaseY),
                        new System.Windows.Point(armBaseX + aimX, armBaseY + aimY));
                }
                else if (_walkerState == WalkerState.RollSnowball)
                {
                    dc.DrawLine(armPen, new System.Windows.Point(armBaseX, armBaseY),
                        new System.Windows.Point(armBaseX + _walkerDir * 3.8, armBaseY + 2.2));
                }
                else if (_walkerState == WalkerState.PlaySnow || _walkerState == WalkerState.BrushGrass)
                {
                    double pat = Math.Sin(t * Math.PI * 4.0) * 1.4;
                    dc.DrawLine(armPen, new System.Windows.Point(armBaseX, armBaseY),
                        new System.Windows.Point(armBaseX + _walkerDir * 3.2, armBaseY + 2.6 + pat));
                }
                else if (_walkerState == WalkerState.HopOver || _walkerState == WalkerState.SplashPuddle || _walkerState == WalkerState.JumpUpToTop)
                {
                    dc.DrawLine(armPen, new System.Windows.Point(armBaseX, armBaseY),
                        new System.Windows.Point(armBaseX + _walkerDir * 2.8, armBaseY - 2.6));
                }
                else if (_walkerInVehicle || _walkerState == WalkerState.TaskbarIceSkate)
                {
                    dc.DrawLine(armPen, new System.Windows.Point(armBaseX, armBaseY),
                        new System.Windows.Point(armBaseX + _walkerDir * 3.4, armBaseY + 1.0));
                }
                else
                {
                    double armSwing = (_walkerState == WalkerState.Walking || _walkerState == WalkerState.TaskbarFloorWalk) ? -Math.Sin(_walkerPhase) * 1.8 : 0.4;
                    dc.DrawLine(armPen, new System.Windows.Point(armBaseX, armBaseY),
                        new System.Windows.Point(armBaseX + armSwing, armBaseY + 3.0));
                }

                // Head
                double headX = _walkerX + leanX;
                double headY = headCenterY - ((_walkerState == WalkerState.LookUp) ? 0.5 : 0.0) + ((_walkerState == WalkerState.SleepyNap && t <= 0.84) ? 0.8 : 0.0);
                dc.DrawEllipse(bodyFill, outlinePen, new System.Windows.Point(headX, headY), 3.8, 3.6);

                // Scarf collar
                dc.DrawLine(scarfPen, new System.Windows.Point(headX - 2.4, shoulderY + 0.3), new System.Windows.Point(headX + 2.4, shoulderY + 0.3));

                // Eyes
                var eyeBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(230 * effectiveMult)), 45, 55, 72));
                eyeBrush.Freeze();
                double eyeShiftX = (_walkerState == WalkerState.PeekUp)
                    ? Math.Sin(t * Math.PI * 2.2) * 1.5
                    : (_walkerDir * 1.2);
                double eyeY = (_walkerState == WalkerState.LookUp) ? (headY - 1.1) : (headY - 0.15);
                if (_walkerState == WalkerState.SleepyNap && t <= 0.84)
                {
                    var shutPen = new System.Windows.Media.Pen(eyeBrush, 0.75);
                    shutPen.Freeze();
                    dc.DrawLine(shutPen, new System.Windows.Point(headX + eyeShiftX - 1.4, eyeY), new System.Windows.Point(headX + eyeShiftX - 0.5, eyeY));
                    dc.DrawLine(shutPen, new System.Windows.Point(headX + eyeShiftX + 0.5, eyeY), new System.Windows.Point(headX + eyeShiftX + 1.4, eyeY));
                }
                else
                {
                    dc.DrawEllipse(eyeBrush, null, new System.Windows.Point(headX + eyeShiftX - 1.0, eyeY), 0.62, 0.72);
                    dc.DrawEllipse(eyeBrush, null, new System.Windows.Point(headX + eyeShiftX + 1.0, eyeY), 0.62, 0.72);
                }

                // Cozy winter beanie + pom-pom
                if (_theme == VisualTheme.WinterFrost || _theme == VisualTheme.CloudyMist ||
                    _theme == VisualTheme.StarryNight || _theme == VisualTheme.MidnightAurora)
                {
                    var hatFig = new PathFigure { StartPoint = new System.Windows.Point(headX - 3.6, headY - 1.2), IsClosed = true };
                    hatFig.Segments.Add(new QuadraticBezierSegment(
                        new System.Windows.Point(headX, headY - 6.6),
                        new System.Windows.Point(headX + 3.6, headY - 1.2), false));
                    var hatGeo = new PathGeometry(new[] { hatFig });
                    hatGeo.Freeze();
                    dc.DrawGeometry(accentBrush, outlinePen, hatGeo);
                    dc.DrawEllipse(bodyFill, outlinePen, new System.Windows.Point(headX - _walkerDir * 0.6, headY - 4.8), 1.35, 1.35);
                }

                // Rain umbrella (hide inside boat / taskbar / gripping)
                if (_theme == VisualTheme.RainRipples && !_walkerInVehicle && !isGrippingLedge && !isFloorMode)
                {
                    double uX = headX + _walkerDir * 1.0;
                    double uTopY = headY - 8.2;
                    var shaftPen = new System.Windows.Media.Pen(outlineBrush, 0.9);
                    shaftPen.Freeze();
                    dc.DrawLine(shaftPen, new System.Windows.Point(uX, armBaseY + 1.0), new System.Windows.Point(uX, uTopY));

                    var umbFig = new PathFigure { StartPoint = new System.Windows.Point(uX - 7.5, uTopY + 3.2), IsClosed = true };
                    umbFig.Segments.Add(new QuadraticBezierSegment(
                        new System.Windows.Point(uX, uTopY - 3.6),
                        new System.Windows.Point(uX + 7.5, uTopY + 3.2), false));
                    var umbGeo = new PathGeometry(new[] { umbFig });
                    umbGeo.Freeze();
                    var umbFill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(185 * effectiveMult)), 148, 206, 250));
                    umbFill.Freeze();
                    dc.DrawGeometry(umbFill, outlinePen, umbGeo);
                }

                // Growing rolled snowball in RollSnowball
                if (_walkerState == WalkerState.RollSnowball && _snowballRadius > 0.5)
                {
                    double sbX = _walkerX + _walkerDir * (6.5 + _snowballRadius);
                    double sbY = baseY - _snowballRadius - 0.5;
                    dc.DrawEllipse(bodyFill, outlinePen, new System.Windows.Point(sbX, sbY), _snowballRadius, _snowballRadius);
                }

                // Gripping gloved hands drawn on top of rim
                if (isGrippingLedge)
                {
                    double lx = (_walkerState == WalkerState.ShimmyAlongRim) ? Math.Sin(_time * 10.0) * 1.6 : 0.0;
                    double rx = (_walkerState == WalkerState.ShimmyAlongRim) ? -Math.Sin(_time * 10.0) * 1.6 : 0.0;
                    dc.DrawEllipse(bodyFill, outlinePen, new System.Windows.Point(_walkerX - 3.6 + lx, baseY - 0.8), 1.3, 1.1);
                    dc.DrawEllipse(bodyFill, outlinePen, new System.Windows.Point(_walkerX + 3.6 + rx, baseY - 0.8), 1.3, 1.1);
                }

                // Vehicle wrapper drawn around seated driver
                if (_walkerInVehicle)
                {
                    DrawSeasonalVehicle(dc, _walkerX, baseY - 2.0 - _walkerJumpY + _walkerFallY, _walkerDir, effectiveMult);
                }

                // Contextual mini emotes (! / sparkle / music note / sleepy z / heart)
                double emoteBob = Math.Sin(_time * 5.0) * 1.4;
                if (_walkerState == WalkerState.EdgeHangClimb ||
                    (_walkerState == WalkerState.EdgeTumbleFall && _walkerStateTime <= 0.70) ||
                    (_walkerState == WalkerState.SleepyNap && t > 0.84))
                {
                    double bangY = (_walkerState == WalkerState.EdgeHangClimb) ? (baseY - 7.5) : (headY - 8.0);
                    double bangX = (_walkerState == WalkerState.EdgeHangClimb) ? _walkerX : (headX + _walkerDir * 2.5);
                    DrawMiniEmote(dc, 0, bangX, bangY, effectiveMult);
                }
                else if (_walkerState == WalkerState.DanceTwirl || _walkerState == WalkerState.Handstand || (_walkerState == WalkerState.TaskbarIceSkate && t >= 0.40 && t <= 0.68))
                {
                    DrawMiniEmote(dc, 2, headX + _walkerDir * 3.4, headY - 8.5 + emoteBob, effectiveMult);
                }
                else if (_walkerState == WalkerState.SleepyNap && t <= 0.84)
                {
                    double zDrift = (_time * 1.2) % 1.0;
                    DrawMiniEmote(dc, 3, headX + _walkerDir * 2.8, headY - 6.0 - zDrift * 5.0, effectiveMult * (1.0 - zDrift * 0.5));
                }
                else if (_walkerState == WalkerState.WarmHands || _walkerState == WalkerState.WaveCursor || _walkerState == WalkerState.SipCocoa)
                {
                    DrawMiniEmote(dc, 4, headX + _walkerDir * 2.8, headY - 8.2 + emoteBob, effectiveMult);
                }
                else if (_walkerState == WalkerState.LookUp)
                {
                    DrawMiniEmote(dc, 1, headX + _walkerDir * 2.8, headY - 8.0 + emoteBob, effectiveMult);
                }
            }
            finally
            {
                if (pushedSpin) dc.Pop();
                if (pushedRotate) dc.Pop();
                if (pushedClip) dc.Pop();
            }
        }

        private void DrawMiniEmote(DrawingContext dc, int kind, double x, double y, double mult)
        {
            if (kind == 0)
            {
                var bangCol = System.Windows.Media.Color.FromArgb(ClampByte((int)(235 * mult)), 228, 92, 92);
                var bangBrush = new SolidColorBrush(bangCol);
                bangBrush.Freeze();
                var bangPen = new System.Windows.Media.Pen(bangBrush, 1.35);
                bangPen.StartLineCap = PenLineCap.Round;
                bangPen.EndLineCap = PenLineCap.Round;
                bangPen.Freeze();
                dc.DrawLine(bangPen, new System.Windows.Point(x, y - 3.8), new System.Windows.Point(x, y - 0.8));
                dc.DrawEllipse(bangBrush, null, new System.Windows.Point(x, y + 0.9), 0.72, 0.72);
            }
            else if (kind == 1)
            {
                var sparkPos = new System.Windows.Point(x, y);
                DrawFourPointSparkle(dc, sparkPos, 2.8, _time * 1.4, GetThemeShadowColor(ClampByte((int)(145 * mult))));
                DrawFourPointSparkle(dc, sparkPos, 2.2, _time * 1.4, System.Windows.Media.Color.FromArgb(ClampByte((int)(210 * mult)), 255, 255, 255));
            }
            else if (kind == 2)
            {
                var nCol = System.Windows.Media.Color.FromArgb(ClampByte((int)(235 * mult)), 118, 178, 232);
                var nBrush = new SolidColorBrush(nCol);
                nBrush.Freeze();
                var nPen = new System.Windows.Media.Pen(nBrush, 1.0);
                nPen.StartLineCap = PenLineCap.Round;
                nPen.EndLineCap = PenLineCap.Round;
                nPen.Freeze();
                dc.DrawEllipse(nBrush, null, new System.Windows.Point(x - 0.8, y + 1.5), 1.35, 0.95);
                dc.DrawLine(nPen, new System.Windows.Point(x + 0.3, y + 1.4), new System.Windows.Point(x + 0.3, y - 2.6));
                dc.DrawLine(nPen, new System.Windows.Point(x + 0.3, y - 2.6), new System.Windows.Point(x + 2.4, y - 1.6));
            }
            else if (kind == 3)
            {
                var zBrush = new SolidColorBrush(GetThemeShadowColor(ClampByte((int)(210 * mult))));
                zBrush.Freeze();
                var zPen = new System.Windows.Media.Pen(zBrush, 1.05);
                zPen.StartLineCap = PenLineCap.Round;
                zPen.EndLineCap = PenLineCap.Round;
                zPen.Freeze();
                dc.DrawLine(zPen, new System.Windows.Point(x - 1.4, y - 1.4), new System.Windows.Point(x + 1.4, y - 1.4));
                dc.DrawLine(zPen, new System.Windows.Point(x + 1.4, y - 1.4), new System.Windows.Point(x - 1.4, y + 1.4));
                dc.DrawLine(zPen, new System.Windows.Point(x - 1.4, y + 1.4), new System.Windows.Point(x + 1.4, y + 1.4));
            }
            else
            {
                var hBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(230 * mult)), 242, 132, 158));
                hBrush.Freeze();
                var outlineBrush = new SolidColorBrush(GetThemeShadowColor(ClampByte((int)(145 * mult))));
                outlineBrush.Freeze();
                var outlinePen = new System.Windows.Media.Pen(outlineBrush, 0.55);
                outlinePen.Freeze();
                var fig = new PathFigure { StartPoint = new System.Windows.Point(x, y + 1.8), IsClosed = true };
                fig.Segments.Add(new BezierSegment(
                    new System.Windows.Point(x - 2.8, y + 0.2),
                    new System.Windows.Point(x - 2.2, y - 2.4),
                    new System.Windows.Point(x, y - 0.8), false));
                fig.Segments.Add(new BezierSegment(
                    new System.Windows.Point(x + 2.2, y - 2.4),
                    new System.Windows.Point(x + 2.8, y + 0.2),
                    new System.Windows.Point(x, y + 1.8), false));
                var geo = new PathGeometry(new[] { fig });
                geo.Freeze();
                dc.DrawGeometry(hBrush, outlinePen, geo);
            }
        }

        private void DrawSeasonalVehicle(DrawingContext dc, double cx, double groundY, double dir, double mult)
        {
            PropKind kind = GetThemePropKind();
            var outlineBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(215 * mult)), 78, 96, 122));
            outlineBrush.Freeze();
            var outlinePen = new System.Windows.Media.Pen(outlineBrush, 0.95);
            outlinePen.Freeze();

            if (kind == PropKind.SnowMound)
            {
                // Warm golden headlight cone ahead of the sleigh
                var coneFig = new PathFigure { StartPoint = new System.Windows.Point(cx + dir * 10.5, groundY - 4.0), IsClosed = true };
                coneFig.Segments.Add(new LineSegment(new System.Windows.Point(cx + dir * 32.0, groundY - 8.5), false));
                coneFig.Segments.Add(new LineSegment(new System.Windows.Point(cx + dir * 32.0, groundY + 0.5), false));
                var coneGeo = new PathGeometry(new[] { coneFig });
                coneGeo.Freeze();
                var coneBrush = new System.Windows.Media.LinearGradientBrush(
                    System.Windows.Media.Color.FromArgb(ClampByte((int)(85 * mult)), 255, 228, 152),
                    System.Windows.Media.Color.FromArgb(0, 255, 228, 152),
                    new System.Windows.Point(dir > 0 ? 0 : 1, 0.5),
                    new System.Windows.Point(dir > 0 ? 1 : 0, 0.5));
                coneBrush.Freeze();
                dc.DrawGeometry(coneBrush, null, coneGeo);

                // Champagne-gold sleigh runner
                var runnerBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(240 * mult)), 230, 197, 116));
                runnerBrush.Freeze();
                var runnerPen = new System.Windows.Media.Pen(runnerBrush, 1.35);
                runnerPen.StartLineCap = PenLineCap.Round;
                runnerPen.EndLineCap = PenLineCap.Round;
                runnerPen.Freeze();
                var runnerOutlinePen = new System.Windows.Media.Pen(outlineBrush, 2.2);
                runnerOutlinePen.StartLineCap = PenLineCap.Round;
                runnerOutlinePen.EndLineCap = PenLineCap.Round;
                runnerOutlinePen.Freeze();

                var rFig = new PathFigure { StartPoint = new System.Windows.Point(cx - dir * 10.5, groundY - 0.5), IsClosed = false };
                rFig.Segments.Add(new LineSegment(new System.Windows.Point(cx + dir * 9.5, groundY - 0.5), true));
                rFig.Segments.Add(new QuadraticBezierSegment(
                    new System.Windows.Point(cx + dir * 13.5, groundY - 0.8),
                    new System.Windows.Point(cx + dir * 12.2, groundY - 3.6), true));
                var rGeo = new PathGeometry(new[] { rFig });
                rGeo.Freeze();
                dc.DrawGeometry(null, runnerOutlinePen, rGeo);
                dc.DrawGeometry(null, runnerPen, rGeo);

                // Support struts
                dc.DrawLine(outlinePen, new System.Windows.Point(cx - 5.5, groundY - 0.8), new System.Windows.Point(cx - 5.5, groundY - 2.8));
                dc.DrawLine(outlinePen, new System.Windows.Point(cx + 5.5, groundY - 0.8), new System.Windows.Point(cx + 5.5, groundY - 2.8));

                // Cranberry-red sleigh body
                var sleighFig = new PathFigure { StartPoint = new System.Windows.Point(cx - dir * 10.5, groundY - 2.5), IsClosed = true };
                sleighFig.Segments.Add(new LineSegment(new System.Windows.Point(cx + dir * 9.5, groundY - 2.5), false));
                sleighFig.Segments.Add(new QuadraticBezierSegment(
                    new System.Windows.Point(cx + dir * 12.2, groundY - 5.2),
                    new System.Windows.Point(cx + dir * 9.0, groundY - 6.8), false));
                sleighFig.Segments.Add(new LineSegment(new System.Windows.Point(cx + dir * 3.5, groundY - 5.2), false));
                sleighFig.Segments.Add(new LineSegment(new System.Windows.Point(cx - dir * 5.0, groundY - 5.2), false));
                sleighFig.Segments.Add(new LineSegment(new System.Windows.Point(cx - dir * 9.5, groundY - 8.2), false));
                sleighFig.Segments.Add(new QuadraticBezierSegment(
                    new System.Windows.Point(cx - dir * 12.0, groundY - 5.5),
                    new System.Windows.Point(cx - dir * 10.5, groundY - 2.5), false));
                var sleighGeo = new PathGeometry(new[] { sleighFig });
                sleighGeo.Freeze();

                var liveryColor =
                    _snowplowLivery == 1 ? System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * mult)), 240, 198, 72) :
                    _snowplowLivery == 2 ? System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * mult)), 198, 134, 78) :
                    _snowplowLivery == 3 ? System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * mult)), 118, 206, 242) :
                                           System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * mult)), 214, 99, 99);
                var bodyBrush = new SolidColorBrush(liveryColor);
                bodyBrush.Freeze();
                dc.DrawGeometry(bodyBrush, outlinePen, sleighGeo);

                // Snow-white fluffy rim highlight
                var trimBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(245 * mult)), 255, 255, 255));
                trimBrush.Freeze();
                var trimPen = new System.Windows.Media.Pen(trimBrush, 1.35);
                trimPen.StartLineCap = PenLineCap.Round;
                trimPen.EndLineCap = PenLineCap.Round;
                trimPen.Freeze();
                dc.DrawLine(trimPen, new System.Windows.Point(cx - dir * 9.2, groundY - 8.0), new System.Windows.Point(cx - dir * 4.8, groundY - 5.2));
                dc.DrawLine(trimPen, new System.Windows.Point(cx + dir * 3.5, groundY - 5.2), new System.Windows.Point(cx + dir * 8.8, groundY - 6.7));

                // Tiny wrapped gift box in the back seat
                var giftBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(235 * mult)), 118, 188, 146));
                giftBrush.Freeze();
                var giftRect = new Rect(cx - dir * 6.8 - 2.0, groundY - 8.2, 4.0, 3.2);
                dc.DrawRectangle(giftBrush, outlinePen, giftRect);
                dc.DrawLine(runnerPen, new System.Windows.Point(giftRect.Left + 2.0, giftRect.Top), new System.Windows.Point(giftRect.Left + 2.0, giftRect.Bottom));
                return;
            }

            if (kind == PropKind.Puddle)
            {
                // Folded paper boat gliding across the wet edge
                var boatFig = new PathFigure { StartPoint = new System.Windows.Point(cx - 10.0, groundY - 4.0), IsClosed = true };
                boatFig.Segments.Add(new LineSegment(new System.Windows.Point(cx + 10.0, groundY - 4.0), false));
                boatFig.Segments.Add(new LineSegment(new System.Windows.Point(cx + 7.2, groundY - 0.5), false));
                boatFig.Segments.Add(new LineSegment(new System.Windows.Point(cx - 7.2, groundY - 0.5), false));
                var boatGeo = new PathGeometry(new[] { boatFig });
                boatGeo.Freeze();
                var boatBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * mult)), 242, 249, 255));
                boatBrush.Freeze();
                dc.DrawGeometry(boatBrush, outlinePen, boatGeo);

                var sailFig = new PathFigure { StartPoint = new System.Windows.Point(cx - 3.8, groundY - 4.0), IsClosed = true };
                sailFig.Segments.Add(new LineSegment(new System.Windows.Point(cx + dir * 0.8, groundY - 8.5), false));
                sailFig.Segments.Add(new LineSegment(new System.Windows.Point(cx + 3.8, groundY - 4.0), false));
                var sailGeo = new PathGeometry(new[] { sailFig });
                sailGeo.Freeze();
                var sailBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(235 * mult)), 186, 224, 252));
                sailBrush.Freeze();
                dc.DrawGeometry(sailBrush, outlinePen, sailGeo);
                return;
            }

            // Wooden mini cart (Autumn) or pastel scooter (Spring/Summer)
            var cartColor = (kind == PropKind.LeafPile)
                ? System.Windows.Media.Color.FromArgb(ClampByte((int)(238 * mult)), 214, 146, 86)
                : System.Windows.Media.Color.FromArgb(ClampByte((int)(238 * mult)), 244, 182, 206);
            var cartBrush = new SolidColorBrush(cartColor);
            cartBrush.Freeze();
            dc.DrawRoundedRectangle(cartBrush, outlinePen, new Rect(cx - 9.5, groundY - 5.4, 19.0, 3.6), 1.5, 1.5);

            var wheelBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(ClampByte((int)(242 * mult)), 245, 248, 255));
            wheelBrush.Freeze();
            dc.DrawEllipse(wheelBrush, outlinePen, new System.Windows.Point(cx - 5.5, groundY - 1.5), 1.9, 1.9);
            dc.DrawEllipse(wheelBrush, outlinePen, new System.Windows.Point(cx + 5.5, groundY - 1.5), 1.9, 1.9);
        }

        private System.Windows.Media.Color GetWalkerAccentColor(byte alpha)
        {
            switch (_theme)
            {
                case VisualTheme.AutumnLeaves:
                case VisualTheme.EmberLantern:
                case VisualTheme.AfternoonSun:
                case VisualTheme.SunsetGlow:
                    return System.Windows.Media.Color.FromArgb(alpha, 232, 138, 92);
                case VisualTheme.SpringBlossom:
                case VisualTheme.SakuraMoon:
                case VisualTheme.DawnMist:
                    return System.Windows.Media.Color.FromArgb(alpha, 235, 148, 178);
                case VisualTheme.SummerFireflies:
                case VisualTheme.MorningBreeze:
                    return System.Windows.Media.Color.FromArgb(alpha, 108, 198, 178);
                case VisualTheme.RainRipples:
                    return System.Windows.Media.Color.FromArgb(alpha, 118, 175, 232);
                default:
                    return System.Windows.Media.Color.FromArgb(alpha, 138, 182, 226);
            }
        }

        private void UpdateAndDrawPropBursts(DrawingContext dc, double baseY, double logicalH, double mult)
        {
            const double dt = 0.033;
            for (int i = _propBursts.Count - 1; i >= 0; i--)
            {
                var b = _propBursts[i];
                b.Life += dt;
                if (b.Life >= b.MaxLife)
                {
                    _propBursts.RemoveAt(i);
                    continue;
                }

                b.X += b.Vx;
                b.Y += b.Vy;
                b.Angle += b.Spin;
                if (b.Kind == 0 || b.Kind == 1) b.Vy += 0.085;
                else if (b.Kind == 2 || b.Kind == 3)
                {
                    b.Vy += 0.042;
                    b.Vx += Math.Sin(b.Life * 7.0 + b.Variant) * 0.04;
                }
                _propBursts[i] = b;

                double norm = b.Life / b.MaxLife;
                byte a = ClampByte((int)((1.0 - norm) * 225 * mult));
                if (a <= 4) continue;

                var pos = new System.Windows.Point(b.X, b.Y);
                if (b.Kind == 0)
                {
                    var outline = new SolidColorBrush(GetThemeShadowColor(ClampByte((int)(a * 0.6))));
                    outline.Freeze();
                    var fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, 255, 255, 255));
                    fill.Freeze();
                    var pen = new System.Windows.Media.Pen(outline, 0.55);
                    pen.Freeze();
                    dc.DrawEllipse(fill, pen, pos, b.Size, b.Size);
                }
                else if (b.Kind == 1)
                {
                    var fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, 145, 204, 250));
                    fill.Freeze();
                    dc.DrawEllipse(fill, null, pos, b.Size * 0.75, b.Size * 1.15);
                }
                else if (b.Kind == 2)
                {
                    var lCol = b.Variant == 0 ? System.Windows.Media.Color.FromArgb(a, 232, 152, 72)
                             : b.Variant == 1 ? System.Windows.Media.Color.FromArgb(a, 217, 114, 60)
                             : System.Windows.Media.Color.FromArgb(a, 240, 185, 90);
                    var oCol = System.Windows.Media.Color.FromArgb(ClampByte((int)(a * 0.75)), 156, 84, 34);
                    DrawAutumnLeaf(dc, pos, b.Size, b.Angle, b.Angle * 1.2, lCol, oCol);
                }
                else if (b.Kind == 3)
                {
                    var pCol = b.Variant == 0 ? System.Windows.Media.Color.FromArgb(a, 246, 178, 202)
                             : System.Windows.Media.Color.FromArgb(a, 255, 224, 236);
                    var oCol = System.Windows.Media.Color.FromArgb(ClampByte((int)(a * 0.75)), 201, 109, 142);
                    DrawSakuraPetal(dc, pos, b.Size, b.Angle, b.Angle * 1.4, pCol, oCol);
                }
                else
                {
                    var halo = new RadialGradientBrush(
                        System.Windows.Media.Color.FromArgb(ClampByte((int)(a * 0.7)), 175, 255, 205),
                        System.Windows.Media.Color.FromArgb(0, 175, 255, 205));
                    halo.Freeze();
                    dc.DrawEllipse(halo, null, pos, b.Size * 2.2, b.Size * 2.2);
                    var core = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, 235, 255, 195));
                    core.Freeze();
                    dc.DrawEllipse(core, null, pos, b.Size * 0.75, b.Size * 0.75);
                }
            }
        }
    }
}