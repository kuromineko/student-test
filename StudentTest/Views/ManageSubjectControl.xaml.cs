using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using StudentTest.Services;

namespace StudentTest.Views
{
    public class ExamSubjectModel
    {
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string ClassLevel { get; set; } = string.Empty;
        public string TeacherCode { get; set; } = string.Empty;
        public string TeacherName { get; set; } = string.Empty;
        public int TotalQuestions { get; set; }
    }

    public class MasterSubjectItem
    {
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string ClassLevel { get; set; } = string.Empty;
        public string DisplayText => $"{SubjectCode} - {SubjectName} ({ClassLevel})";
    }

    public class MasterTeacherItem
    {
        public string TeacherCode { get; set; } = string.Empty;
        public string TeacherName { get; set; } = string.Empty;
    }

    public class TeacherExportGroupItem
    {
        public string TeacherCode { get; set; } = string.Empty;
        public string TeacherName { get; set; } = string.Empty;
        public int SubjectCount { get; set; }
        public string SubjectCodesSummary { get; set; } = string.Empty;
        public string DisplayText => string.IsNullOrWhiteSpace(TeacherCode)
            ? $"{TeacherName} ({SubjectCount} วิชา: {SubjectCodesSummary})"
            : $"{TeacherCode} - {TeacherName} ({SubjectCount} วิชา: {SubjectCodesSummary})";
    }

    public partial class ManageSubjectControl : UserControl
    {
        private readonly string _dbPath;
        private readonly int _currentProjectId;
        private readonly string _projectName;
        private List<TeacherExportGroupItem> _teacherExportGroups = new();

        public ManageSubjectControl(string dbPath, int projectId, string projectName)
        {
            InitializeComponent();
            _dbPath = dbPath;
            _currentProjectId = projectId;
            _projectName = projectName;

            TxtHeader.Text = $"จัดการรายวิชาและส่งออกไฟล์รายครู - โครงการ: {projectName}";

            SchoolDatabaseService.EnsureSchema(_dbPath);
            LoadMasterDataForComboBox();
            LoadSubjects();
        }

        private void LoadMasterDataForComboBox()
        {
            try
            {
                using var connection = new SqliteConnection($"Data Source={_dbPath}");
                connection.Open();

                List<MasterSubjectItem> subjects = new List<MasterSubjectItem>();
                using (var cmd = new SqliteCommand("SELECT SubjectCode, SubjectName, Level FROM Subjects ORDER BY SubjectCode", connection))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        subjects.Add(new MasterSubjectItem
                        {
                            SubjectCode = reader["SubjectCode"]?.ToString() ?? string.Empty,
                            SubjectName = reader["SubjectName"]?.ToString() ?? string.Empty,
                            ClassLevel = reader["Level"]?.ToString() ?? string.Empty
                        });
                    }
                }
                CmbMasterSubject.ItemsSource = subjects;
                CmbMasterSubject.DisplayMemberPath = "DisplayText";

