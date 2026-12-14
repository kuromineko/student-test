using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Data.Sqlite;
using StudentTest.Services;

namespace StudentTest.Views
{
    public partial class ManageTimetableControl : UserControl
    {
        private readonly string _dbPath;
        private TimetableConfig _cfg = TimetableConfig.CreateDefault();
        private readonly Dictionary<int, (TextBox Start, TextBox End)> _periodBoxes = new();
        private bool _isInitializing = true;

        private sealed class PickItem
        {
            public string Code { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
            public string TeacherCode { get; set; } = string.Empty;
            public string TeacherName { get; set; } = string.Empty;
            public string Classroom { get; set; } = string.Empty;
            public bool IsRegistered { get; set; }
            public string Display
            {
                get
                {
                    if (string.IsNullOrEmpty(Code)) return Name;
                    if (IsRegistered)
                    {
                        string tPart = string.IsNullOrWhiteSpace(TeacherName) ? "" : $" — {TeacherName}";
                        return $"[ลงทะเบียน] {Code} {Name}{tPart}";
                    }
                    return $"{Code} — {Name}";
                }
            }
            public override string ToString() => Display;
        }

        private sealed class SlotRecord
        {
            public int Id { get; set; }
            public int DayOfWeek { get; set; }
            public int PeriodNo { get; set; }
            public string SubjectCode { get; set; } = string.Empty;
            public string SubjectName { get; set; } = string.Empty;
            public string TeacherCode { get; set; } = string.Empty;
            public string TeacherName { get; set; } = string.Empty;
            public string Classroom { get; set; } = string.Empty;
        }

        public ManageTimetableControl(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;
            SchoolDatabaseService.EnsureSchema(_dbPath);

            var term = AcademicHelper.GetCurrentAcademicTerm(_dbPath);
            TxtSemester.Text = term.Semester;
            TxtYear.Text = term.AcademicYear;

            for (int c = 4; c <= 12; c++)
                CmbCfgPeriodCount.Items.Add(new ComboBoxItem { Content = $"{c} คาบ", Tag = c });
            CmbCfgLunchAfter.Items.Add(new ComboBoxItem { Content = "ไม่มีพัก", Tag = 0 });
            for (int la = 1; la <= 11; la++)
                CmbCfgLunchAfter.Items.Add(new ComboBoxItem { Content = $"หลังคาบที่ {la}", Tag = la });

            LoadLookups();
            LoadPeriodConfigUi();
            _isInitializing = false;
            BuildTimetableGrid();
        }

