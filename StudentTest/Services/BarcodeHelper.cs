using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace StudentTest.Services
{
    /// <summary>
    /// ตัวสร้างบาร์โค้ดมาตรฐาน Code 39 แบบ deterministic (สแกนได้จริงด้วยเครื่องอ่านบาร์โค้ด)
    /// </summary>
    public static class BarcodeHelper
    {
        private static readonly Dictionary<char, string> Code39Patterns = new()
        {
            ['0'] = "nnnwwnwnn", ['1'] = "wnnwnnnnw", ['2'] = "nnwwnnnnw", ['3'] = "wnwwnnnnn",
            ['4'] = "nnnwwnnnw", ['5'] = "wnnwwnnnn", ['6'] = "nnwwwnnnn", ['7'] = "nnnwnnwnw",
            ['8'] = "wnnwnnwnn", ['9'] = "nnwwnnwnn", ['A'] = "wnnnnwnnw", ['B'] = "nnwnnwnnw",
            ['C'] = "wnwnnwnnn", ['D'] = "nnnnwwnnw", ['E'] = "wnnnwwnnn", ['F'] = "nnwnwwnnn",
            ['G'] = "nnnnnwwnw", ['H'] = "wnnnnwwnn", ['I'] = "nnwnnwwnn", ['J'] = "nnnnwwwnn",
            ['K'] = "wnnnnnnww", ['L'] = "nnwnnnnww", ['M'] = "wnwnnnnwn", ['N'] = "nnnnwnnww",
            ['O'] = "wnnnwnnwn", ['P'] = "nnwnwnnwn", ['Q'] = "nnnnnnwww", ['R'] = "wnnnnnwwn",
            ['S'] = "nnwnnnwwn", ['T'] = "nnnnwnwwn", ['U'] = "wwnnnnnnw", ['V'] = "nwwnnnnnw",
            ['W'] = "wwwnnnnnn", ['X'] = "nwnnwnnnw", ['Y'] = "wwnnwnnnn", ['Z'] = "nwwnwnnnn",
            ['-'] = "nwnnnnwnw", ['.'] = "wwnnnnwnn", [' '] = "nwwnnnwnn", ['$'] = "nwnwnwnnn",
            ['/'] = "nwnwnnnwn", ['+'] = "nwnnnwnwn", ['%'] = "nnnwnwnwn", ['*'] = "nwnnwnwnn"
        };

        public static string SanitizeCode39(string rawData)
        {
            var sb = new StringBuilder();
            foreach (char ch in (rawData ?? string.Empty).ToUpperInvariant())
            {
                if (ch != '*' && Code39Patterns.ContainsKey(ch))
                {
                    sb.Append(ch);
                }
                else
                {
                    // แปลงอักขระที่อยู่นอกชุด Code 39 (เช่น ภาษาไทย) เป็นเลขฐาน 16 เพื่อให้สแกนได้และไม่ซ้ำกัน
                    sb.Append(((int)ch).ToString("X"));
                }
            }

            return sb.Length > 0 ? sb.ToString() : "0000";
        }

        public static StackPanel CreateCode39Visual(string rawData, double barHeight = 28, double narrowWidth = 1.0, double wideWidth = 2.5, double fontSize = 9)
        {
            string sanitized = SanitizeCode39(rawData);
            string encoded = $"*{sanitized}*";

            var wrapper = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var bars = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom
            };

            for (int idx = 0; idx < encoded.Length; idx++)
            {
                if (!Code39Patterns.TryGetValue(encoded[idx], out string? pattern))
                {
                    continue;
                }

                for (int i = 0; i < pattern.Length; i++)
                {
                    bool isBar = (i % 2 == 0);
                    double width = pattern[i] == 'w' ? wideWidth : narrowWidth;
                    bars.Children.Add(new Rectangle
                    {
                        Width = width,
                        Height = barHeight,
                        Fill = isBar ? Brushes.Black : Brushes.Transparent
                    });
                }

                // ช่องว่างระหว่างตัวอักษร (inter-character gap)
                if (idx < encoded.Length - 1)
                {
                    bars.Children.Add(new Rectangle
                    {
                        Width = narrowWidth,
                        Height = barHeight,
                        Fill = Brushes.Transparent
                    });
                }
            }

            var label = new TextBlock
            {
                Text = $"*{rawData}*",
                FontSize = fontSize,
                FontFamily = new FontFamily("Consolas"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            };

            wrapper.Children.Add(bars);
            wrapper.Children.Add(label);
            return wrapper;
        }
    }
}

