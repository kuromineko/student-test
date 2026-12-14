using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Data.Sqlite;
using StudentTest.Services;

namespace StudentTest.Views
{
    public class TeacherSubjectModel
    {
        public int ProjectId { get; set; }
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string ClassLevel { get; set; } = string.Empty;
        public int TotalQuestions { get; set; }
    }

    public partial class TeacherDashboardWindow : Window
    {
        private readonly string _dbPath;
        private readonly string _teacherCode;
        private readonly string _teacherName;
        private List<TeacherSubjectModel> _subjects = new();

        public TeacherDashboardWindow(string dbPath, string teacherCode, string teacherName)
        {
            InitializeComponent();
            _dbPath = dbPath;
            _teacherCode = teacherCode;
            _teacherName = teacherName;

            TxtWelcomeTeacherName.Text = $"ชื่อ-นามสกุล : {_teacherName}";
            TxtWelcomeTeacherCode.Text = $"รหัสประจำตัว : {_teacherCode}";
            TxtStatusTeacher.Text = $"ครูผู้สอน : {_teacherName} ({_teacherCode})";
            TxtStatusDbPath.Text = $"ไฟล์ฐานข้อมูล : {_dbPath}";

            SchoolDatabaseService.EnsureSchema(_dbPath);
            LoadSchoolInfo();
            LoadSubjects();
            LoadLatestAdminNotice();
        }

        private void LoadSchoolInfo()
        {
            try
            {
                using var connection = new SqliteConnection($"Data Source={_dbPath}");
                connection.Open();
                using var command = new SqliteCommand("SELECT SchoolId, SchoolName, SchoolLogo FROM MasterSchoolInfo LIMIT 1", connection);
                using var reader = command.ExecuteReader();
                if (reader.Read())
                {
                    string schoolName = reader["SchoolName"]?.ToString() ?? string.Empty;
                    TxtTopSchoolName.Text = schoolName;
                    TxtTopSchoolId.Text = $"ครูผู้สอน : {_teacherName}";
                    TxtWelcomeSchoolName.Text = $"สถานศึกษา : {schoolName}";

                    if (reader["SchoolLogo"] != DBNull.Value)
                    {
                        byte[] imageBytes = (byte[])reader["SchoolLogo"];
                        if (imageBytes.Length > 0)
                        {
                            using var ms = new MemoryStream(imageBytes);
                            var bitmap = new BitmapImage();
                            bitmap.BeginInit();
                            bitmap.CacheOption = BitmapCacheOption.OnLoad;
                            bitmap.StreamSource = ms;
                            bitmap.EndInit();
                            ImgTopSchoolLogo.Source = bitmap;
                        }
                    }
                }
            }
            catch { }
        }