        private void LoadLookups()
        {
            CmbLevel.Items.Clear();
            CmbSubjectPick.Items.Clear();
            CmbTeacher.Items.Clear();
            CmbSubjectPick.Items.Add(new PickItem { Code = "", Name = "-- เลือกรายวิชาหรือพิมพ์เอง --" });
            CmbTeacher.Items.Add(new PickItem { Code = "", Name = "-- ไม่ระบุครูผู้สอน --" });

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();

                using (var cmd = new SqliteCommand("SELECT DISTINCT Level FROM Students WHERE Level != '' ORDER BY Level", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read()) CmbLevel.Items.Add(r[0]?.ToString() ?? string.Empty);
                }
                if (CmbLevel.Items.Count == 0)
                {
                    foreach (var lv in new[] { "ป.1", "ป.2", "ป.3", "ป.4", "ป.5", "ป.6", "ม.1", "ม.2", "ม.3", "ม.4", "ม.5", "ม.6" })
                        CmbLevel.Items.Add(lv);
                }
                CmbLevel.SelectedIndex = 0;

                using (var cmd = new SqliteCommand("SELECT SubjectCode, SubjectName FROM Subjects ORDER BY SubjectCode", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        CmbSubjectPick.Items.Add(new PickItem { Code = r["SubjectCode"]?.ToString() ?? "", Name = r["SubjectName"]?.ToString() ?? "" });
                }

                using (var cmd = new SqliteCommand("SELECT TeacherCode, TRIM(COALESCE(Prefix,'') || COALESCE(FirstName,'') || ' ' || COALESCE(LastName,'')) AS FullName FROM Teachers ORDER BY TeacherCode", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        CmbTeacher.Items.Add(new PickItem { Code = r["TeacherCode"]?.ToString() ?? "", Name = r["FullName"]?.ToString() ?? "" });
                }
            }
            catch { }

            CmbSubjectPick.SelectedIndex = 0;
            CmbTeacher.SelectedIndex = 0;
        }

        private void LoadPeriodConfigUi()
        {
            _cfg = AcademicHelper.GetTimetableConfig(_dbPath);
            var ordered = _cfg.GetOrderedPeriods();
            int count = ordered.Count;

            TxtPeriodCfgBtn.Text = $"ตั้งเวลาคาบเรียน ({count} คาบ · เริ่ม {ordered[0].Start} น.)";
            TxtGenStart.Text = ordered[0].Start;
            TxtCfgLunchStart.Text = _cfg.LunchStart;
            TxtCfgLunchEnd.Text = _cfg.LunchEnd;
            TxtCfgLunchLabel.Text = _cfg.LunchLabel;

            SelectComboByTag(CmbCfgPeriodCount, count);
            SelectComboByTag(CmbCfgLunchAfter, _cfg.LunchAfter);

            RebuildPeriodEditorBoxes(count);
            RefreshPeriodDropdown();
        }

        private static void SelectComboByTag(ComboBox cb, int tagVal)
        {
            foreach (ComboBoxItem item in cb.Items)
            {
                if (item.Tag is int v && v == tagVal)
                {
                    cb.SelectedItem = item;
                    return;
                }
            }
            if (cb.Items.Count > 0) cb.SelectedIndex = 0;
        }

        private void RebuildPeriodEditorBoxes(int count)
        {
            PanelPeriodEditors.Children.Clear();
            _periodBoxes.Clear();

            for (int i = 1; i <= count; i++)
            {
                string st = _cfg.Periods.TryGetValue(i.ToString(), out var pair) && pair.Length >= 2 ? pair[0] : $"{8 + i:00}:00";
                string et = pair != null && pair.Length >= 2 ? pair[1] : $"{8 + i:00}:50";

                var card = new Border
                {
                    Background = Brushes.White,
                    BorderBrush = (Brush)new BrushConverter().ConvertFromString("#C5D2E0")!,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(8, 6, 8, 6),
                    Margin = new Thickness(0, 0, 8, 8)
                };
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock { Text = $"คาบที่ {i}", FontWeight = FontWeights.Bold, FontSize = 11.5, Foreground = (Brush)FindResource("ObecNavyBrush"), Margin = new Thickness(0, 0, 0, 4) });
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                var tbS = new TextBox { Text = st, Width = 58, Height = 26, TextAlignment = TextAlignment.Center, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };
                var tbE = new TextBox { Text = et, Width = 58, Height = 26, TextAlignment = TextAlignment.Center, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };
                row.Children.Add(tbS);
                row.Children.Add(new TextBlock { Text = "–", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) });
                row.Children.Add(tbE);
                sp.Children.Add(row);
                card.Child = sp;

                _periodBoxes[i] = (tbS, tbE);
                PanelPeriodEditors.Children.Add(card);
            }
        }

        private void RefreshPeriodDropdown()
        {
            int prev = (CmbPeriod.SelectedItem as ComboBoxItem)?.Tag is int t ? t : 1;
            CmbPeriod.Items.Clear();
            foreach (var p in _cfg.GetOrderedPeriods())
            {
                CmbPeriod.Items.Add(new ComboBoxItem { Content = $"คาบ {p.No} ({p.Start}–{p.End})", Tag = p.No });
            }
            SelectComboByTag(CmbPeriod, prev);
        }

