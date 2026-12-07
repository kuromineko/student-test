using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Data.Sqlite;

namespace StudentTest.Views
{
    public class TeacherSubjectModel
    {
        public string SubjectCode { get; set; }
        public string SubjectName { get; set; }
        public string ClassLevel { get; set; }
        public int TotalQuestions { get; set; }
    }

    public partial class TeacherDashboardWindow : Window
    {
        private string _dbPath;
        private string _teacherCode;
        private string _teacherName;

        // รับค่ามาจากหน้า Login
        public TeacherDashboardWindow(string dbPath, string teacherCode, string teacherName)
        {
            InitializeComponent();
            _dbPath = dbPath;
            _teacherCode = teacherCode;
            _teacherName = teacherName;

            // นำข้อมูลไปใส่ในหน้า Home
            TxtWelcomeTeacherName.Text = $"ชื่อ-นามสกุล: {_teacherName}";
            TxtWelcomeTeacherCode.Text = $"รหัสประจำตัว: {_teacherCode}";

            LoadSchoolInfo();
            LoadSubjects();
        }

        // ==========================================
        // ดึงข้อมูลโรงเรียนมาแสดงที่ Topbar และ Home
        // ==========================================
        private void LoadSchoolInfo()
        {
            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string query = "SELECT SchoolId, SchoolName, SchoolLogo FROM MasterSchoolInfo LIMIT 1";

                    using (var command = new SqliteCommand(query, connection))
                    using (var reader = command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            string schoolName = reader["SchoolName"].ToString();
                            string schoolId = reader["SchoolId"].ToString();

                            // ใส่ใน Topbar
                            TxtTopSchoolName.Text = schoolName;
                            TxtTopSchoolId.Text = "รหัสสถานศึกษา: " + schoolId;

                            // ใส่ในหน้าแรก (Home)
                            TxtWelcomeSchoolName.Text = $"โรงเรียน: {schoolName} ({schoolId})";

                            // โหลดโลโก้
                            if (reader["SchoolLogo"] != DBNull.Value)
                            {
                                byte[] imageBytes = (byte[])reader["SchoolLogo"];
                                if (imageBytes.Length > 0)
                                {
                                    using (var ms = new MemoryStream(imageBytes))
                                    {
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
                    }
                }
            }
            catch { /* ถ้าดึงไม่สำเร็จก็ไม่ต้องทำอะไร ปล่อยข้ามไป */ }
        }

        // ==========================================
        // ดึงวิชาของครู
        // ==========================================
        private void LoadSubjects()
        {
            try
            {
                List<TeacherSubjectModel> subjects = new List<TeacherSubjectModel>();
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string query = "SELECT SubjectCode, SubjectName, ClassLevel, TotalQuestions FROM ExamSubjects";
                    using (var command = new SqliteCommand(query, connection))
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            subjects.Add(new TeacherSubjectModel
                            {
                                SubjectCode = reader["SubjectCode"].ToString(),
                                SubjectName = reader["SubjectName"].ToString(),
                                ClassLevel = reader["ClassLevel"].ToString(),
                                TotalQuestions = Convert.ToInt32(reader["TotalQuestions"])
                            });
                        }
                    }
                }
                DgTeacherSubjects.ItemsSource = subjects;
            }
            catch (Exception ex)
            {
                MessageBox.Show("ไม่สามารถโหลดรายวิชาได้: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ==========================================
        // เมนู: สลับหน้าจอ
        // ==========================================
        private void BtnMenuHome_Click(object sender, RoutedEventArgs e)
        {
            TxtTopBarTitle.Text = "หน้าแรก (Dashboard)";
            ViewHome.Visibility = Visibility.Visible;
            ViewSubjects.Visibility = Visibility.Collapsed;
        }

        private void BtnMenuSubjects_Click(object sender, RoutedEventArgs e)
        {
            TxtTopBarTitle.Text = "รายวิชาของฉัน";
            ViewHome.Visibility = Visibility.Collapsed;
            ViewSubjects.Visibility = Visibility.Visible;
        }

        private void BtnCreateAnswerSheet_Click(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            if (btn != null && btn.DataContext is TeacherSubjectModel selectedSubject)
            {
                // ดึงชื่อโรงเรียนจากที่โชว์บนหน้าจอ
                string schoolName = TxtTopSchoolName.Text;

                // 🌟 ดึงชื่อครูผู้สอน
                // หากตอนล็อกอินคุณแสดงชื่อครูไว้บนหน้าจอ (TextBlock) ให้ดึงจากชื่อ TextBlock นั้นได้เลย เช่น:
                // string teacherName = TxtTeacherName.Text; 

                // แต่ถ้าคุณเก็บชื่อครูไว้ในตัวแปร _teacherName ตอนล็อกอิน ให้ใช้แบบนี้แทนครับ:
                string teacherName = string.IsNullOrWhiteSpace(_teacherName) ? "ครูสมชาย ทดสอบ" : _teacherName;

                // 🌟 ส่ง teacherName เข้าไปเป็นพารามิเตอร์ตัวที่ 4 
                AnswerSheetGeneratorWindow generator = new AnswerSheetGeneratorWindow(_dbPath, selectedSubject, schoolName, teacherName);

                generator.Owner = this;
                generator.ShowDialog();
            }
        }

        private void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            MainWindow main = new MainWindow();
            main.Show();
            this.Close();
        }
        private void BtnGradeExam_Click(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            if (btn != null && btn.DataContext is TeacherSubjectModel selectedSubject)
            {
                // 🌟 1. ดึงชื่อโรงเรียนจากที่โชว์บนหน้าจอ
                string schoolName = TxtTopSchoolName.Text;

                // 🌟 2. ดึงชื่อครูผู้สอน
                string teacherName = string.IsNullOrWhiteSpace(_teacherName) ? "ไม่ระบุ" : _teacherName;

                // 🌟 3. ส่งข้อมูลทั้งหมด (รวมถึง ImgTopSchoolLogo.Source) เข้าไปตอนเปิดหน้าต่าง
                TeacherGradingWindow gradingWindow = new TeacherGradingWindow(
                    _dbPath,
                    selectedSubject,
                    schoolName,
                    ImgTopSchoolLogo.Source,
                    teacherName
                );

                gradingWindow.Owner = this;
                gradingWindow.ShowDialog();
            }
        }
        private void BtnCreateQuestionPaper_Click(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            if (btn != null && btn.DataContext is TeacherSubjectModel selectedSubject)
            {
                string schoolName = TxtTopSchoolName.Text;

                // ดึงชื่อครู (เหมือนตอนทำหน้ากระดาษคำตอบเลยครับ)
                string teacherName = string.IsNullOrWhiteSpace(_teacherName) ? "ครูสมชาย ทดสอบ" : _teacherName;

                // 🌟 เพิ่ม teacherName เข้าไปเป็นพารามิเตอร์ตัวสุดท้าย
                QuestionPaperGeneratorWindow generator = new QuestionPaperGeneratorWindow(_dbPath, selectedSubject, schoolName, ImgTopSchoolLogo.Source, teacherName);

                generator.Owner = this;
                generator.ShowDialog();
            }
        }
        private void BtnManageQuestions_Click(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            if (btn != null && btn.DataContext is TeacherSubjectModel selectedSubject)
            {
                QuestionManagerWindow manager = new QuestionManagerWindow(_dbPath, selectedSubject);
                manager.Owner = this;
                manager.ShowDialog();
            }
        }
    }
}