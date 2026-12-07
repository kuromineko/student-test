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
        }

        private void LoadSchoolInfo()
        {
            try
            {
                using var connection = new SqliteConnection($"Data Source={_dbPath}");
                connection.Open();
                string query = "SELECT SchoolId, SchoolName, SchoolLogo FROM MasterSchoolInfo LIMIT 1";

                using var command = new SqliteCommand(query, connection);
                using var reader = command.ExecuteReader();
                if (reader.Read())
                {
                    string schoolName = reader["SchoolName"]?.ToString() ?? string.Empty;
                    string schoolId = reader["SchoolId"]?.ToString() ?? string.Empty;

                    TxtTopSchoolName.Text = schoolName;
                    TxtTopSchoolId.Text = "รหัสสถานศึกษา : " + schoolId;
                    TxtWelcomeSchoolName.Text = $"สถานศึกษา : {schoolName} ({schoolId})";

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

        private void LoadSubjects()
        {
            try
            {
                List<TeacherSubjectModel> subjects = new List<TeacherSubjectModel>();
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

                    // Fallback สำหรับไฟล์ .STDB ที่ถูก Export มาเฉพาะครูท่านเดียวจากเวอร์ชันเก่า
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

                DgTeacherSubjects.ItemsSource = subjects;
                TxtWelcomeSubjectCount.Text = $"รายวิชาที่รับผิดชอบในไฟล์นี้ : {subjects.Count} รายวิชา";

                if (subjects.Count > 0)
                {
                    DgTeacherSubjects.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("ไม่สามารถโหลดรายวิชาได้: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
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
            MessageBox.Show("กรุณาคลิกเลือกรายวิชาในตารางก่อนครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }

        private void OpenManageQuestions(TeacherSubjectModel selectedSubject)
        {
            QuestionManagerWindow manager = new QuestionManagerWindow(_dbPath, selectedSubject) { Owner = this };
            manager.ShowDialog();
        }

        private void OpenQuestionPaper(TeacherSubjectModel selectedSubject)
        {
            string schoolName = TxtTopSchoolName.Text;
            string teacherName = string.IsNullOrWhiteSpace(_teacherName) ? "ไม่ระบุ" : _teacherName;
            QuestionPaperGeneratorWindow generator = new QuestionPaperGeneratorWindow(_dbPath, selectedSubject, schoolName, ImgTopSchoolLogo.Source, teacherName) { Owner = this };
            generator.ShowDialog();
        }

        private void OpenAnswerSheet(TeacherSubjectModel selectedSubject)
        {
            string schoolName = TxtTopSchoolName.Text;
            string teacherName = string.IsNullOrWhiteSpace(_teacherName) ? "ไม่ระบุ" : _teacherName;
            AnswerSheetGeneratorWindow generator = new AnswerSheetGeneratorWindow(_dbPath, selectedSubject, schoolName, teacherName) { Owner = this };
            generator.ShowDialog();
        }

        private void OpenGradeExam(TeacherSubjectModel selectedSubject)
        {
            string schoolName = TxtTopSchoolName.Text;
            string teacherName = string.IsNullOrWhiteSpace(_teacherName) ? "ไม่ระบุ" : _teacherName;
            TeacherGradingWindow gradingWindow = new TeacherGradingWindow(_dbPath, selectedSubject, schoolName, ImgTopSchoolLogo.Source, teacherName) { Owner = this };
            gradingWindow.ShowDialog();
        }

        private void BtnMenuHome_Click(object sender, RoutedEventArgs e)
        {
            TxtTopBarTitle.Text = "1. ข้อมูลครูผู้สอน (หน้าแรก)";
            ViewHome.Visibility = Visibility.Visible;
            ViewSubjects.Visibility = Visibility.Collapsed;
        }

        private void BtnMenuSubjects_Click(object sender, RoutedEventArgs e)
        {
            TxtTopBarTitle.Text = "2. รายวิชาที่รับผิดชอบ";
            ViewHome.Visibility = Visibility.Collapsed;
            ViewSubjects.Visibility = Visibility.Visible;
        }

        private void BtnTopManageQuestions_Click(object sender, RoutedEventArgs e)
        {
            if (GetSelectedSubjectOrWarn() is TeacherSubjectModel s) OpenManageQuestions(s);
        }

        private void BtnTopCreateQuestionPaper_Click(object sender, RoutedEventArgs e)
        {
            if (GetSelectedSubjectOrWarn() is TeacherSubjectModel s) OpenQuestionPaper(s);
        }

        private void BtnTopCreateAnswerSheet_Click(object sender, RoutedEventArgs e)
        {
            if (GetSelectedSubjectOrWarn() is TeacherSubjectModel s) OpenAnswerSheet(s);
        }

        private void BtnTopGradeExam_Click(object sender, RoutedEventArgs e)
        {
            if (GetSelectedSubjectOrWarn() is TeacherSubjectModel s) OpenGradeExam(s);
        }

        private void BtnCreateAnswerSheet_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is TeacherSubjectModel s) OpenAnswerSheet(s);
        }

        private void BtnGradeExam_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is TeacherSubjectModel s) OpenGradeExam(s);
        }

        private void BtnCreateQuestionPaper_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is TeacherSubjectModel s) OpenQuestionPaper(s);
        }

        private void BtnManageQuestions_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is TeacherSubjectModel s) OpenManageQuestions(s);
        }

        private void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}