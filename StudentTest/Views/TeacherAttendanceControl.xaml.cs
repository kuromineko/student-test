using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using StudentTest.Services;

namespace StudentTest.Views
{
    public class AttendanceRowModel : INotifyPropertyChanged
    {
        private string _status = "present";
        private string _note = string.Empty;

        public int Seq { get; set; }
        public string StudentId { get; set; } = string.Empty;
        public string StudentName { get; set; } = string.Empty;
        public string Level { get; set; } = string.Empty;
        public string Room { get; set; } = string.Empty;
        public int TotalSessions { get; set; }
        public int CountPresent { get; set; }
        public int CountLate { get; set; }
        public int CountLeave { get; set; }
        public int CountAbsent { get; set; }

        public string Status
        {
            get => _status;
            set { _status = value; OnPropertyChanged(nameof(Status)); }
        }

        public string Note
        {
            get => _note;
            set { _note = value; OnPropertyChanged(nameof(Note)); }
        }

        public double AttendancePercent => TotalSessions > 0 ? Math.Round(((CountPresent + CountLate) / (double)TotalSessions) * 100.0, 1) : 100.0;
        public bool IsRiskMs => TotalSessions > 0 && AttendancePercent < 80.0;
        public string CumulativeSummary => TotalSessions > 0 ? $"{CountPresent}/{CountLate}/{CountLeave}/{CountAbsent} ({TotalSessions})" : "ยังไม่เคยเช็ค";
        public string PercentDisplay => TotalSessions > 0 ? $"{AttendancePercent:0.0}%" : "-";
        public string EligibilityText => IsRiskMs ? "เสี่ยง มส. (<80%)" : "มีสิทธิ์สอบ";
        public Brush EligibilityBrush => IsRiskMs ? Brushes.DarkRed : Brushes.DarkGreen;

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public partial class TeacherAttendanceControl : UserControl
    {
        private readonly string _dbPath;
        private readonly string _teacherCode;
        private readonly string _teacherName;
        private readonly List<TeacherSubjectModel> _subjects;
        private readonly ObservableCollection<AttendanceRowModel> _rows = new();
        private bool _loading = true;

        private sealed class SubjChoice
        {
            public TeacherSubjectModel Subject { get; set; } = new();
            public string Display => $"{Subject.SubjectCode} {Subject.SubjectName} ({Subject.ClassLevel})";
            public override string ToString() => Display;
        }

        public TeacherAttendanceControl(string dbPath, string teacherCode, string teacherName, List<TeacherSubjectModel> subjects, TeacherSubjectModel? initialSubject = null)
        {
            InitializeComponent();
            _dbPath = dbPath;
            _teacherCode = teacherCode;
            _teacherName = teacherName;
            _subjects = subjects;

            SchoolDatabaseService.EnsureSchema(_dbPath);
            DpDate.SelectedDate = DateTime.Today;

            var periods = AcademicHelper.GetTimetableConfig(_dbPath).GetOrderedPeriods();
            foreach (var p in periods)
                CmbPeriod.Items.Add(new ComboBoxItem { Content = $"คาบที่ {p.No} ({p.Start}–{p.End})", Tag = p.No });
            if (CmbPeriod.Items.Count > 0) CmbPeriod.SelectedIndex = 0;

            int selIdx = 0;
            for (int i = 0; i < _subjects.Count; i++)
            {
                CmbSubject.Items.Add(new SubjChoice { Subject = _subjects[i] });
                if (initialSubject != null && _subjects[i].SubjectCode == initialSubject.SubjectCode && _subjects[i].ClassLevel == initialSubject.ClassLevel)
                    selIdx = i;
            }
            if (CmbSubject.Items.Count > 0) CmbSubject.SelectedIndex = selIdx;

            DgAttendance.ItemsSource = _rows;
            LoadRoomsForSelectedSubject();
            _loading = false;
            LoadAttendanceData();
        }

        private TeacherSubjectModel? ActiveSubject => (CmbSubject.SelectedItem as SubjChoice)?.Subject;
        private string ActiveRoom => CmbRoom.SelectedIndex <= 0 ? string.Empty : (CmbRoom.SelectedItem?.ToString() ?? string.Empty);
        private string ActiveDate => (DpDate.SelectedDate ?? DateTime.Today).ToString("yyyy-MM-dd");
        private int ActivePeriod => (CmbPeriod.SelectedItem as ComboBoxItem)?.Tag is int p ? p : 1;

        private void LoadRoomsForSelectedSubject()
        {
            CmbRoom.Items.Clear();
            CmbRoom.Items.Add("ทุกห้อง");
            var subj = ActiveSubject;
            if (subj != null)
            {
                try
                {
                    using var conn = new SqliteConnection($"Data Source={_dbPath}");
                    conn.Open();
                    using var cmd = new SqliteCommand("SELECT DISTINCT Room FROM Students WHERE (@lv='' OR Level=@lv) AND Room != '' ORDER BY CAST(Room AS INTEGER), Room", conn);
                    cmd.Parameters.AddWithValue("@lv", subj.ClassLevel);
                    using var r = cmd.ExecuteReader();
                    while (r.Read()) CmbRoom.Items.Add(r[0]?.ToString() ?? string.Empty);
                }
                catch { }
            }
            CmbRoom.SelectedIndex = 0;
        }

        private void Filter_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            if (sender == CmbSubject)
            {
                _loading = true;
                LoadRoomsForSelectedSubject();
                _loading = false;
            }
            LoadAttendanceData();
        }

