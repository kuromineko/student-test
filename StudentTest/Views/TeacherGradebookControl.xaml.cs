using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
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
    public class GradeRowModel : INotifyPropertyChanged
    {
        private double _c1, _mid, _c2, _fin;
        private string _special = string.Empty;

        public int Seq { get; set; }
        public string StudentId { get; set; } = string.Empty;
        public string StudentName { get; set; } = string.Empty;
        public string Room { get; set; } = string.Empty;
        public int AttendSessions { get; set; }
        public double AttendPct { get; set; } = 100.0;

        public double SCollect1 { get => _c1; set { _c1 = Math.Max(0, value); NotifyScoreChanged(nameof(SCollect1)); } }
        public double SMidterm { get => _mid; set { _mid = Math.Max(0, value); NotifyScoreChanged(nameof(SMidterm)); } }
        public double SCollect2 { get => _c2; set { _c2 = Math.Max(0, value); NotifyScoreChanged(nameof(SCollect2)); } }
        public double SFinal { get => _fin; set { _fin = Math.Max(0, value); NotifyScoreChanged(nameof(SFinal)); } }

        public string SpecialStatus
        {
            get => _special;
            set { _special = value ?? string.Empty; NotifyScoreChanged(nameof(SpecialStatus)); }
        }

        public double TotalScore => Math.Round(_c1 + _mid + _c2 + _fin, 2);
        public string TotalDisplay => $"{TotalScore:0.#}";
        public string GradeCode => AcademicHelper.ComputeThaiGrade(TotalScore, SpecialStatus);

        public Brush GradeBrush => GradeCode switch
        {
            "4" or "3.5" => Brushes.DarkGreen,
            "3" or "2.5" => new SolidColorBrush(Color.FromRgb(0x1B, 0x3B, 0x6F)),
            "0" or "ร" or "มส." => Brushes.DarkRed,
            _ => Brushes.DarkGoldenrod
        };

        public bool IsAttendRisk => AttendSessions > 0 && AttendPct < 80.0;
        public string AttendDisplay => AttendSessions == 0 ? "-" : (IsAttendRisk ? $"{AttendPct:0.#}% (เสี่ยง)" : $"{AttendPct:0.#}%");
        public Brush AttendBrush => IsAttendRisk ? Brushes.DarkRed : (AttendSessions == 0 ? Brushes.Gray : Brushes.DarkGreen);

        private void NotifyScoreChanged(string prop)
        {
            OnPropertyChanged(prop);
            OnPropertyChanged(nameof(TotalScore));
            OnPropertyChanged(nameof(TotalDisplay));
            OnPropertyChanged(nameof(GradeCode));
            OnPropertyChanged(nameof(GradeBrush));
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public partial class TeacherGradebookControl : UserControl
    {
        private readonly string _dbPath;
        private readonly string _teacherCode;
        private readonly string _teacherName;
        private readonly List<TeacherSubjectModel> _subjects;
        private readonly ObservableCollection<GradeRowModel> _rows = new();
        private int _structureId;
        private bool _loading = true;

        private sealed class SubjItem
        {
            public TeacherSubjectModel Subject { get; set; } = new();
            public string Display => $"{Subject.SubjectCode} {Subject.SubjectName} ({Subject.ClassLevel})";
            public override string ToString() => Display;
        }

        public TeacherGradebookControl(string dbPath, string teacherCode, string teacherName, List<TeacherSubjectModel> subjects, TeacherSubjectModel? initialSubject = null)
        {
            InitializeComponent();
            _dbPath = dbPath;
            _teacherCode = teacherCode;
            _teacherName = teacherName;
            _subjects = subjects;

            SchoolDatabaseService.EnsureSchema(_dbPath);
            var term = AcademicHelper.GetCurrentAcademicTerm(_dbPath);
            TxtSemester.Text = term.Semester;
            TxtYear.Text = term.AcademicYear;

            int selIdx = 0;
            for (int i = 0; i < _subjects.Count; i++)
            {
                CmbSubject.Items.Add(new SubjItem { Subject = _subjects[i] });
                if (initialSubject != null && _subjects[i].SubjectCode == initialSubject.SubjectCode && _subjects[i].ClassLevel == initialSubject.ClassLevel)
                    selIdx = i;
            }
            if (CmbSubject.Items.Count > 0) CmbSubject.SelectedIndex = selIdx;

            DgGradebook.ItemsSource = _rows;
            LoadRooms();
            _loading = false;
            LoadGradebook();
        }

        private TeacherSubjectModel? ActiveSubject => (CmbSubject.SelectedItem as SubjItem)?.Subject;
        private string ActiveRoom => CmbRoom.SelectedIndex <= 0 ? string.Empty : (CmbRoom.SelectedItem?.ToString() ?? string.Empty);

        private void LoadRooms()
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
                LoadRooms();
                _loading = false;
            }
            LoadGradebook();
        }

        private void BtnReloadTerm_Click(object sender, RoutedEventArgs e) => LoadGradebook();

        private void EnsureGradeStructure(SqliteConnection conn, TeacherSubjectModel subj, string sem, string yr)
        {
            using (var check = new SqliteCommand("SELECT Id FROM GradeStructures WHERE Semester=@s AND AcademicYear=@y AND SubjectCode=@sc AND ClassLevel=@lv LIMIT 1", conn))
            {
                check.Parameters.AddWithValue("@s", sem);
                check.Parameters.AddWithValue("@y", yr);
                check.Parameters.AddWithValue("@sc", subj.SubjectCode);
                check.Parameters.AddWithValue("@lv", subj.ClassLevel);
                var existing = check.ExecuteScalar();
                if (existing != null && existing != DBNull.Value)
                {
                    _structureId = Convert.ToInt32(existing);
                    return;
                }
            }

            using var ins = new SqliteCommand(@"
                INSERT INTO GradeStructures (Semester, AcademicYear, SubjectCode, SubjectName, ClassLevel, TeacherCode, TeacherName, Credits, WCollect1, WMidterm, WCollect2, WFinal, UpdatedAt)
                VALUES (@s,@y,@sc,@sn,@lv,@tc,@tn,1.0,20,20,30,30,@up);
                SELECT last_insert_rowid();", conn);
            ins.Parameters.AddWithValue("@s", sem);
            ins.Parameters.AddWithValue("@y", yr);
            ins.Parameters.AddWithValue("@sc", subj.SubjectCode);
            ins.Parameters.AddWithValue("@sn", subj.SubjectName);
            ins.Parameters.AddWithValue("@lv", subj.ClassLevel);
            ins.Parameters.AddWithValue("@tc", _teacherCode);
            ins.Parameters.AddWithValue("@tn", _teacherName);
            ins.Parameters.AddWithValue("@up", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            _structureId = Convert.ToInt32(ins.ExecuteScalar());
        }

        private void LoadGradebook()
        {
            _rows.Clear();
            var subj = ActiveSubject;
            if (subj == null) return;

            string sem = TxtSemester.Text.Trim();
            string yr = TxtYear.Text.Trim();

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                EnsureGradeStructure(conn, subj, sem, yr);

                // โหลดโครงสร้างคะแนน
                using (var sCmd = new SqliteCommand("SELECT * FROM GradeStructures WHERE Id=@id LIMIT 1", conn))
                {
                    sCmd.Parameters.AddWithValue("@id", _structureId);
                    using var sr = sCmd.ExecuteReader();
                    if (sr.Read())
                    {
                        double cr = Convert.ToDouble(sr["Credits"]);
                        double w1 = Convert.ToDouble(sr["WCollect1"]);
                        double wm = Convert.ToDouble(sr["WMidterm"]);
                        double w2 = Convert.ToDouble(sr["WCollect2"]);
                        double wf = Convert.ToDouble(sr["WFinal"]);
                        int pub = Convert.ToInt32(sr["IsPublished"]);

                        TxtCredits.Text = cr.ToString("0.#", CultureInfo.InvariantCulture);
                        TxtW1.Text = w1.ToString("0.#", CultureInfo.InvariantCulture);
                        TxtWMid.Text = wm.ToString("0.#", CultureInfo.InvariantCulture);
                        TxtW2.Text = w2.ToString("0.#", CultureInfo.InvariantCulture);
                        TxtWFin.Text = wf.ToString("0.#", CultureInfo.InvariantCulture);

                        ColC1.Header = $"เก็บ 1 ({w1:0.#})";
                        ColMid.Header = $"กลางภาค ({wm:0.#})";
                        ColC2.Header = $"เก็บ 2 ({w2:0.#})";
                        ColFin.Header = $"ปลายภาค ({wf:0.#})";

                        TxtPublishBadge.Text = pub == 1 ? "สถานะ: ฝ่ายวิชาการอนุมัติประกาศเกรดแล้ว" : "สถานะ: ร่าง (รอฝ่ายวิชาการอนุมัติประกาศ)";
                        TxtPublishBadge.Foreground = pub == 1 ? Brushes.DarkGreen : (Brush)FindResource("ObecWarningBrush");
                    }
                }

                // โหลดร้อยละเวลาเรียนของวิชานี้
                var attMap = new Dictionary<string, (int Tot, double Pct)>();
                using (var aCmd = new SqliteCommand(@"
                    SELECT StudentId, COUNT(*) AS Tot,
                           SUM(CASE WHEN Status IN ('present','late') THEN 1 ELSE 0 END) AS Att
                    FROM AttendanceRecords WHERE SubjectCode=@sc GROUP BY StudentId", conn))
                {
                    aCmd.Parameters.AddWithValue("@sc", subj.SubjectCode);
                    using var ar = aCmd.ExecuteReader();
                    while (ar.Read())
                    {
                        int tot = Convert.ToInt32(ar["Tot"]);
                        int att = ar["Att"] == DBNull.Value ? 0 : Convert.ToInt32(ar["Att"]);
                        attMap[ar["StudentId"]?.ToString() ?? ""] = (tot, tot > 0 ? Math.Round((att / (double)tot) * 100.0, 1) : 100.0);
                    }
                }

                // โหลดคะแนนเก็บเดิม
                var recMap = new Dictionary<string, (double C1, double Mid, double C2, double Fin, string Sp)>();
                using (var gCmd = new SqliteCommand("SELECT StudentId, SCollect1, SMidterm, SCollect2, SFinal, SpecialStatus FROM GradeRecords WHERE StructureId=@sid", conn))
                {
                    gCmd.Parameters.AddWithValue("@sid", _structureId);
                    using var gr = gCmd.ExecuteReader();
                    while (gr.Read())
                    {
                        recMap[gr["StudentId"]?.ToString() ?? ""] = (
                            Convert.ToDouble(gr["SCollect1"]),
                            Convert.ToDouble(gr["SMidterm"]),
                            Convert.ToDouble(gr["SCollect2"]),
                            Convert.ToDouble(gr["SFinal"]),
                            gr["SpecialStatus"]?.ToString() ?? ""
                        );
                    }
                }

                // โหลดรายชื่อนักเรียน
                using (var stCmd = new SqliteCommand("SELECT StudentId, StudentName, Room FROM Students WHERE (@lv='' OR Level=@lv) AND (@rm='' OR Room=@rm) ORDER BY CAST(Room AS INTEGER), Room, StudentId", conn))
                {
                    stCmd.Parameters.AddWithValue("@lv", subj.ClassLevel);
                    stCmd.Parameters.AddWithValue("@rm", ActiveRoom);
                    using var r = stCmd.ExecuteReader();
                    int seq = 1;
                    while (r.Read())
                    {
                        string sid = r["StudentId"]?.ToString() ?? "";
                        recMap.TryGetValue(sid, out var rc);
                        attMap.TryGetValue(sid, out var at);
                        _rows.Add(new GradeRowModel
                        {
                            Seq = seq++,
                            StudentId = sid,
                            StudentName = r["StudentName"]?.ToString() ?? "",
                            Room = r["Room"]?.ToString() ?? "",
                            AttendSessions = at.Tot,
                            AttendPct = at.Tot > 0 ? at.Pct : 100.0,
                            SCollect1 = rc.C1,
                            SMidterm = rc.Mid,
                            SCollect2 = rc.C2,
                            SFinal = rc.Fin,
                            SpecialStatus = rc.Sp ?? string.Empty
                        });
                    }
                }

                UpdateGradeDistSummary();
            }
            catch (Exception ex)
            {
                MessageBox.Show("โหลดสมุดเก็บคะแนนไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void UpdateGradeDistSummary()
        {
            string[] grades = { "4", "3.5", "3", "2.5", "2", "1.5", "1", "0", "ร", "มส." };
            var parts = grades.Select(g => $"เกรด {g}: {_rows.Count(r => r.GradeCode == g)}");
            double avg = _rows.Count > 0 ? _rows.Average(r => r.TotalScore) : 0;
            TxtGradeDist.Text = $"ทั้งหมด {_rows.Count} คน (เฉลี่ย {avg:0.00})  |  " + string.Join(" · ", parts);
        }

        private void DgGradebook_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(UpdateGradeDistSummary));
        }

        private void CmbSpecial_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_loading) UpdateGradeDistSummary();
        }

        private void BtnSaveStructure_Click(object sender, RoutedEventArgs e)
        {
            if (_structureId <= 0) return;
            if (!double.TryParse(TxtCredits.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double cr)) cr = 1.0;
            if (!double.TryParse(TxtW1.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double w1)) w1 = 20;
            if (!double.TryParse(TxtWMid.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double wm)) wm = 20;
            if (!double.TryParse(TxtW2.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double w2)) w2 = 30;
            if (!double.TryParse(TxtWFin.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double wf)) wf = 30;

            double sum = Math.Round(w1 + wm + w2 + wf, 2);
            if (Math.Abs(sum - 100.0) > 0.01)
            {
                MessageBox.Show($"ผลรวมสัดส่วนคะแนนทั้ง 4 ช่องต้องเท่ากับ 100 คะแนน (ตอนนี้รวมได้ {sum:0.##})", "ตรวจสอบสัดส่วนคะแนน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            using var conn = new SqliteConnection($"Data Source={_dbPath}");
            conn.Open();
            using var cmd = new SqliteCommand("UPDATE GradeStructures SET Credits=@cr, WCollect1=@w1, WMidterm=@wm, WCollect2=@w2, WFinal=@wf, UpdatedAt=@up WHERE Id=@id", conn);
            cmd.Parameters.AddWithValue("@cr", Math.Max(0.5, cr));
            cmd.Parameters.AddWithValue("@w1", w1);
            cmd.Parameters.AddWithValue("@wm", wm);
            cmd.Parameters.AddWithValue("@w2", w2);
            cmd.Parameters.AddWithValue("@wf", wf);
            cmd.Parameters.AddWithValue("@up", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            cmd.Parameters.AddWithValue("@id", _structureId);
            cmd.ExecuteNonQuery();

            LoadGradebook();
            MessageBox.Show("บันทึกโครงสร้างสัดส่วนคะแนนเรียบร้อยแล้ว", "บันทึกสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnPullOmr_Click(object sender, RoutedEventArgs e)
        {
            var subj = ActiveSubject;
            if (subj == null || _rows.Count == 0) return;

            string slot = (CmbOmrTarget.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "mid";
            double targetWeight = slot switch
            {
                "c1" => double.TryParse(TxtW1.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var v1) ? v1 : 20,
                "c2" => double.TryParse(TxtW2.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var v2) ? v2 : 30,
                "fin" => double.TryParse(TxtWFin.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var vf) ? vf : 30,
                _ => double.TryParse(TxtWMid.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var vm) ? vm : 20
            };

            var omrMap = new Dictionary<string, double>();
            int maxQ = Math.Max(1, subj.TotalQuestions);

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                using var cmd = new SqliteCommand("SELECT StudentId, Score FROM ExamResults WHERE SubjectCode=@sc AND (ProjectId=@pid OR ProjectId=0)", conn);
                cmd.Parameters.AddWithValue("@sc", subj.SubjectCode);
                cmd.Parameters.AddWithValue("@pid", subj.ProjectId);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    omrMap[r["StudentId"]?.ToString() ?? ""] = Convert.ToDouble(r["Score"]);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("อ่านคะแนน OMR ไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (omrMap.Count == 0)
            {
                MessageBox.Show($"ยังไม่พบผลคะแนนสอบ OMR สำหรับรายวิชา {subj.SubjectCode} ในโครงการนี้", "ไม่พบข้อมูล", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            int updated = 0;
            foreach (var row in _rows)
            {
                if (!omrMap.TryGetValue(row.StudentId, out double rawScore)) continue;
                double scaled = Math.Round(Math.Min(targetWeight, (rawScore / maxQ) * targetWeight), 2);
                if (slot == "c1") row.SCollect1 = scaled;
                else if (slot == "c2") row.SCollect2 = scaled;
                else if (slot == "fin") row.SFinal = scaled;
                else row.SMidterm = scaled;
                updated++;
            }

            UpdateGradeDistSummary();
            MessageBox.Show($"ดึงคะแนนสอบ OMR (เต็ม {maxQ} ข้อ) ปรับสเกลเข้าช่องคะแนนเต็ม {targetWeight:0.#} สำเร็จจำนวน {updated} คน\nกรุณาตรวจสอบแล้วกดปุ่ม \"บันทึกคะแนน & เกรดทั้งหมด\"", "ดึงคะแนนสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnSaveGrades_Click(object sender, RoutedEventArgs e)
        {
            if (_structureId <= 0) return;
            DgGradebook.CommitEdit(DataGridEditingUnit.Row, true);
            string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                using var tx = conn.BeginTransaction();
                using var cmd = new SqliteCommand(@"
                    INSERT INTO GradeRecords (StructureId, StudentId, SCollect1, SMidterm, SCollect2, SFinal, TotalScore, GradeCode, SpecialStatus, Note, UpdatedAt)
                    VALUES (@stid,@sid,@c1,@m,@c2,@f,@tot,@g,@sp,'',@up)
                    ON CONFLICT(StructureId, StudentId) DO UPDATE SET
                        SCollect1=excluded.SCollect1, SMidterm=excluded.SMidterm, SCollect2=excluded.SCollect2, SFinal=excluded.SFinal,
                        TotalScore=excluded.TotalScore, GradeCode=excluded.GradeCode, SpecialStatus=excluded.SpecialStatus, UpdatedAt=excluded.UpdatedAt;", conn, tx);
                foreach (var row in _rows)
                {
                    cmd.Parameters.Clear();
                    cmd.Parameters.AddWithValue("@stid", _structureId);
                    cmd.Parameters.AddWithValue("@sid", row.StudentId);
                    cmd.Parameters.AddWithValue("@c1", row.SCollect1);
                    cmd.Parameters.AddWithValue("@m", row.SMidterm);
                    cmd.Parameters.AddWithValue("@c2", row.SCollect2);
                    cmd.Parameters.AddWithValue("@f", row.SFinal);
                    cmd.Parameters.AddWithValue("@tot", row.TotalScore);
                    cmd.Parameters.AddWithValue("@g", row.GradeCode);
                    cmd.Parameters.AddWithValue("@sp", row.SpecialStatus);
                    cmd.Parameters.AddWithValue("@up", now);
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();

                UpdateGradeDistSummary();
                MessageBox.Show($"บันทึกคะแนนและผลการเรียน ปพ.5 จำนวน {_rows.Count} คน เรียบร้อยแล้ว", "บันทึกสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("บันทึกคะแนนไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnPrintPp5_Click(object sender, RoutedEventArgs e)
        {
            if (_structureId <= 0) return;
            var doc = AcademicPrintService.BuildGradebookPp5Document(_dbPath, _structureId, ActiveRoom);
            new PrintPreviewWindow(doc, $"แบบรายงานผลการเรียน ปพ.5 ({ActiveSubject?.SubjectCode})") { Owner = Window.GetWindow(this) }.ShowDialog();
        }

        private void BtnExportExcel_Click(object sender, RoutedEventArgs e)
        {
            var subj = ActiveSubject;
            if (subj == null || _rows.Count == 0) return;

            var dlg = new SaveFileDialog
            {
                Title = "ส่งออกสมุดเก็บคะแนน ปพ.5 เป็น Excel",
                Filter = "Excel Workbook (*.xlsx)|*.xlsx",
                FileName = SchoolDatabaseService.SanitizeFileName($"Gradebook_PP5_{subj.SubjectCode}_{TxtSemester.Text}_{TxtYear.Text}") + ".xlsx"
            };
            if (dlg.ShowDialog() != true) return;

            try
            {
                using var wb = new XLWorkbook();
                var ws = wb.Worksheets.Add("PP5_" + subj.SubjectCode);
                string[] headers = { "ที่", "รหัสนักเรียน", "ชื่อ - นามสกุล", "ห้อง", $"เก็บ 1 ({TxtW1.Text})", $"กลางภาค ({TxtWMid.Text})", $"เก็บ 2 ({TxtW2.Text})", $"ปลายภาค ({TxtWFin.Text})", "รวม (100)", "เกรด", "สถานะพิเศษ" };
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
                    ws.Cell(r, 4).Value = item.Room;
                    ws.Cell(r, 5).Value = item.SCollect1;
                    ws.Cell(r, 6).Value = item.SMidterm;
                    ws.Cell(r, 7).Value = item.SCollect2;
                    ws.Cell(r, 8).Value = item.SFinal;
                    ws.Cell(r, 9).Value = item.TotalScore;
                    ws.Cell(r, 10).Value = item.GradeCode;
                    ws.Cell(r, 11).Value = item.SpecialStatus;
                    r++;
                }
                ws.Columns().AdjustToContents();
                wb.SaveAs(dlg.FileName);
                MessageBox.Show("ส่งออกไฟล์ Excel ปพ.5 เรียบร้อยแล้ว", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("ส่งออก Excel ไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}