                List<MasterTeacherItem> teachers = new List<MasterTeacherItem>();
                using (var cmd = new SqliteCommand("SELECT TeacherCode, TRIM(COALESCE(FirstName, '') || ' ' || COALESCE(LastName, '')) AS TeacherName FROM Teachers ORDER BY TeacherCode", connection))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        teachers.Add(new MasterTeacherItem
                        {
                            TeacherCode = reader["TeacherCode"]?.ToString() ?? string.Empty,
                            TeacherName = reader["TeacherName"]?.ToString() ?? string.Empty
                        });
                    }
                }
                CmbMasterTeacher.ItemsSource = teachers;
                CmbMasterTeacher.DisplayMemberPath = "TeacherName";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"ไม่สามารถโหลดข้อมูลพื้นฐานได้: {ex.Message}", "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LoadSubjects()
        {
            try
            {
                List<ExamSubjectModel> subjectList = new List<ExamSubjectModel>();
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string query = @"
                        SELECT SubjectId, SubjectCode, SubjectName, ClassLevel,
                               COALESCE(TeacherCode, '') AS TeacherCode,
                               COALESCE(TeacherName, '') AS TeacherName,
                               COALESCE(TotalQuestions, 0) AS TotalQuestions
                        FROM ExamSubjects
                        WHERE ProjectId = @projectId
                        ORDER BY TeacherCode, TeacherName, SubjectCode";
                    using var command = new SqliteCommand(query, connection);
                    command.Parameters.AddWithValue("@projectId", _currentProjectId);
                    using var reader = command.ExecuteReader();
                    while (reader.Read())
                    {
                        subjectList.Add(new ExamSubjectModel
                        {
                            SubjectId = Convert.ToInt32(reader["SubjectId"]),
                            SubjectCode = reader["SubjectCode"]?.ToString() ?? string.Empty,
                            SubjectName = reader["SubjectName"]?.ToString() ?? string.Empty,
                            ClassLevel = reader["ClassLevel"]?.ToString() ?? string.Empty,
                            TeacherCode = reader["TeacherCode"]?.ToString() ?? string.Empty,
                            TeacherName = reader["TeacherName"]?.ToString() ?? string.Empty,
                            TotalQuestions = Convert.ToInt32(reader["TotalQuestions"])
                        });
                    }
                }

                DgSubjects.ItemsSource = subjectList;

                // จัดกลุ่มรายวิชาตามครู 1 คน เพื่อใช้สำหรับส่งออกไฟล์แบบ 1 ไฟล์ต่อครู 1 คน
                _teacherExportGroups = subjectList
                    .GroupBy(s => !string.IsNullOrWhiteSpace(s.TeacherCode) ? s.TeacherCode.Trim() : s.TeacherName.Trim(), StringComparer.OrdinalIgnoreCase)
                    .Select(g =>
                    {
                        var first = g.First();
                        return new TeacherExportGroupItem
                        {
                            TeacherCode = first.TeacherCode.Trim(),
                            TeacherName = first.TeacherName.Trim(),
                            SubjectCount = g.Count(),
                            SubjectCodesSummary = string.Join(", ", g.Select(x => $"{x.SubjectCode}({x.ClassLevel})"))
                        };
                    })
                    .OrderBy(t => t.TeacherCode)
                    .ThenBy(t => t.TeacherName)
                    .ToList();

                CmbExportTeacher.ItemsSource = _teacherExportGroups;
                if (_teacherExportGroups.Count > 0)
                {
                    CmbExportTeacher.SelectedIndex = 0;
                }

                TxtSummaryCounts.Text = $"ทั้งหมด {subjectList.Count} รายวิชา | ครูผู้สอน {_teacherExportGroups.Count} คน";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"ไม่สามารถโหลดข้อมูลรายวิชาได้: {ex.Message}", "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnBack_Click(object sender, RoutedEventArgs e)
        {
            if (Window.GetWindow(this) is SchoolAdminDashboardWindow parentWindow)
            {
                parentWindow.MainContentArea.Content = new ManageExamProjectControl(_dbPath);
            }
        }

        private void BtnImportFromReg_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(TxtTotalQuestions.Text.Trim(), out int defaultQuestions) || defaultQuestions <= 0 || defaultQuestions > 100)
            {
                defaultQuestions = 50;
            }

            try
            {
                int added = 0;
                int skipped = 0;
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();

                string sem = "1", yr = string.Empty;
                using (var pCmd = new SqliteCommand("SELECT Semester, AcademicYear FROM ExamProjects WHERE ProjectId = @pid LIMIT 1", conn))
                {
                    pCmd.Parameters.AddWithValue("@pid", _currentProjectId);
                    using var pr = pCmd.ExecuteReader();
                    if (pr.Read())
                    {
                        sem = pr["Semester"]?.ToString() ?? "1";
                        yr = pr["AcademicYear"]?.ToString() ?? string.Empty;
                    }
                }

                var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var exCmd = new SqliteCommand("SELECT SubjectCode, ClassLevel FROM ExamSubjects WHERE ProjectId = @pid", conn))
                {
                    exCmd.Parameters.AddWithValue("@pid", _currentProjectId);
                    using var er = exCmd.ExecuteReader();
                    while (er.Read())
                    {
                        existing.Add($"{er["SubjectCode"]}|{er["ClassLevel"]}");
                    }
                }

                var regs = new List<(string Code, string Name, string Level, string TCode, string TName)>();
                string regSql = @"
                    SELECT SubjectCode, MAX(SubjectName) AS SubjectName, ClassLevel,
                           MAX(TeacherCode) AS TeacherCode, MAX(TeacherName) AS TeacherName
                    FROM CourseRegistrations
                    WHERE (@y = '' OR (Semester = @s AND AcademicYear = @y))
                    GROUP BY SubjectCode, ClassLevel
                    ORDER BY ClassLevel, SubjectCode";
                using (var rCmd = new SqliteCommand(regSql, conn))
                {
                    rCmd.Parameters.AddWithValue("@s", sem);
                    rCmd.Parameters.AddWithValue("@y", yr);
                    using var rr = rCmd.ExecuteReader();
                    while (rr.Read())
                    {
                        regs.Add((
                            rr["SubjectCode"]?.ToString() ?? string.Empty,
                            rr["SubjectName"]?.ToString() ?? string.Empty,
                            rr["ClassLevel"]?.ToString() ?? string.Empty,
                            rr["TeacherCode"]?.ToString() ?? string.Empty,
                            rr["TeacherName"]?.ToString() ?? string.Empty
                        ));
                    }
                }

                if (regs.Count == 0)
                {
                    MessageBox.Show($"ไม่พบข้อมูลลงทะเบียนเรียนในภาคเรียนที่ {sem}/{yr}\nกรุณาไปกำหนดรายวิชาในเมนู 'ลงทะเบียนเรียนรายห้อง' ก่อนครับ", "ไม่พบข้อมูลลงทะเบียนเรียน", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                using var tx = conn.BeginTransaction();
                foreach (var r in regs)
                {
                    string key = $"{r.Code}|{r.Level}";
                    if (existing.Contains(key))
                    {
                        skipped++;
                        continue;
                    }
                    using var ins = new SqliteCommand(@"
                        INSERT INTO ExamSubjects (ProjectId, SubjectCode, SubjectName, ClassLevel, TeacherCode, TeacherName, TotalQuestions)
                        VALUES (@pid, @code, @name, @lvl, @tc, @tn, @tq)", conn, tx);
                    ins.Parameters.AddWithValue("@pid", _currentProjectId);
                    ins.Parameters.AddWithValue("@code", r.Code);
                    ins.Parameters.AddWithValue("@name", r.Name);
                    ins.Parameters.AddWithValue("@lvl", r.Level);
                    ins.Parameters.AddWithValue("@tc", r.TCode);
                    ins.Parameters.AddWithValue("@tn", r.TName);
                    ins.Parameters.AddWithValue("@tq", defaultQuestions);
                    ins.ExecuteNonQuery();
                    existing.Add(key);
                    added++;
                }
                tx.Commit();

                LoadSubjects();
                MessageBox.Show($"ดึงรายวิชาจากลงทะเบียนเรียนเข้าโครงการสอบสำเร็จ!\n- เพิ่มใหม่: {added} รายวิชา\n- ข้ามวิชาที่มีอยู่แล้ว: {skipped} รายวิชา", "ดึงข้อมูลสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("ดึงรายวิชาไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnSaveSubject_Click(object sender, RoutedEventArgs e)
        {
            if (CmbMasterSubject.SelectedItem == null || CmbMasterTeacher.SelectedItem == null)
            {
                MessageBox.Show("กรุณาเลือกรายวิชาและครูผู้สอนจากตัวเลือกให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!int.TryParse(TxtTotalQuestions.Text.Trim(), out int totalQuestions) || totalQuestions <= 0 || totalQuestions > 100)
            {
                MessageBox.Show("จำนวนข้อสอบต้องเป็นตัวเลขระหว่าง 1 ถึง 100 ข้อ (ตามรูปแบบกระดาษคำตอบ OMR)", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var selectedSubject = (MasterSubjectItem)CmbMasterSubject.SelectedItem;
            var selectedTeacher = (MasterTeacherItem)CmbMasterTeacher.SelectedItem;

            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();

                    using (var checkCmd = new SqliteCommand(
                        "SELECT COUNT(*) FROM ExamSubjects WHERE ProjectId = @projectId AND SubjectCode = @code AND ClassLevel = @class",
                        connection))
                    {
                        checkCmd.Parameters.AddWithValue("@projectId", _currentProjectId);
                        checkCmd.Parameters.AddWithValue("@code", selectedSubject.SubjectCode);
                        checkCmd.Parameters.AddWithValue("@class", selectedSubject.ClassLevel);

                        long existingCount = Convert.ToInt64(checkCmd.ExecuteScalar() ?? 0);
                        if (existingCount > 0)
                        {
                            MessageBox.Show($"รายวิชา '{selectedSubject.SubjectCode}' ระดับชั้น '{selectedSubject.ClassLevel}' ถูกเพิ่มในโครงการนี้แล้ว", "ข้อมูลซ้ำ", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }
                    }

                    string insertQuery = @"
                        INSERT INTO ExamSubjects (ProjectId, SubjectCode, SubjectName, ClassLevel, TeacherCode, TeacherName, TotalQuestions)
                        VALUES (@projectId, @code, @name, @class, @teacherCode, @teacher, @total)";

                    using var command = new SqliteCommand(insertQuery, connection);
                    command.Parameters.AddWithValue("@projectId", _currentProjectId);
                    command.Parameters.AddWithValue("@code", selectedSubject.SubjectCode);
                    command.Parameters.AddWithValue("@name", selectedSubject.SubjectName);
                    command.Parameters.AddWithValue("@class", selectedSubject.ClassLevel);
                    command.Parameters.AddWithValue("@teacherCode", selectedTeacher.TeacherCode);
                    command.Parameters.AddWithValue("@teacher", selectedTeacher.TeacherName);
                    command.Parameters.AddWithValue("@total", totalQuestions);
                    command.ExecuteNonQuery();
                }

                MessageBox.Show("เพิ่มรายวิชาเข้าโครงการสอบเรียบร้อยแล้ว", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
                CmbMasterSubject.SelectedIndex = -1;
                LoadSubjects();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"เกิดข้อผิดพลาดในการบันทึก: {ex.Message}", "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnDeleteSubject_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.DataContext is not ExamSubjectModel selectedSubject)
            {
                return;
            }

            var confirm = MessageBox.Show(
                $"ต้องการลบรายวิชา '{selectedSubject.SubjectCode} - {selectedSubject.SubjectName}' ({selectedSubject.ClassLevel}) ออกจากโครงการนี้ใช่หรือไม่?",
                "ยืนยันการลบ", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                using var connection = new SqliteConnection($"Data Source={_dbPath}");
                connection.Open();
                using var cmd = new SqliteCommand("DELETE FROM ExamSubjects WHERE SubjectId = @id", connection);
                cmd.Parameters.AddWithValue("@id", selectedSubject.SubjectId);
                cmd.ExecuteNonQuery();

                LoadSubjects();
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการลบรายวิชา: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string BuildTeacherExportFileName(TeacherExportGroupItem teacher)
        {
            string idPart = string.IsNullOrWhiteSpace(teacher.TeacherCode) ? "TEACHER" : teacher.TeacherCode;
            return SchoolDatabaseService.SanitizeFileName($"{idPart}_{teacher.TeacherName}_{_projectName}") + ".STDB";
        }

        // ==========================================
        // ส่งออกไฟล์ .STDB ของครูที่เลือก (1 คน = 1 ไฟล์ รวมทุกวิชาของครูคนนั้น)
        // ==========================================
        private void BtnExportSelectedTeacher_Click(object sender, RoutedEventArgs e)
        {
            if (CmbExportTeacher.SelectedItem is not TeacherExportGroupItem selectedTeacher)
            {
                MessageBox.Show("กรุณาเลือกครูผู้สอนที่ต้องการส่งออกไฟล์ก่อน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                Filter = "StudentTest Database (*.STDB)|*.STDB",
                FileName = BuildTeacherExportFileName(selectedTeacher),
                Title = $"ส่งออกไฟล์ฐานข้อมูลให้ครู {selectedTeacher.TeacherName}"
            };

            if (saveFileDialog.ShowDialog() != true) return;

            try
            {
                int subjectCount = SchoolDatabaseService.ExportTeacherDatabase(
                    _dbPath,
                    saveFileDialog.FileName,
                    _currentProjectId,
                    selectedTeacher.TeacherCode,
                    selectedTeacher.TeacherName);

                MessageBox.Show(
                    $"ส่งออกไฟล์สำหรับครู '{selectedTeacher.TeacherName}' สำเร็จแล้ว!\n\n" +
                    $"รวมรายวิชาในไฟล์: {subjectCount} วิชา ({selectedTeacher.SubjectCodesSummary})\n" +
                    $"ตำแหน่งไฟล์: {saveFileDialog.FileName}\n\n" +
                    "(ลบบัญชีฝ่ายวิชาการและข้อมูลครูท่านอื่นออกเรียบร้อยแล้ว)",
                    "ส่งออกสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการส่งออกไฟล์: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ==========================================
        // ส่งออกไฟล์ .STDB ให้ครูทุกคนในโครงการพร้อมกัน (แยกคนละ 1 ไฟล์)
        // ==========================================
        private void BtnExportAllTeachers_Click(object sender, RoutedEventArgs e)
        {
            if (_teacherExportGroups.Count == 0)
            {
                MessageBox.Show("ยังไม่มีรายวิชาและครูผู้สอนในโครงการนี้", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            OpenFolderDialog folderDialog = new OpenFolderDialog
            {
                Title = "เลือกโฟลเดอร์สำหรับบันทึกไฟล์ .STDB แยกรายครูทุกคน"
            };

            if (folderDialog.ShowDialog() != true) return;

            try
            {
                int exportedFiles = 0;
                int totalSubjects = 0;

                foreach (var teacher in _teacherExportGroups)
                {
                    string outputPath = Path.Combine(folderDialog.FolderName, BuildTeacherExportFileName(teacher));
                    int count = SchoolDatabaseService.ExportTeacherDatabase(
                        _dbPath,
                        outputPath,
                        _currentProjectId,
                        teacher.TeacherCode,
                        teacher.TeacherName);

                    exportedFiles++;
                    totalSubjects += count;
                }

                MessageBox.Show(
                    $"ส่งออกไฟล์ให้ครูทุกคนเรียบร้อยแล้ว!\n\n" +
                    $"จำนวนไฟล์ที่สร้าง: {exportedFiles} ไฟล์ (1 ไฟล์ต่อครู 1 คน)\n" +
                    $"รวมทั้งหมด: {totalSubjects} รายวิชา\n" +
                    $"โฟลเดอร์ปลายทาง: {folderDialog.FolderName}",
                    "ส่งออกทั้งหมดสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการส่งออกไฟล์ทั้งหมด: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}