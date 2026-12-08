using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Data.Sqlite;
using StudentTest.Services;

namespace StudentTest.Views
{
    public partial class TeacherTimetableControl : UserControl
    {
        private readonly string _dbPath;
        private readonly string _teacherCode;
        private readonly string _teacherName;

        public TeacherTimetableControl(string dbPath, string teacherCode, string teacherName)
        {
            InitializeComponent();
            _dbPath = dbPath;
            _teacherCode = teacherCode;
            _teacherName = teacherName;

            var term = AcademicHelper.GetCurrentAcademicTerm(_dbPath);
            TxtSemester.Text = term.Semester;
            TxtYear.Text = term.AcademicYear;

            BuildGrid();
        }

        private void BtnLoad_Click(object sender, RoutedEventArgs e) => BuildGrid();

        private void BuildGrid()
        {
            string sem = TxtSemester.Text.Trim();
            string yr = TxtYear.Text.Trim();
            var cfg = AcademicHelper.GetTimetableConfig(_dbPath);
            var periods = cfg.GetOrderedPeriods();
            bool hasLunch = cfg.LunchAfter > 0 && cfg.LunchAfter < periods.Count;

            var slots = new Dictionary<(int Dow, int P), (string Code, string Name, string Cls, string Room)>();
            int totalSlots = 0;

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                using var cmd = new SqliteCommand("SELECT DayOfWeek, PeriodNo, SubjectCode, SubjectName, ClassLevel, Room, Classroom FROM ClassTimetables WHERE Semester=@s AND AcademicYear=@y AND TeacherCode=@tc", conn);
                cmd.Parameters.AddWithValue("@s", sem);
                cmd.Parameters.AddWithValue("@y", yr);
                cmd.Parameters.AddWithValue("@tc", _teacherCode);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    int d = Convert.ToInt32(r["DayOfWeek"]);
                    int p = Convert.ToInt32(r["PeriodNo"]);
                    slots[(d, p)] = (
                        r["SubjectCode"]?.ToString() ?? "",
                        r["SubjectName"]?.ToString() ?? "",
                        $"ชั้น {r["ClassLevel"]}/{r["Room"]}",
                        r["Classroom"]?.ToString() ?? ""
                    );
                    totalSlots++;
                }
            }
            catch { }

            TxtWeeklyCount.Text = $"รวมภาระงานสอน {totalSlots} คาบ / สัปดาห์";
            TxtGridHeader.Text = $"ตารางสอนของ {_teacherName} ({_teacherCode}) · ภาคเรียนที่ {sem}/{yr}";

            TimetableGridHost.Children.Clear();
            TimetableGridHost.RowDefinitions.Clear();
            TimetableGridHost.ColumnDefinitions.Clear();

            TimetableGridHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
            var colMap = new List<(bool IsLunch, int PeriodNo, string Start, string End)>();
            foreach (var p in periods)
            {
                colMap.Add((false, p.No, p.Start, p.End));
                TimetableGridHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 105 });
                if (hasLunch && p.No == cfg.LunchAfter)
                {
                    colMap.Add((true, 0, cfg.LunchStart, cfg.LunchEnd));
                    TimetableGridHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
                }
            }

            TimetableGridHost.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
            for (int d = 1; d <= 5; d++)
                TimetableGridHost.RowDefinitions.Add(new RowDefinition { Height = new GridLength(82) });

            AddCell(0, 0, "วัน / คาบ", true, "#DCE7F5", "#1B3B6F");
            for (int c = 0; c < colMap.Count; c++)
            {
                var col = colMap[c];
                if (col.IsLunch)
                    AddCell(0, c + 1, "พัก", true, "#FEF9C3", "#854D0E");
                else
                    AddCell(0, c + 1, $"คาบ {col.PeriodNo}\n{col.Start}–{col.End}", true, "#DCE7F5", "#1B3B6F");
            }

            for (int d = 1; d <= 5; d++)
            {
                AddCell(d, 0, "วัน" + AcademicHelper.ThaiWeekdayName(d), true, "#F1F5F9", "#1B3B6F");
                for (int c = 0; c < colMap.Count; c++)
                {
                    var col = colMap[c];
                    if (col.IsLunch)
                    {
                        if (d == 1)
                        {
                            var b = AddCell(1, c + 1, $"{cfg.LunchLabel}\n{cfg.LunchStart}\n–\n{cfg.LunchEnd}", true, "#FEFCE8", "#854D0E");
                            Grid.SetRowSpan(b, 5);
                        }
                        continue;
                    }

                    if (slots.TryGetValue((d, col.PeriodNo), out var sl))
                    {
                        string text = (!string.IsNullOrWhiteSpace(sl.Code) ? sl.Code + "\n" : "")
                            + sl.Name + "\n" + sl.Cls
                            + (!string.IsNullOrWhiteSpace(sl.Room) ? "\nห้อง " + sl.Room : "");
                        AddCell(d, c + 1, text, false, "#ECFDF5", "#14532D");
                    }
                    else
                    {
                        AddCell(d, c + 1, "-", false, "#FFFFFF", "#CBD5E1");
                    }
                }
            }
        }

        private Border AddCell(int row, int col, string text, bool bold, string bgHex, string fgHex)
        {
            var border = new Border
            {
                Background = (Brush)new BrushConverter().ConvertFromString(bgHex)!,
                BorderBrush = (Brush)new BrushConverter().ConvertFromString("#C5D2E0")!,
                BorderThickness = new Thickness(0.5),
                Padding = new Thickness(5)
            };
            var tb = new TextBlock
            {
                Text = text,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                FontSize = bold ? 12 : 11.5,
                Foreground = (Brush)new BrushConverter().ConvertFromString(fgHex)!,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            border.Child = tb;
            Grid.SetRow(border, row);
            Grid.SetColumn(border, col);
            TimetableGridHost.Children.Add(border);
            return border;
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            var doc = AcademicPrintService.BuildTimetableDocument(_dbPath, true, TxtSemester.Text.Trim(), TxtYear.Text.Trim(), _teacherCode, _teacherName);
            var win = new PrintPreviewWindow(doc, $"ตารางสอน {_teacherName}", isLandscape: true) { Owner = Window.GetWindow(this) };
            win.ShowDialog();
        }
    }
}