        private void LoadLatestAdminNotice()
        {
            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                using var cmd = new SqliteCommand("SELECT Title, Content FROM Announcements WHERE IsActive=1 AND AuthorRole='admin' AND TargetAudience IN ('all','teachers') ORDER BY IsPinned DESC, Id DESC LIMIT 1", conn);
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    string title = r["Title"]?.ToString() ?? "";
                    string content = r["Content"]?.ToString() ?? "";
                    TxtLatestNotice.Text = $"ประกาศจากฝ่ายวิชาการ: {title} — {content}";
                    BannerAdminNotice.Visibility = Visibility.Visible;
                }
            }
            catch { }
        }

        private void LoadSubjects()
        {
            try
            {
                var subjects = new List<TeacherSubjectModel>();
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string query = @"
                        SELECT ProjectId, SubjectCode, SubjectName, ClassLevel, COALESCE(TotalQuestions, 0) AS TotalQuestions
                        FROM ExamSubjects
                        WHERE TeacherCode = @teacherCode
                           OR (COALESCE(TeacherCode, '') = '' AND TRIM(COALESCE(TeacherName, '')) = @teacherName)
                        ORDER BY ProjectId DESC, ClassLevel, SubjectCode";

                    using (var command = new SqliteCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@teacherCode", _teacherCode);
                        command.Parameters.AddWithValue("@teacherName", _teacherName.Trim());
                        using var reader = command.ExecuteReader();
                        while (reader.Read())
                        {
                            subjects.Add(new TeacherSubjectModel
                            {
                                ProjectId = Convert.ToInt32(reader["ProjectId"]),
                                SubjectCode = reader["SubjectCode"]?.ToString() ?? string.Empty,
                                SubjectName = reader["SubjectName"]?.ToString() ?? string.Empty,
                                ClassLevel = reader["ClassLevel"]?.ToString() ?? string.Empty,
                                TotalQuestions = Convert.ToInt32(reader["TotalQuestions"])
                            });
                        }
                    }

                    // รวมรายวิชาที่ได้รับมอบหมายจากระบบลงทะเบียนเรียนรายห้อง (CourseRegistrations) ด้วย เพื่อให้ครูเช็คชื่อ/กรอกคะแนน ปพ.5 ได้ทันที
                    var existingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var s in subjects) existingKeys.Add($"{s.SubjectCode}|{s.ClassLevel}");

                    string regQuery = @"
                        SELECT SubjectCode, MAX(SubjectName) AS SubjectName, ClassLevel
                        FROM CourseRegistrations
                        WHERE TeacherCode = @teacherCode
                           OR (COALESCE(TeacherCode, '') = '' AND TRIM(COALESCE(TeacherName, '')) = @teacherName)
                        GROUP BY SubjectCode, ClassLevel
                        ORDER BY ClassLevel, SubjectCode";
                    using (var regCmd = new SqliteCommand(regQuery, connection))
                    {
                        regCmd.Parameters.AddWithValue("@teacherCode", _teacherCode);
                        regCmd.Parameters.AddWithValue("@teacherName", _teacherName.Trim());
                        using var rr = regCmd.ExecuteReader();
                        while (rr.Read())
                        {
                            string sc = rr["SubjectCode"]?.ToString() ?? string.Empty;
                            string lv = rr["ClassLevel"]?.ToString() ?? string.Empty;
                            if (existingKeys.Add($"{sc}|{lv}"))
                            {
                                subjects.Add(new TeacherSubjectModel
                                {
                                    ProjectId = 0,
                                    SubjectCode = sc,
                                    SubjectName = rr["SubjectName"]?.ToString() ?? string.Empty,
                                    ClassLevel = lv,
                                    TotalQuestions = 0
                                });
                            }
                        }
                    }

                    if (subjects.Count == 0)
                    {
                        using var teacherCountCmd = new SqliteCommand("SELECT COUNT(*) FROM Teachers", connection);
                        long teacherCount = Convert.ToInt64(teacherCountCmd.ExecuteScalar() ?? 0);
                        if (teacherCount <= 1)
                        {
                            using var fallbackCmd = new SqliteCommand("SELECT ProjectId, SubjectCode, SubjectName, ClassLevel, COALESCE(TotalQuestions, 0) AS TotalQuestions FROM ExamSubjects ORDER BY ClassLevel, SubjectCode", connection);
                            using var reader = fallbackCmd.ExecuteReader();
                            while (reader.Read())
                            {
                                subjects.Add(new TeacherSubjectModel
                                {
                                    ProjectId = Convert.ToInt32(reader["ProjectId"]),
                                    SubjectCode = reader["SubjectCode"]?.ToString() ?? string.Empty,
                                    SubjectName = reader["SubjectName"]?.ToString() ?? string.Empty,
                                    ClassLevel = reader["ClassLevel"]?.ToString() ?? string.Empty,
                                    TotalQuestions = Convert.ToInt32(reader["TotalQuestions"])
                                });
                            }
                        }
                    }
                }

                _subjects = subjects;
                DgTeacherSubjects.ItemsSource = _subjects;
                TxtWelcomeSubjectCount.Text = $"รายวิชาที่รับผิดชอบในไฟล์นี้ : {_subjects.Count} รายวิชา";

                if (_subjects.Count > 0)
                {
                    DgTeacherSubjects.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("ไม่สามารถโหลดรายวิชาได้: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ShowTeacherControl(string title, object content)
        {
            TxtTopBarTitle.Text = title;
            ViewHome.Visibility = Visibility.Collapsed;
            ViewSubjects.Visibility = Visibility.Collapsed;
            TeacherContentArea.Content = content;
            TeacherContentArea.Visibility = Visibility.Visible;
        }

        private void DgTeacherSubjects_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DgTeacherSubjects.SelectedItem is TeacherSubjectModel selected)
            {
                TxtSelectedSubjectBanner.Text = $"วิชาที่เลือก : {selected.SubjectCode} - {selected.SubjectName} (ชั้น {selected.ClassLevel} | {selected.TotalQuestions} ข้อ)";
            }
            else
            {
                TxtSelectedSubjectBanner.Text = "กรุณาคลิกเลือกรายวิชาจากตารางด้านล่าง แล้วเลือกขั้นตอนการทำงาน";
            }
        }

        private TeacherSubjectModel? GetSelectedSubjectOrWarn()
        {
            if (DgTeacherSubjects.SelectedItem is TeacherSubjectModel selected)
            {
                return selected;
            }
            if (_subjects.Count > 0)
            {
                DgTeacherSubjects.SelectedIndex = 0;
                return _subjects[0];
            }
            MessageBox.Show("ยังไม่มีรายวิชาที่ได้รับมอบหมายในไฟล์นี้ครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }

        private void OpenManageQuestions(TeacherSubjectModel selectedSubject) => new QuestionManagerWindow(_dbPath, selectedSubject) { Owner = this }.ShowDialog();

        private void OpenQuestionPaper(TeacherSubjectModel selectedSubject)
        {
            string schoolName = TxtTopSchoolName.Text;
            string teacherName = string.IsNullOrWhiteSpace(_teacherName) ? "ไม่ระบุ" : _teacherName;
            new QuestionPaperGeneratorWindow(_dbPath, selectedSubject, schoolName, ImgTopSchoolLogo.Source, teacherName) { Owner = this }.ShowDialog();
        }

        private void OpenAnswerSheet(TeacherSubjectModel selectedSubject)
        {
            string schoolName = TxtTopSchoolName.Text;
            string teacherName = string.IsNullOrWhiteSpace(_teacherName) ? "ไม่ระบุ" : _teacherName;
            new AnswerSheetGeneratorWindow(_dbPath, selectedSubject, schoolName, teacherName) { Owner = this }.ShowDialog();
        }

        private void OpenGradeExam(TeacherSubjectModel selectedSubject)
        {
            string schoolName = TxtTopSchoolName.Text;
            string teacherName = string.IsNullOrWhiteSpace(_teacherName) ? "ไม่ระบุ" : _teacherName;
            new TeacherGradingWindow(_dbPath, selectedSubject, schoolName, ImgTopSchoolLogo.Source, teacherName) { Owner = this }.ShowDialog();
        }

        private void OpenRosterPrint(TeacherSubjectModel selectedSubject)
        {
            new TeacherRosterPrintWindow(_dbPath, selectedSubject, _teacherName) { Owner = this }.ShowDialog();
        }

        private void OpenAttendance(TeacherSubjectModel? subj = null) => ShowTeacherControl("หมวด 1 · เช็คชื่อและบันทึกเวลาเรียน (แจ้งเตือน <80% เสี่ยง มส.)", new TeacherAttendanceControl(_dbPath, _teacherCode, _teacherName, _subjects, subj));
        private void OpenGradebook(TeacherSubjectModel? subj = null) => ShowTeacherControl("หมวด 2 · สมุดเก็บคะแนน & ตัดเกรดอัตโนมัติ (ปพ.5)", new TeacherGradebookControl(_dbPath, _teacherCode, _teacherName, _subjects, subj));

        private void BtnMenuHome_Click(object sender, RoutedEventArgs e)
        {
            TxtTopBarTitle.Text = "หมวด 4 · ข้อมูลส่วนตัวครูผู้สอน";
            TeacherContentArea.Content = null;
            TeacherContentArea.Visibility = Visibility.Collapsed;
            ViewSubjects.Visibility = Visibility.Collapsed;
            ViewHome.Visibility = Visibility.Visible;
        }

        private void BtnMenuSubjects_Click(object sender, RoutedEventArgs e)
        {
            TxtTopBarTitle.Text = "หมวด 1 · รายวิชาที่รับผิดชอบ (หน้าหลักครูผู้สอน)";
            TeacherContentArea.Content = null;
            TeacherContentArea.Visibility = Visibility.Collapsed;
            ViewHome.Visibility = Visibility.Collapsed;
            ViewSubjects.Visibility = Visibility.Visible;
        }

        private void BtnMenuTimetable_Click(object sender, RoutedEventArgs e) => ShowTeacherControl("หมวด 1 · ตารางสอนของฉัน (จันทร์–ศุกร์)", new TeacherTimetableControl(_dbPath, _teacherCode, _teacherName));
        private void BtnMenuAttendance_Click(object sender, RoutedEventArgs e) => OpenAttendance(DgTeacherSubjects.SelectedItem as TeacherSubjectModel);
        private void BtnMenuAnnouncements_Click(object sender, RoutedEventArgs e) => ShowTeacherControl("หมวด 1 · ประกาศข่าวสารถึงนักเรียน", new ManageAnnouncementsControl(_dbPath, isTeacherMode: true, _teacherCode, _teacherName));
        private void BtnMenuGradebook_Click(object sender, RoutedEventArgs e) => OpenGradebook(DgTeacherSubjects.SelectedItem as TeacherSubjectModel);

        private void BtnMenuGuide_Click(object sender, RoutedEventArgs e) => new UserGuideWindow(1) { Owner = this }.ShowDialog();

        private void BtnQuickAttendance_Click(object sender, RoutedEventArgs e) => OpenAttendance(DgTeacherSubjects.SelectedItem as TeacherSubjectModel);
        private void BtnQuickGradebook_Click(object sender, RoutedEventArgs e) => OpenGradebook(DgTeacherSubjects.SelectedItem as TeacherSubjectModel);
        private void BtnTopManageQuestions_Click(object sender, RoutedEventArgs e) { if (GetSelectedSubjectOrWarn() is TeacherSubjectModel s) OpenManageQuestions(s); }
        private void BtnTopCreateQuestionPaper_Click(object sender, RoutedEventArgs e) { if (GetSelectedSubjectOrWarn() is TeacherSubjectModel s) OpenQuestionPaper(s); }
        private void BtnTopCreateAnswerSheet_Click(object sender, RoutedEventArgs e) { if (GetSelectedSubjectOrWarn() is TeacherSubjectModel s) OpenAnswerSheet(s); }
        private void BtnTopGradeExam_Click(object sender, RoutedEventArgs e) { if (GetSelectedSubjectOrWarn() is TeacherSubjectModel s) OpenGradeExam(s); }
        private void BtnTopRosterPrint_Click(object sender, RoutedEventArgs e) { if (GetSelectedSubjectOrWarn() is TeacherSubjectModel s) OpenRosterPrint(s); }

        private void BtnRowAttendance_Click(object sender, RoutedEventArgs e) { if (sender is Button b && b.DataContext is TeacherSubjectModel s) OpenAttendance(s); }
        private void BtnRowGradebook_Click(object sender, RoutedEventArgs e) { if (sender is Button b && b.DataContext is TeacherSubjectModel s) OpenGradebook(s); }
        private void BtnManageQuestions_Click(object sender, RoutedEventArgs e) { if (sender is Button b && b.DataContext is TeacherSubjectModel s) OpenManageQuestions(s); }
        private void BtnCreateQuestionPaper_Click(object sender, RoutedEventArgs e) { if (sender is Button b && b.DataContext is TeacherSubjectModel s) OpenQuestionPaper(s); }
        private void BtnCreateAnswerSheet_Click(object sender, RoutedEventArgs e) { if (sender is Button b && b.DataContext is TeacherSubjectModel s) OpenAnswerSheet(s); }
        private void BtnGradeExam_Click(object sender, RoutedEventArgs e) { if (sender is Button b && b.DataContext is TeacherSubjectModel s) OpenGradeExam(s); }
        private void BtnRowRoster_Click(object sender, RoutedEventArgs e) { if (sender is Button b && b.DataContext is TeacherSubjectModel s) OpenRosterPrint(s); }

        private void BtnLogout_Click(object sender, RoutedEventArgs e) => Close();
    }
}