        private void CmbCfgPeriodCount_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing) return;
            if (CmbCfgPeriodCount.SelectedItem is ComboBoxItem ci && ci.Tag is int cnt)
            {
                RebuildPeriodEditorBoxes(cnt);
            }
        }

        private void BtnTogglePeriodCfg_Click(object sender, RoutedEventArgs e)
        {
            PanelPeriodConfig.Visibility = PanelPeriodConfig.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        }

        private static int ParseHHMM(string hhmm, int fallbackMin)
        {
            var parts = (hhmm ?? "").Trim().Split(':');
            if (parts.Length == 2 && int.TryParse(parts[0], out int h) && int.TryParse(parts[1], out int m))
                return Math.Clamp(h, 0, 23) * 60 + Math.Clamp(m, 0, 59);
            return fallbackMin;
        }

        private static string FormatHHMM(int totalMin)
        {
            totalMin = ((totalMin % 1440) + 1440) % 1440;
            return $"{totalMin / 60:00}:{totalMin % 60:00}";
        }

        private void ApplyPreset(string startHHMM, int durMin, int count, int lunchAfter, int lunchMin)
        {
            TxtGenStart.Text = startHHMM;
            TxtGenDur.Text = durMin.ToString();
            TxtGenLunchDur.Text = lunchMin.ToString();
            _isInitializing = true;
            SelectComboByTag(CmbCfgPeriodCount, count);
            SelectComboByTag(CmbCfgLunchAfter, lunchAfter);
            RebuildPeriodEditorBoxes(count);
            _isInitializing = false;
            AutoFillPeriodBoxes();
        }

        private void AutoFillPeriodBoxes()
        {
            int count = (CmbCfgPeriodCount.SelectedItem as ComboBoxItem)?.Tag is int c ? c : 8;
            int lunchAfter = (CmbCfgLunchAfter.SelectedItem as ComboBoxItem)?.Tag is int la ? la : 3;
            int cur = ParseHHMM(TxtGenStart.Text, 9 * 60);
            int dur = int.TryParse(TxtGenDur.Text.Trim(), out int d) ? Math.Clamp(d, 20, 120) : 50;
            int lDur = int.TryParse(TxtGenLunchDur.Text.Trim(), out int ld) ? Math.Clamp(ld, 20, 120) : 60;

            if (_periodBoxes.Count != count) RebuildPeriodEditorBoxes(count);

            for (int i = 1; i <= count; i++)
            {
                int st = cur;
                int et = cur + dur;
                _periodBoxes[i].Start.Text = FormatHHMM(st);
                _periodBoxes[i].End.Text = FormatHHMM(et);
                cur = et;
                if (lunchAfter > 0 && i == lunchAfter)
                {
                    TxtCfgLunchStart.Text = FormatHHMM(cur);
                    cur += lDur;
                    TxtCfgLunchEnd.Text = FormatHHMM(cur);
                }
            }
        }

        private void BtnPreset0900_50_Click(object sender, RoutedEventArgs e) => ApplyPreset("09:00", 50, 8, 3, 60);
        private void BtnPreset0900_60_Click(object sender, RoutedEventArgs e) => ApplyPreset("09:00", 60, 7, 3, 60);
        private void BtnPreset0830_50_Click(object sender, RoutedEventArgs e) => ApplyPreset("08:30", 50, 8, 4, 60);
        private void BtnAutoGenPeriods_Click(object sender, RoutedEventArgs e) => AutoFillPeriodBoxes();

        private void BtnSavePeriodConfig_Click(object sender, RoutedEventArgs e)
        {
            int count = (CmbCfgPeriodCount.SelectedItem as ComboBoxItem)?.Tag is int c ? c : 8;
            int lunchAfter = (CmbCfgLunchAfter.SelectedItem as ComboBoxItem)?.Tag is int la ? la : 3;
            if (lunchAfter >= count) lunchAfter = 0;

            var newPeriods = new Dictionary<string, string[]>();
            for (int i = 1; i <= count; i++)
            {
                string st = _periodBoxes.ContainsKey(i) ? _periodBoxes[i].Start.Text.Trim() : "09:00";
                string et = _periodBoxes.ContainsKey(i) ? _periodBoxes[i].End.Text.Trim() : "09:50";
                newPeriods[i.ToString()] = new[] { FormatHHMM(ParseHHMM(st, 9 * 60)), FormatHHMM(ParseHHMM(et, 9 * 60 + 50)) };
            }

            var newCfg = new TimetableConfig
            {
                Periods = newPeriods,
                LunchAfter = lunchAfter,
                LunchStart = FormatHHMM(ParseHHMM(TxtCfgLunchStart.Text, 11 * 60 + 30)),
                LunchEnd = FormatHHMM(ParseHHMM(TxtCfgLunchEnd.Text, 12 * 60 + 30)),
                LunchLabel = string.IsNullOrWhiteSpace(TxtCfgLunchLabel.Text) ? "พักกลางวัน" : TxtCfgLunchLabel.Text.Trim()
            };

            AcademicHelper.SaveTimetableConfig(_dbPath, newCfg);
            LoadPeriodConfigUi();
            BuildTimetableGrid();
            PanelPeriodConfig.Visibility = Visibility.Collapsed;
            MessageBox.Show($"บันทึกโครงสร้างเวลาเรียน ({count} คาบ · เริ่ม {newPeriods["1"][0]} น.) เรียบร้อยแล้ว", "บันทึกสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void RefreshSubjectPickerForRoom()
        {
            string sem = TxtSemester.Text.Trim();
            string yr = TxtYear.Text.Trim();
            string lvl = (CmbLevel.Text ?? string.Empty).Trim();
            string rm = TxtRoom.Text.Trim();

            CmbSubjectPick.Items.Clear();
            CmbSubjectPick.Items.Add(new PickItem { Code = "", Name = "-- เลือกรายวิชาหรือพิมพ์เอง --" });

            var regCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();

                using (var cmd = new SqliteCommand(@"
                    SELECT r.SubjectCode, r.SubjectName, r.TeacherCode, r.TeacherName, r.Classroom
                    FROM CourseRegistrations r
                    LEFT JOIN SubjectGroups g ON g.Id = r.GroupId
                    WHERE r.Semester=@s AND r.AcademicYear=@y AND r.ClassLevel=@lv AND r.Room=@rm
                    ORDER BY COALESCE(g.SortOrder, 999) ASC, r.SubjectCode ASC", conn))
                {
                    cmd.Parameters.AddWithValue("@s", sem);
                    cmd.Parameters.AddWithValue("@y", yr);
                    cmd.Parameters.AddWithValue("@lv", lvl);
                    cmd.Parameters.AddWithValue("@rm", rm);
                    using var r = cmd.ExecuteReader();
                    while (r.Read())
                    {
                        string sc = r["SubjectCode"]?.ToString() ?? "";
                        regCodes.Add(sc);
                        CmbSubjectPick.Items.Add(new PickItem
                        {
                            Code = sc,
                            Name = r["SubjectName"]?.ToString() ?? "",
                            TeacherCode = r["TeacherCode"]?.ToString() ?? "",
                            TeacherName = r["TeacherName"]?.ToString() ?? "",
                            Classroom = r["Classroom"]?.ToString() ?? "",
                            IsRegistered = true
                        });
                    }
                }

                using (var cmd = new SqliteCommand("SELECT SubjectCode, SubjectName FROM Subjects ORDER BY SubjectCode", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        string sc = r["SubjectCode"]?.ToString() ?? "";
                        if (regCodes.Contains(sc)) continue;
                        CmbSubjectPick.Items.Add(new PickItem { Code = sc, Name = r["SubjectName"]?.ToString() ?? "" });
                    }
                }
            }
            catch { }

            CmbSubjectPick.SelectedIndex = 0;
        }

        private void CmbSubjectPick_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbSubjectPick.SelectedItem is PickItem item && !string.IsNullOrEmpty(item.Code))
            {
                TxtSubjCode.Text = item.Code;
                TxtSubjName.Text = item.Name;
                if (item.IsRegistered)
                {
                    if (!string.IsNullOrWhiteSpace(item.Classroom))
                    {
                        TxtClassroom.Text = item.Classroom;
                    }
                    if (!string.IsNullOrWhiteSpace(item.TeacherCode))
                    {
                        foreach (PickItem t in CmbTeacher.Items)
                        {
                            if (string.Equals(t.Code, item.TeacherCode, StringComparison.OrdinalIgnoreCase))
                            {
                                CmbTeacher.SelectedItem = t;
                                break;
                            }
                        }
                    }
                }
            }
        }

        private void BtnLoad_Click(object sender, RoutedEventArgs e) => BuildTimetableGrid();

        private void BuildTimetableGrid()
        {
            RefreshSubjectPickerForRoom();
            string sem = TxtSemester.Text.Trim();
            string yr = TxtYear.Text.Trim();
            string lvl = (CmbLevel.Text ?? string.Empty).Trim();
            string rm = TxtRoom.Text.Trim();

            TxtFormTitle.Text = $"เพิ่ม / แก้ไขคาบเรียน ชั้น {lvl}/{rm} (ภาคเรียนที่ {sem}/{yr})";
            TxtGridHeader.Text = $"ตารางเรียนชั้น {lvl}/{rm} — ภาคเรียนที่ {sem}/{yr}";

            var periods = _cfg.GetOrderedPeriods();
            bool hasLunch = _cfg.LunchAfter > 0 && _cfg.LunchAfter < periods.Count;
            var slots = new Dictionary<(int Dow, int P), SlotRecord>();

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                using var cmd = new SqliteCommand("SELECT * FROM ClassTimetables WHERE Semester=@s AND AcademicYear=@y AND ClassLevel=@lv AND Room=@rm", conn);
                cmd.Parameters.AddWithValue("@s", sem);
                cmd.Parameters.AddWithValue("@y", yr);
                cmd.Parameters.AddWithValue("@lv", lvl);
                cmd.Parameters.AddWithValue("@rm", rm);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    var sl = new SlotRecord
                    {
                        Id = Convert.ToInt32(r["Id"]),
                        DayOfWeek = Convert.ToInt32(r["DayOfWeek"]),
                        PeriodNo = Convert.ToInt32(r["PeriodNo"]),
                        SubjectCode = r["SubjectCode"]?.ToString() ?? "",
                        SubjectName = r["SubjectName"]?.ToString() ?? "",
                        TeacherCode = r["TeacherCode"]?.ToString() ?? "",
                        TeacherName = r["TeacherName"]?.ToString() ?? "",
                        Classroom = r["Classroom"]?.ToString() ?? ""
                    };
                    slots[(sl.DayOfWeek, sl.PeriodNo)] = sl;
                }
            }
            catch { }

            TimetableGridHost.Children.Clear();
            TimetableGridHost.RowDefinitions.Clear();
            TimetableGridHost.ColumnDefinitions.Clear();

            TimetableGridHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
            var colMap = new List<(bool IsLunch, int PeriodNo, string Start, string End)>();
            foreach (var p in periods)
            {
                colMap.Add((false, p.No, p.Start, p.End));
                TimetableGridHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 104 });
                if (hasLunch && p.No == _cfg.LunchAfter)
                {
                    colMap.Add((true, 0, _cfg.LunchStart, _cfg.LunchEnd));
                    TimetableGridHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
                }
            }

            TimetableGridHost.RowDefinitions.Add(new RowDefinition { Height = new GridLength(46) });
            for (int d = 1; d <= 5; d++)
                TimetableGridHost.RowDefinitions.Add(new RowDefinition { Height = new GridLength(80) });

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
                            var b = AddCell(1, c + 1, $"{_cfg.LunchLabel}\n{_cfg.LunchStart}\n–\n{_cfg.LunchEnd}", true, "#FEFCE8", "#854D0E");
                            Grid.SetRowSpan(b, 5);
                        }
                        continue;
                    }

                    slots.TryGetValue((d, col.PeriodNo), out var sl);
                    string cellText = sl != null
                        ? ((!string.IsNullOrWhiteSpace(sl.SubjectCode) ? sl.SubjectCode + "\n" : "")
                            + sl.SubjectName
                            + (!string.IsNullOrWhiteSpace(sl.TeacherName) ? "\n" + sl.TeacherName : "")
                            + (!string.IsNullOrWhiteSpace(sl.Classroom) ? "\nห้อง " + sl.Classroom : ""))
                        : "+ เพิ่ม";

                    var cellBorder = AddCell(d, c + 1, cellText, sl != null && string.IsNullOrWhiteSpace(sl.TeacherName), sl != null ? "#F0F7FF" : "#FFFFFF", sl != null ? "#1B3B6F" : "#CBD5E1");
                    cellBorder.Cursor = Cursors.Hand;
                    int capD = d, capP = col.PeriodNo;
                    SlotRecord? capSl = sl;
                    cellBorder.MouseLeftButtonUp += (_, _) => FillFormForSlot(capD, capP, capSl);
                }
            }
        }

        private void FillFormForSlot(int dow, int periodNo, SlotRecord? sl)
        {
            SelectComboByTag(CmbDow, dow);
            SelectComboByTag(CmbPeriod, periodNo);
            TxtSubjCode.Text = sl?.SubjectCode ?? string.Empty;
            TxtSubjName.Text = sl?.SubjectName ?? string.Empty;
            TxtClassroom.Text = sl?.Classroom ?? string.Empty;

            string tc = sl?.TeacherCode ?? string.Empty;
            CmbTeacher.SelectedIndex = 0;
            foreach (PickItem item in CmbTeacher.Items)
            {
                if (string.Equals(item.Code, tc, StringComparison.OrdinalIgnoreCase))
                {
                    CmbTeacher.SelectedItem = item;
                    break;
                }
            }
            TxtSubjName.Focus();
        }

        private Border AddCell(int row, int col, string text, bool bold, string bgHex, string fgHex)
        {
            var border = new Border
            {
                Background = (Brush)new BrushConverter().ConvertFromString(bgHex)!,
                BorderBrush = (Brush)new BrushConverter().ConvertFromString("#C5D2E0")!,
                BorderThickness = new Thickness(0.5),
                Padding = new Thickness(4)
            };
            border.Child = new TextBlock
            {
                Text = text,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                FontSize = 11.5,
                Foreground = (Brush)new BrushConverter().ConvertFromString(fgHex)!,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetRow(border, row);
            Grid.SetColumn(border, col);
            TimetableGridHost.Children.Add(border);
            return border;
        }

        private void BtnSaveSlot_Click(object sender, RoutedEventArgs e)
        {
            string sem = TxtSemester.Text.Trim();
            string yr = TxtYear.Text.Trim();
            string lvl = (CmbLevel.Text ?? string.Empty).Trim();
            string rm = TxtRoom.Text.Trim();
            string sCode = TxtSubjCode.Text.Trim();
            string sName = TxtSubjName.Text.Trim();
            string classroom = TxtClassroom.Text.Trim();

            if (string.IsNullOrWhiteSpace(sName))
            {
                MessageBox.Show("กรุณาระบุชื่อรายวิชาหรือกิจกรรมในคาบเรียน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            int dow = (CmbDow.SelectedItem as ComboBoxItem)?.Tag is int d ? d : 1;
            int pno = (CmbPeriod.SelectedItem as ComboBoxItem)?.Tag is int p ? p : 1;
            string startT = _cfg.Periods.TryGetValue(pno.ToString(), out var pair) && pair.Length >= 2 ? pair[0] : "09:00";
            string endT = pair != null && pair.Length >= 2 ? pair[1] : "09:50";

            var tItem = CmbTeacher.SelectedItem as PickItem;
            string tCode = tItem != null && !string.IsNullOrEmpty(tItem.Code) ? tItem.Code : string.Empty;
            string tName = tItem != null && !string.IsNullOrEmpty(tItem.Code) ? tItem.Name : string.Empty;

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();

                string clashMsg = string.Empty;
                if (!string.IsNullOrEmpty(tCode))
                {
                    using var clCmd = new SqliteCommand(@"
                        SELECT ClassLevel, Room, SubjectName FROM ClassTimetables
                        WHERE Semester=@s AND AcademicYear=@y AND DayOfWeek=@d AND PeriodNo=@p
                          AND TeacherCode=@tc AND NOT (ClassLevel=@lv AND Room=@rm)
                        LIMIT 1", conn);
                    clCmd.Parameters.AddWithValue("@s", sem);
                    clCmd.Parameters.AddWithValue("@y", yr);
                    clCmd.Parameters.AddWithValue("@d", dow);
                    clCmd.Parameters.AddWithValue("@p", pno);
                    clCmd.Parameters.AddWithValue("@tc", tCode);
                    clCmd.Parameters.AddWithValue("@lv", lvl);
                    clCmd.Parameters.AddWithValue("@rm", rm);
                    using var r = clCmd.ExecuteReader();
                    if (r.Read())
                    {
                        clashMsg = $"\n\nคำเตือน: ครู {tName} มีคาบสอนชนกับชั้น {r["ClassLevel"]}/{r["Room"]} วิชา {r["SubjectName"]}";
                    }
                }

                using var cmd = new SqliteCommand(@"
                    INSERT INTO ClassTimetables (Semester, AcademicYear, DayOfWeek, PeriodNo, StartTime, EndTime, ClassLevel, Room, SubjectCode, SubjectName, TeacherCode, TeacherName, Classroom, CreatedAt)
                    VALUES (@s,@y,@d,@p,@st,@et,@lv,@rm,@sc,@sn,@tc,@tn,@cr,@dt)
                    ON CONFLICT(Semester, AcademicYear, DayOfWeek, PeriodNo, ClassLevel, Room) DO UPDATE SET
                        StartTime=excluded.StartTime, EndTime=excluded.EndTime, SubjectCode=excluded.SubjectCode,
                        SubjectName=excluded.SubjectName, TeacherCode=excluded.TeacherCode, TeacherName=excluded.TeacherName,
                        Classroom=excluded.Classroom, CreatedAt=excluded.CreatedAt;", conn);
                cmd.Parameters.AddWithValue("@s", sem);
                cmd.Parameters.AddWithValue("@y", yr);
                cmd.Parameters.AddWithValue("@d", dow);
                cmd.Parameters.AddWithValue("@p", pno);
                cmd.Parameters.AddWithValue("@st", startT);
                cmd.Parameters.AddWithValue("@et", endT);
                cmd.Parameters.AddWithValue("@lv", lvl);
                cmd.Parameters.AddWithValue("@rm", rm);
                cmd.Parameters.AddWithValue("@sc", sCode);
                cmd.Parameters.AddWithValue("@sn", sName);
                cmd.Parameters.AddWithValue("@tc", tCode);
                cmd.Parameters.AddWithValue("@tn", tName);
                cmd.Parameters.AddWithValue("@cr", classroom);
                cmd.Parameters.AddWithValue("@dt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.ExecuteNonQuery();

                BuildTimetableGrid();
                if (!string.IsNullOrEmpty(clashMsg))
                {
                    MessageBox.Show("บันทึกคาบเรียนแล้ว" + clashMsg, "พบคาบสอนชน", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("บันทึกคาบเรียนไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnClearSlot_Click(object sender, RoutedEventArgs e)
        {
            int dow = (CmbDow.SelectedItem as ComboBoxItem)?.Tag is int d ? d : 1;
            int pno = (CmbPeriod.SelectedItem as ComboBoxItem)?.Tag is int p ? p : 1;
            using var conn = new SqliteConnection($"Data Source={_dbPath}");
            conn.Open();
            using var cmd = new SqliteCommand("DELETE FROM ClassTimetables WHERE Semester=@s AND AcademicYear=@y AND DayOfWeek=@d AND PeriodNo=@p AND ClassLevel=@lv AND Room=@rm", conn);
            cmd.Parameters.AddWithValue("@s", TxtSemester.Text.Trim());
            cmd.Parameters.AddWithValue("@y", TxtYear.Text.Trim());
            cmd.Parameters.AddWithValue("@d", dow);
            cmd.Parameters.AddWithValue("@p", pno);
            cmd.Parameters.AddWithValue("@lv", (CmbLevel.Text ?? string.Empty).Trim());
            cmd.Parameters.AddWithValue("@rm", TxtRoom.Text.Trim());
            cmd.ExecuteNonQuery();
            BuildTimetableGrid();
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            string lvl = (CmbLevel.Text ?? string.Empty).Trim();
            string rm = TxtRoom.Text.Trim();
            var doc = AcademicPrintService.BuildTimetableDocument(_dbPath, false, TxtSemester.Text.Trim(), TxtYear.Text.Trim(), lvl, rm);
            var win = new PrintPreviewWindow(doc, $"ตารางเรียนชั้น {lvl}/{rm}", isLandscape: true) { Owner = Window.GetWindow(this) };
            win.ShowDialog();
        }
    }
}

