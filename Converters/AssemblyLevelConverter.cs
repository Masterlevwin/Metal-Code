using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace Metal_Code.Converters
{
    /// <summary>
    /// Цветовое кодирование уровня вложенности сборочной единицы.
    /// Палитра выведена из предметной области: сталь, янтарь лазера, индустриальный teal/виолет.
    /// parameter: accent | surface | child | badgeBg | badge | pathVis
    /// </summary>
    public sealed class AssemblyLevelConverter : IValueConverter
    {
        private sealed class LevelPalette
        {
            public readonly SolidColorBrush Accent;
            public readonly SolidColorBrush Surface;
            public readonly SolidColorBrush Child;
            public readonly SolidColorBrush BadgeBg;

            public LevelPalette(string accent, string surface, string child, string badgeBg)
            {
                Accent = Freeze(accent);
                Surface = Freeze(surface);
                Child = Freeze(child);
                BadgeBg = Freeze(badgeBg);
            }

            private static SolidColorBrush Freeze(string hex)
            {
                var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
                b.Freeze();
                return b;
            }
        }

        private static readonly LevelPalette[] Palette =
        {
            new LevelPalette("#2E5A80", "#E7F0F7", "#F2F7FB", "#D3E4F2"), // 0 — изделие (сталь)
            new LevelPalette("#C98A2E", "#FFF6E6", "#FFFBF2", "#F6E3C2"), // 1 — узел (янтарь лазера)
            new LevelPalette("#1F7A6C", "#E6F5F2", "#F2FAF8", "#CDE9E3"), // 2 — teal
            new LevelPalette("#6B4FA0", "#F0EBF8", "#F7F4FC", "#E0D6F0"), // 3 — виолет
            new LevelPalette("#A83A6E", "#FBEAF2", "#FDF4F8", "#F3D3E2"), // 4 — magenta
            new LevelPalette("#4A5A66", "#EEF2F5", "#F6F8FA", "#DCE3E8"), // 5+ — slate
        };

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            int level = value is int i ? i : 0;
            if (level < 0) level = 0;
            var p = Palette[Math.Min(level, Palette.Length - 1)];

            switch (parameter as string ?? "accent")
            {
                case "surface": return p.Surface;
                case "child": return p.Child;
                case "badgeBg": return p.BadgeBg;
                case "badge": return level == 0 ? "ИЗДЕЛИЕ" : $"УЗЕЛ · УР.{level}";
                case "pathVis": return level > 0 ? Visibility.Visible : Visibility.Collapsed;
                default: return p.Accent;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}