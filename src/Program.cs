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
    public class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        public static void Main()
        {
            SetProcessDPIAware();
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;

            bool createdNew;
            Mutex mutex = new Mutex(true, "TaskbarFrostEffect_SingleInstance_Mutex", out createdNew);
            if (!createdNew)
            {
                try
                {
                    mutex.Close();
                    int myPid = System.Diagnostics.Process.GetCurrentProcess().Id;
                    foreach (var proc in System.Diagnostics.Process.GetProcessesByName("TaskbarFrostEffect"))
                    {
                        if (proc.Id != myPid)
                        {
                            try { proc.Kill(); proc.WaitForExit(1500); } catch { }
                        }
                    }
                    Thread.Sleep(300);
                }
                catch { }
                mutex = new Mutex(true, "TaskbarFrostEffect_SingleInstance_Mutex", out createdNew);
            }

            using (mutex)
            {
                if (!createdNew)
                {
                    try { mutex.WaitOne(500); } catch { }
                }

                var app = new System.Windows.Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error.log");
                app.DispatcherUnhandledException += (s, exArgs) =>
                {
                    try { File.AppendAllText(logPath, DateTime.Now + " Dispatcher: " + exArgs.Exception + "\r\n"); } catch { }
                    exArgs.Handled = true;
                };
                AppDomain.CurrentDomain.UnhandledException += (s, exArgs) =>
                {
                    try { File.AppendAllText(logPath, DateTime.Now + " Unhandled: " + exArgs.ExceptionObject + "\r\n"); } catch { }
                };
                var controller = new OverlayController();
                controller.Start();
                app.Run();
            }
        }
    }

    public enum EffectIntensity
    {
        Subtle = 0,
        Standard = 1,
        Rich = 2
    }

    public enum ThemeMode
    {
        SmartAuto = 0,
        SolarOnly = 1,
        DawnMist = 2,
        MorningBreeze = 3,
        AfternoonSun = 4,
        SunsetGlow = 5,
        StarryNight = 6,
        MidnightAurora = 7,
        CloudyMist = 8,
        PrismShimmer = 9,
        SakuraMoon = 10,
        EmberLantern = 11,
        WinterFrost = 12,
        SpringBlossom = 13,
        SummerFireflies = 14,
        AutumnLeaves = 15,
        RainRipples = 16
    }

    public enum VisualTheme
    {
        DawnMist,
        MorningBreeze,
        AfternoonSun,
        SunsetGlow,
        StarryNight,
        MidnightAurora,
        CloudyMist,
        PrismShimmer,
        SakuraMoon,
        EmberLantern,
        WinterFrost,
        SpringBlossom,
        SummerFireflies,
        AutumnLeaves,
        RainRipples
    }

    public enum DesktopSceneMode
    {
        WallpaperLayer = 0,
        StrictDesktopOnly = 1,
        TaskbarOnly = 2
    }

    public enum DesktopBackdropStyle
    {
        ScenicSeasonal = 0,
        OriginalWallpaperOverlay = 1
    }

    public enum DesktopSceneVariant
    {
        AlpineCabin = 0,
        LakesideReflection = 1,
        PavilionHills = 2,
        CoastalLighthouse = 3
    }

    public class WeatherInfo
    {
        public string Area { get; set; }
        public string TempC { get; set; }
        public int Code { get; set; }
        public string Desc { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsValid { get; set; }
    }

    public static class SolarTermHelper
    {
        private static readonly string[] Names =
        {
            "小寒", "大寒", "立春", "雨水", "惊蛰", "春分",
            "清明", "谷雨", "立夏", "小满", "芒种", "夏至",
            "小暑", "大暑", "立秋", "处暑", "白露", "秋分",
            "寒露", "霜降", "立冬", "小雪", "大雪", "冬至"
        };

        private static readonly double[] C21 =
        {
            5.4055, 20.12, 3.87, 18.73, 5.63, 20.646,
            4.81, 20.1, 5.52, 21.04, 5.678, 21.37,
            7.108, 22.83, 7.5, 23.13, 7.646, 23.042,
            8.318, 23.438, 7.438, 22.36, 7.18, 21.94
        };

        public static DateTime GetSolarTermDate(int year, int index)
        {
            int y = year % 100;
            int month = (index / 2) + 1;
            double d = 0.2422;
            int leapAdj = (index <= 3) ? ((y - 1) / 4) : (y / 4);
            int day = (int)(y * d + C21[index]) - leapAdj;
            int maxDay = DateTime.DaysInMonth(year, month);
            return new DateTime(year, month, Math.Max(1, Math.Min(maxDay, day)));
        }

        public static string GetCurrentSolarTerm(DateTime now, out int termIndex)
        {
            int year = now.Year;
            termIndex = 23;
            string current = Names[23];
            DateTime latest = GetSolarTermDate(year - 1, 23);

            for (int i = 0; i < 24; i++)
            {
                DateTime dt = GetSolarTermDate(year, i);
                if (dt <= now.Date && dt >= latest)
                {
                    latest = dt;
                    termIndex = i;
                    current = Names[i];
                }
            }
            return current;
        }

        public static void GetNextSolarTerm(DateTime now, out string nextName, out int daysUntil)
        {
            DateTime today = now.Date;
            DateTime bestDate = DateTime.MaxValue;
            nextName = Names[0];

            for (int yOff = 0; yOff <= 1; yOff++)
            {
                int yr = today.Year + yOff;
                for (int i = 0; i < 24; i++)
                {
                    DateTime dt = GetSolarTermDate(yr, i);
                    if (dt > today && dt < bestDate)
                    {
                        bestDate = dt;
                        nextName = Names[i];
                    }
                }
            }

            daysUntil = (int)(bestDate - today).TotalDays;
        }

        public static bool TryGetSpecialSolarTerm(DateTime now, out string termName, out int termIndex)
        {
            DateTime today = now.Date;
            for (int yOff = -1; yOff <= 1; yOff++)
            {
                int yr = today.Year + yOff;
                for (int i = 0; i < 24; i++)
                {
                    DateTime dt = GetSolarTermDate(yr, i);
                    if (Math.Abs((today - dt).TotalDays) <= 1.0)
                    {
                        termName = Names[i];
                        termIndex = i;
                        return true;
                    }
                }
            }
            termName = null;
            termIndex = -1;
            return false;
        }

        public static VisualTheme GetThemeForSolarTerm(int termIndex)
        {
            if (termIndex == 3 || termIndex == 6 || termIndex == 7)
                return VisualTheme.RainRipples;
            if (termIndex == 2 || termIndex == 4 || termIndex == 5)
                return VisualTheme.SpringBlossom;
            if (termIndex >= 8 && termIndex <= 13)
                return VisualTheme.SummerFireflies;
            if (termIndex >= 14 && termIndex <= 19)
                return VisualTheme.AutumnLeaves;
            return VisualTheme.WinterFrost;
        }
    }
}
