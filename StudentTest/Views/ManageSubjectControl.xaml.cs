using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using System.IO;  

namespace StudentTest.Views
{
    // โมเดลสำหรับตารางด้านล่าง (อันเดิม)
    public class ExamSubjectModel
    {
        public string SubjectCode { get; set; }
        public string SubjectName { get; set; }
        public string ClassLevel { get; set; }
        public string TeacherName { get; set; }
        public int TotalQuestions { get; set; }
    }

    // 🌟 เพิ่มโมเดลใหม่ 2 ตัว สำหรับเก็บข้อมูลไว้ใน Dropdown
    public class MasterSubjectItem
    {
        public string SubjectCode { get; set; }
        public string SubjectName { get; set; }
        public string ClassLevel { get; set; }
        // สร้างข้อความสวยๆ ไว้โชว์ใน Dropdown เช่น "ว31101 - วิทยาศาสตร์ (ม.4)"
        public string DisplayText { get { return $"{SubjectCode} - {SubjectName} ({ClassLevel})"; } }
    }

    public class MasterTeacherItem
    {
        public string TeacherCode { get; set; }
        public string TeacherName { get; set; }
    }


    public partial class ManageSubjectControl : UserControl
    {
        private string _dbPath;
        private int _currentProjectId;

        public ManageSubjectControl(string dbPath, int projectId, string projectName)
        {
            InitializeComponent();
            _dbPath = dbPath;
            _currentProjectId = projectId;

            TxtHeader.Text = $"📚 จัดการรายวิชา - โครงการ: {projectName}";

            // 🌟 สั่งโหลดข้อมูลพื้นฐานเข้า Dropdown ทันทีที่เปิดหน้า
            LoadMasterDataForComboBox();

            LoadSubjects();
        }

        // ==========================================
        // ดึงข้อมูลวิชาและครูจากฐานข้อมูลมาใส่ ComboBox
        // ==========================================
        private void LoadMasterDataForComboBox()
        {
            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();

                    // 1. โหลดข้อมูลรายวิชา
                    List<MasterSubjectItem> subjects = new List<MasterSubjectItem>();
                    using (var cmd = new SqliteCommand("SELECT SubjectCode, SubjectName, Level FROM Subjects", connection))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            subjects.Add(new MasterSubjectItem
                            {
                                SubjectCode = reader["SubjectCode"].ToString(),
                                SubjectName = reader["SubjectName"].ToString(),
                                ClassLevel = reader["Level"].ToString()
                            });
                        }
                    }
                    CmbMasterSubject.ItemsSource = subjects;
                    CmbMasterSubject.DisplayMemberPath = "DisplayText"; // บอกให้โชว์ข้อความที่รวมกันแล้ว

