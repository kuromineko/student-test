using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;

namespace StudentTest.Views
{
    // 🌟 1. สร้างคลาส Model สำหรับผูกข้อมูลเข้ากับ DataGrid
    public class ExamProjectModel
    {
        public int ProjectId { get; set; }
        public string ProjectName { get; set; }
        public string AcademicYear { get; set; }
        public string Semester { get; set; }
        public string IsActive { get; set; } // แปลงเลข 1/0 เป็นข้อความให้ดูง่ายขึ้น
    }

    public partial class ManageExamProjectControl : UserControl
    {
        private string _dbPath;

        public ManageExamProjectControl(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;

            // 🌟 2. สั่งโหลดข้อมูลมาแสดงบนตารางทันทีที่เปิดหน้านี้
            LoadProjects();
        }

        // 🌟 3. ฟังก์ชันดึงข้อมูลจากฐานข้อมูลมาใส่ DataGrid
        private void LoadProjects()
        {
            try
            {
                // สร้าง List เปล่าๆ มารอรับข้อมูล
                List<ExamProjectModel> projectList = new List<ExamProjectModel>();

                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    // ดึงข้อมูลทั้งหมด โดยให้โครงการใหม่สุด (ProjectId มากสุด) อยู่ด้านบน
                    string query = "SELECT * FROM ExamProjects ORDER BY ProjectId DESC";

                    using (var command = new SqliteCommand(query, connection))
                    {
                        using (var reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                // เอาข้อมูลที่อ่านได้แต่ละบรรทัด มาใส่ใน List
                                projectList.Add(new ExamProjectModel
                                {
                                    ProjectId = Convert.ToInt32(reader["ProjectId"]),
                                    ProjectName = reader["ProjectName"].ToString(),
                                    AcademicYear = reader["AcademicYear"].ToString(),
                                    Semester = reader["Semester"].ToString(),
                                    // แปลงสถานะ: ถ้าเป็น 1 ให้แสดงคำว่า "เปิดใช้งาน"
                                    IsActive = Convert.ToInt32(reader["IsActive"]) == 1 ? "เปิดใช้งาน" : "ปิดชั่วคราว"
                                });
                            }
                        }
                    }
                }

                // โยนข้อมูลทั้ง List เข้าไปแสดงใน DataGrid ที่ชื่อ DgProjects
                DgProjects.ItemsSource = projectList;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"ไม่สามารถโหลดข้อมูลโครงการสอบได้: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnSaveProject_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtProjectName.Text) || string.IsNullOrWhiteSpace(TxtAcademicYear.Text))
            {
                MessageBox.Show("กรุณากรอกชื่อโครงการและปีการศึกษาให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();

                    string insertQuery = @"
                        INSERT INTO ExamProjects (ProjectName, AcademicYear, Semester) 
                        VALUES (@name, @year, @semester)";

                    using (var command = new SqliteCommand(insertQuery, connection))
                    {
                        command.Parameters.AddWithValue("@name", TxtProjectName.Text);
                        command.Parameters.AddWithValue("@year", TxtAcademicYear.Text);
                        command.Parameters.AddWithValue("@semester", CmbSemester.Text);

                        command.ExecuteNonQuery();
                    }
                }

                MessageBox.Show("บันทึกโครงการสอบสำเร็จ!", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);

                // เคลียร์ช่องกรอกหลังจากบันทึกเสร็จ
                TxtProjectName.Clear();

                // 🌟 4. สั่งรีเฟรชตารางให้ข้อมูลใหม่โผล่ขึ้นมาทันที!
                LoadProjects();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"เกิดข้อผิดพลาด: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        // ==========================================
        // ฟังก์ชันเมื่อดับเบิลคลิกที่ตารางโครงการ
        // ==========================================
        private void DgProjects_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (DgProjects.SelectedItem is ExamProjectModel selectedProject)
            {
                int projectId = selectedProject.ProjectId;
                string projectName = selectedProject.ProjectName;

                // 🌟 ดึงหน้าต่างหลัก (Dashboard) มาใช้งาน
                var parentWindow = Window.GetWindow(this) as SchoolAdminDashboardWindow;
                if (parentWindow != null)
                {
                    // 🌟 สั่งเปลี่ยนไส้ใน ให้กลายเป็นหน้า "จัดการรายวิชา" พร้อมโยนรหัสโครงการไปให้
                    parentWindow.MainContentArea.Content = new ManageSubjectControl(_dbPath, projectId, projectName);
                }
            }
        }
    }
}