        private void DpDate_SelectedDateChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            LoadAttendanceData();
        }

        private void LoadAttendanceData()
        {
            _rows.Clear();
            PanelRecentSessions.Children.Clear();
            var subj = ActiveSubject;
            if (subj == null)
            {
                TxtSessionStatus.Text = "ยังไม่มีรายวิชาที่รับผิดชอบ";
                return;
            }

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();

                // 1. บันทึกของวันที่/คาบนี้
                var dayMap = new Dictionary<string, (string Status, string Note)>();
                using (var dCmd = new SqliteCommand("SELECT StudentId, Status, Note FROM AttendanceRecords WHERE SubjectCode=@sc AND AttendDate=@dt AND PeriodNo=@p", conn))
                {
                    dCmd.Parameters.AddWithValue("@sc", subj.SubjectCode);
                    dCmd.Parameters.AddWithValue("@dt", ActiveDate);
                    dCmd.Parameters.AddWithValue("@p", ActivePeriod);
                    using var r = dCmd.ExecuteReader();
                    while (r.Read())
                        dayMap[r["StudentId"]?.ToString() ?? ""] = (r["Status"]?.ToString() ?? "present", r["Note"]?.ToString() ?? "");
                }

                // 2. สะสมทั้งหมดของวิชานี้
                var sumMap = new Dictionary<string, (int Tot, int Pr, int Lt, int Lv, int Ab)>();
                using (var sCmd = new SqliteCommand(@"
                    SELECT StudentId, COUNT(*) AS Tot,
                           SUM(CASE WHEN Status='present' THEN 1 ELSE 0 END) AS Pr,
                           SUM(CASE WHEN Status='late' THEN 1 ELSE 0 END) AS Lt,
                           SUM(CASE WHEN Status='leave' THEN 1 ELSE 0 END) AS Lv,
                           SUM(CASE WHEN Status='absent' THEN 1 ELSE 0 END) AS Ab
                    FROM AttendanceRecords WHERE SubjectCode=@sc GROUP BY StudentId", conn))
                {
                    sCmd.Parameters.AddWithValue("@sc", subj.SubjectCode);
                    using var r = sCmd.ExecuteReader();
                    while (r.Read())
                    {
                        sumMap[r["StudentId"]?.ToString() ?? ""] = (
                            Convert.ToInt32(r["Tot"]),
                            r["Pr"] == DBNull.Value ? 0 : Convert.ToInt32(r["Pr"]),
                            r["Lt"] == DBNull.Value ? 0 : Convert.ToInt32(r["Lt"]),
                            r["Lv"] == DBNull.Value ? 0 : Convert.ToInt32(r["Lv"]),
                            r["Ab"] == DBNull.Value ? 0 : Convert.ToInt32(r["Ab"])
                        );
                    }
                }

                // 3. รายชื่อนักเรียนในระดับชั้น/ห้อง
                using (var stCmd = new SqliteCommand("SELECT StudentId, StudentName, Level, Room FROM Students WHERE (@lv='' OR Level=@lv) AND (@rm='' OR Room=@rm) ORDER BY CAST(Room AS INTEGER), Room, StudentId", conn))
                {
                    stCmd.Parameters.AddWithValue("@lv", subj.ClassLevel);
                    stCmd.Parameters.AddWithValue("@rm", ActiveRoom);
                    using var r = stCmd.ExecuteReader();
                    int seq = 1;
                    while (r.Read())
                    {
                        string sid = r["StudentId"]?.ToString() ?? "";
                        dayMap.TryGetValue(sid, out var dm);
                        sumMap.TryGetValue(sid, out var sm);
                        _rows.Add(new AttendanceRowModel
                        {
                            Seq = seq++,
                            StudentId = sid,
                            StudentName = r["StudentName"]?.ToString() ?? "",
                            Level = r["Level"]?.ToString() ?? "",
                            Room = r["Room"]?.ToString() ?? "",
                            Status = string.IsNullOrEmpty(dm.Status) ? "present" : dm.Status,
                            Note = dm.Note ?? string.Empty,
                            TotalSessions = sm.Tot,
                            CountPresent = sm.Pr,
                            CountLate = sm.Lt,
                            CountLeave = sm.Lv,
                            CountAbsent = sm.Ab
                        });
                    }
                }

                int riskCount = _rows.Count(x => x.IsRiskMs);
                string savedTxt = dayMap.Count > 0 ? $"บันทึกคาบนี้แล้ว ({dayMap.Count} คน)" : "ยังไม่ได้บันทึกคาบนี้";
                TxtSessionStatus.Text = $"{subj.SubjectCode} · {AcademicHelper.FormatThaiDateWeekday(ActiveDate)} คาบ {ActivePeriod} — {savedTxt}" + (riskCount > 0 ? $" | เสี่ยง มส. {riskCount} คน" : "");

                // 4. ประวัติคาบล่าสุด
                using (var hCmd = new SqliteCommand("SELECT DISTINCT AttendDate, PeriodNo FROM AttendanceRecords WHERE SubjectCode=@sc ORDER BY AttendDate DESC, PeriodNo DESC LIMIT 10", conn))
                {
                    hCmd.Parameters.AddWithValue("@sc", subj.SubjectCode);
                    using var r = hCmd.ExecuteReader();
                    while (r.Read())
                    {
                        string dtStr = r["AttendDate"]?.ToString() ?? "";
                        int pNo = Convert.ToInt32(r["PeriodNo"]);
                        var b = new Button
                        {
                            Content = $"{dtStr} (คาบ {pNo})",
                            Style = (Style)FindResource("ObecSecondaryButton"),
                            Height = 26,
                            FontSize = 11.5,
                            Padding = new Thickness(8, 2, 8, 2),
                            Margin = new Thickness(0, 0, 6, 4)
                        };
                        b.Click += (_, _) =>
                        {
                            _loading = true;
                            if (DateTime.TryParse(dtStr, out var d)) DpDate.SelectedDate = d;
                            foreach (ComboBoxItem ci in CmbPeriod.Items)
                            {
                                if (ci.Tag is int pv && pv == pNo) { CmbPeriod.SelectedItem = ci; break; }
                            }
                            _loading = false;
                            LoadAttendanceData();
                        };
                        PanelRecentSessions.Children.Add(b);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("โหลดข้อมูลเช็คชื่อไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnMarkAllPresent_Click(object sender, RoutedEventArgs e)
        {
            foreach (var row in _rows) row.Status = "present";
        }

        private void BtnSaveAttendance_Click(object sender, RoutedEventArgs e)
        {
            var subj = ActiveSubject;
            if (subj == null || _rows.Count == 0) return;

            DgAttendance.CommitEdit(DataGridEditingUnit.Row, true);
            string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                using var tx = conn.BeginTransaction();
                using var cmd = new SqliteCommand(@"
                    INSERT INTO AttendanceRecords (SubjectCode, ClassLevel, Room, AttendDate, PeriodNo, StudentId, Status, Note, RecordedBy, UpdatedAt)
                    VALUES (@sc,@lv,@rm,@dt,@p,@sid,@st,@nt,@by,@up)
                    ON CONFLICT(SubjectCode, AttendDate, PeriodNo, StudentId) DO UPDATE SET
                        Status=excluded.Status, Note=excluded.Note, RecordedBy=excluded.RecordedBy, UpdatedAt=excluded.UpdatedAt;", conn, tx);
                foreach (var row in _rows)
                {
                    cmd.Parameters.Clear();
                    cmd.Parameters.AddWithValue("@sc", subj.SubjectCode);
                    cmd.Parameters.AddWithValue("@lv", row.Level);
                    cmd.Parameters.AddWithValue("@rm", row.Room);
                    cmd.Parameters.AddWithValue("@dt", ActiveDate);
                    cmd.Parameters.AddWithValue("@p", ActivePeriod);
                    cmd.Parameters.AddWithValue("@sid", row.StudentId);
                    cmd.Parameters.AddWithValue("@st", string.IsNullOrWhiteSpace(row.Status) ? "present" : row.Status);
                    cmd.Parameters.AddWithValue("@nt", row.Note ?? string.Empty);
                    cmd.Parameters.AddWithValue("@by", _teacherCode);
                    cmd.Parameters.AddWithValue("@up", now);
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();

                LoadAttendanceData();
                MessageBox.Show($"บันทึกการเช็คชื่อวันที่ {AcademicHelper.FormatThaiDateWeekday(ActiveDate)} คาบที่ {ActivePeriod} จำนวน {_rows.Count} คน เรียบร้อยแล้ว", "บันทึกสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("บันทึกการเช็คชื่อไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnPrintSummary_Click(object sender, RoutedEventArgs e)
        {
            var subj = ActiveSubject;
            if (subj == null) return;
            var doc = AcademicPrintService.BuildAttendanceReportDocument(_dbPath, subj.SubjectCode, subj.SubjectName, subj.ClassLevel, _teacherName, ActiveRoom);
            new PrintPreviewWindow(doc, $"สรุปเวลาเรียน {subj.SubjectCode}") { Owner = Window.GetWindow(this) }.ShowDialog();
        }

        private void BtnExportExcel_Click(object sender, RoutedEventArgs e)
        {
            var subj = ActiveSubject;
            if (subj == null || _rows.Count == 0) return;

            var dlg = new SaveFileDialog
            {
                Title = "ส่งออกสรุปเวลาเรียนเป็น Excel",
                Filter = "Excel Workbook (*.xlsx)|*.xlsx",
                FileName = SchoolDatabaseService.SanitizeFileName($"Attendance_{subj.SubjectCode}_{DateTime.Now:yyyyMMdd}") + ".xlsx"
            };
            if (dlg.ShowDialog() != true) return;

            try
            {
                using var wb = new XLWorkbook();
                var ws = wb.Worksheets.Add("Attendance");
                string[] headers = { "ที่", "รหัสนักเรียน", "ชื่อ - นามสกุล", "ชั้น/ห้อง", "รวมคาบ", "มา", "สาย", "ลา", "ขาด", "ร้อยละ (%)", "สิทธิ์สอบ (≥80%)" };
                for (int c = 0; c < headers.Length; c++)
                {
                    ws.Cell(1, c + 1).Value = headers[c];
                    ws.Cell(1, c + 1).Style.Font.Bold = true;
                    ws.Cell(1, c + 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#DCE7F5");
                }
                int r = 2;
                foreach (var item in _rows)
                {
                    ws.Cell(r, 1).Value = item.Seq;
                    ws.Cell(r, 2).Value = item.StudentId;
                    ws.Cell(r, 3).Value = item.StudentName;
                    ws.Cell(r, 4).Value = $"{item.Level}/{item.Room}";
                    ws.Cell(r, 5).Value = item.TotalSessions;
                    ws.Cell(r, 6).Value = item.CountPresent;
                    ws.Cell(r, 7).Value = item.CountLate;
                    ws.Cell(r, 8).Value = item.CountLeave;
                    ws.Cell(r, 9).Value = item.CountAbsent;
                    ws.Cell(r, 10).Value = item.TotalSessions > 0 ? item.AttendancePercent : 100.0;
                    ws.Cell(r, 11).Value = item.EligibilityText;
                    r++;
                }
                ws.Columns().AdjustToContents();
                wb.SaveAs(dlg.FileName);
                MessageBox.Show("ส่งออกไฟล์ Excel สรุปเวลาเรียนเรียบร้อยแล้ว", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("ส่งออก Excel ไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}