                    // 2. โหลดข้อมูลครูผู้สอน
                    List<MasterTeacherItem> teachers = new List<MasterTeacherItem>();
                    using (var cmd = new SqliteCommand("SELECT TeacherCode, FirstName || ' ' || LastName AS TeacherName FROM Teachers", connection))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            teachers.Add(new MasterTeacherItem
                            {
                                TeacherCode = reader["TeacherCode"].ToString(),
                                TeacherName = reader["TeacherName"].ToString()
                            });
                        }
                    }
                    CmbMasterTeacher.ItemsSource = teachers;
                    CmbMasterTeacher.DisplayMemberPath = "TeacherName"; // โชว์ชื่อ-นามสกุล
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"ไม่สามารถโหลดข้อมูลพื้นฐานได้: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ==========================================
        // ฟังก์ชันดึงข้อมูลวิชาเฉพาะของโครงการนี้มาแสดงในตาราง (เหมือนเดิม)
        // ==========================================
        private void LoadSubjects()
        {
            try
            {
                List<ExamSubjectModel> subjectList = new List<ExamSubjectModel>();
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string query = "SELECT * FROM ExamSubjects WHERE ProjectId = @projectId ORDER BY SubjectId DESC";
                    using (var command = new SqliteCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@projectId", _currentProjectId);
                        using (var reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                subjectList.Add(new ExamSubjectModel
                                {
                                    SubjectCode = reader["SubjectCode"].ToString(),
                                    SubjectName = reader["SubjectName"].ToString(),
                                    ClassLevel = reader["ClassLevel"].ToString(),
                                    TeacherName = reader["TeacherName"].ToString(),
                                    TotalQuestions = Convert.ToInt32(reader["TotalQuestions"])
                                });
                            }
                        }
                    }
                }
                DgSubjects.ItemsSource = subjectList;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"ไม่สามารถโหลดข้อมูลรายวิชาได้: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnBack_Click(object sender, RoutedEventArgs e)
        {
            var parentWindow = Window.GetWindow(this) as SchoolAdminDashboardWindow;
            if (parentWindow != null)
            {
                parentWindow.MainContentArea.Content = new ManageExamProjectControl(_dbPath);
            }
        }

        // ==========================================
        // 🌟 ปรับปรุงปุ่มเซฟ ให้ดึงค่าจาก Dropdown แทน TextBox
        // ==========================================
        private void BtnSaveSubject_Click(object sender, RoutedEventArgs e)
        {
            // เช็คว่าเลือก Dropdown หรือยัง
            if (CmbMasterSubject.SelectedItem == null || CmbMasterTeacher.SelectedItem == null)
            {
                MessageBox.Show("กรุณาเลือกรายวิชาและครูผู้สอนจากตัวเลือกให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!int.TryParse(TxtTotalQuestions.Text, out int totalQuestions) || totalQuestions <= 0)
            {
                MessageBox.Show("จำนวนข้อสอบต้องเป็นตัวเลขที่มากกว่า 0 เท่านั้น", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // แกะเอาข้อมูลออกมาจากออบเจ็กต์ที่ผู้ใช้เลือกใน Dropdown
            var selectedSubject = (MasterSubjectItem)CmbMasterSubject.SelectedItem;
            var selectedTeacher = (MasterTeacherItem)CmbMasterTeacher.SelectedItem;

            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string insertQuery = @"
                        INSERT INTO ExamSubjects (ProjectId, SubjectCode, SubjectName, ClassLevel, TeacherName, TotalQuestions) 
                        VALUES (@projectId, @code, @name, @class, @teacher, @total)";

                    using (var command = new SqliteCommand(insertQuery, connection))
                    {
                        command.Parameters.AddWithValue("@projectId", _currentProjectId);

                        // 🌟 ดึงค่า รหัส, ชื่อ, ระดับชั้น มาจากวิชาที่เลือกอัตโนมัติ!
                        command.Parameters.AddWithValue("@code", selectedSubject.SubjectCode);
                        command.Parameters.AddWithValue("@name", selectedSubject.SubjectName);
                        command.Parameters.AddWithValue("@class", selectedSubject.ClassLevel);

                        // 🌟 ดึงชื่อครูมาจากคนที่เลือก
                        command.Parameters.AddWithValue("@teacher", selectedTeacher.TeacherName);

                        command.Parameters.AddWithValue("@total", totalQuestions);

                        command.ExecuteNonQuery();
                    }
                }

                MessageBox.Show("เพิ่มรายวิชาสำเร็จ!", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);

                // รีเซ็ต Dropdown
                CmbMasterSubject.SelectedIndex = -1;
                CmbMasterTeacher.SelectedIndex = -1;

                LoadSubjects();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"เกิดข้อผิดพลาดในการบันทึก: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        // ==========================================
        // ฟังก์ชันสำหรับปุ่ม Export ข้อมูลให้ครู (ตัดแบ่งฐานข้อมูล)
        // ==========================================
        private void BtnExportToTeacher_Click(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            if (btn != null && btn.DataContext is ExamSubjectModel selectedSubject)
            {
                // 1. เปิดหน้าต่างให้ฝ่ายวิชาการเลือกที่เซฟไฟล์
                Microsoft.Win32.SaveFileDialog saveFileDialog = new Microsoft.Win32.SaveFileDialog();
                saveFileDialog.Filter = "StudentTest Database (*.STDB)|*.STDB";
                saveFileDialog.FileName = $"{selectedSubject.SubjectCode}_{selectedSubject.TeacherName}.STDB";
                saveFileDialog.Title = "ส่งออกไฟล์ฐานข้อมูลให้ครูผู้สอน";

                if (saveFileDialog.ShowDialog() == true)
                {
                    try
                    {
                        string exportPath = saveFileDialog.FileName;

                        // 2. ก๊อปปี้ไฟล์ฐานข้อมูลหลักทั้งก้อน ไปยังปลายทาง
                        System.IO.File.Copy(_dbPath, exportPath, true);

                        // 3. มุดเข้าไปในไฟล์ใหม่ เพื่อเคลียร์ข้อมูลที่ไม่เกี่ยวข้องทิ้ง!
                        using (var connection = new SqliteConnection($"Data Source={exportPath}"))
                        {
                            connection.Open();

                            // ลบวิชาอื่นๆ ทิ้ง (เก็บไว้วิชาเดียว)
                            using (var cmd = new SqliteCommand("DELETE FROM ExamSubjects WHERE SubjectCode != @code", connection))
                            {
                                cmd.Parameters.AddWithValue("@code", selectedSubject.SubjectCode);
                                cmd.ExecuteNonQuery();
                            }

                            // ลบโครงการสอบอื่นๆ ทิ้ง (เก็บไว้แค่โครงการปัจจุบัน)
                            using (var cmd = new SqliteCommand("DELETE FROM ExamProjects WHERE ProjectId != @projectId", connection))
                            {
                                cmd.Parameters.AddWithValue("@projectId", _currentProjectId);
                                cmd.ExecuteNonQuery();
                            }

                            // ลบนักเรียนระดับชั้นอื่นทิ้ง (ให้เหลือแค่ชั้นที่ต้องสอบวิชานี้)
                            using (var cmd = new SqliteCommand("DELETE FROM Students WHERE Level != @level", connection))
                            {
                                cmd.Parameters.AddWithValue("@level", selectedSubject.ClassLevel);
                                cmd.ExecuteNonQuery();
                            }

                            // จัดระเบียบและบีบอัดไฟล์ฐานข้อมูลให้มีขนาดเล็กลง
                            using (var cmd = new SqliteCommand("VACUUM;", connection))
                            {
                                cmd.ExecuteNonQuery();
                            }
                        }

                        MessageBox.Show($"ส่งออกข้อมูลสำเร็จ!\n\nไฟล์ถูกบันทึกไว้ที่: {exportPath}\nสามารถนำไฟล์นี้ส่งให้ครูผู้สอนได้เลยครับ",
                                        "Export Success", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("เกิดข้อผิดพลาดในการ Export: " + ex.Message,
                                        "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }
    }
}