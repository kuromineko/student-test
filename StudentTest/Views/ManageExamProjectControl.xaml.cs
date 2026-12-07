using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using StudentTest.Services;

namespace StudentTest.Views
{
    public class ExamProjectModel
    {
        public int ProjectId { get; set; }
        public string ProjectName { get; set; } = string.Empty;
        public string AcademicYear { get; set; } = string.Empty;
        public string Semester { get; set; } = string.Empty;
        public string IsActive { get; set; } = string.Empty;
    }

    public partial class ManageExamProjectControl : UserControl
    {
        private readonly string _dbPath;

        public ManageExamProjectControl(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;

            SchoolDatabaseService.EnsureSchema(_dbPath);
            LoadProjects();
        }

        private void LoadProjects()
        {
            try
            {
                List<ExamProjectModel> projectList = new List<ExamProjectModel>();

                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string query = "SELECT * FROM ExamProjects ORDER BY ProjectId DESC";

                    using (var command = new SqliteCommand(query, connection))
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            projectList.Add(new ExamProjectModel
                            {
                                ProjectId = Convert.ToInt32(reader["ProjectId"]),
                                ProjectName = reader["ProjectName"]?.ToString() ?? string.Empty,
                                AcademicYear = reader["AcademicYear"]?.ToString() ?? string.Empty,
                                Semester = reader["Semester"]?.ToString() ?? string.Empty,
                                IsActive = Convert.ToInt32(reader["IsActive"]) == 1 ? "เปิดใช้งาน" : "ปิดชั่วคราว"
                            });
                        }
                    }
                }

                DgProjects.ItemsSource = projectList;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"ไม่สามารถโหลดข้อมูลโครงการสอบได้: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnSaveProject_Click(object sender, RoutedEventArgs e)
        {
            string projectName = TxtProjectName.Text.Trim();
            string academicYear = TxtAcademicYear.Text.Trim();
            string semester = CmbSemester.Text.Trim();

            if (string.IsNullOrWhiteSpace(projectName) || string.IsNullOrWhiteSpace(academicYear))
            {
                MessageBox.Show("กรุณากรอกชื่อโครงการและปีการศึกษาให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (academicYear.Length != 4 || !academicYear.All(char.IsDigit))
            {
                MessageBox.Show("กรุณากรอกปีการศึกษาเป็นตัวเลข 4 หลัก (เช่น 2569)", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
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
                        command.Parameters.AddWithValue("@name", projectName);
                        command.Parameters.AddWithValue("@year", academicYear);
                        command.Parameters.AddWithValue("@semester", semester);
                        command.ExecuteNonQuery();
                    }
                }

                MessageBox.Show("บันทึกโครงการสอบสำเร็จ!", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
                TxtProjectName.Clear();
                LoadProjects();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"เกิดข้อผิดพลาด: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void DgProjects_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (DgProjects.SelectedItem is ExamProjectModel selectedProject)
            {
                var parentWindow = Window.GetWindow(this) as SchoolAdminDashboardWindow;
                if (parentWindow != null)
                {
                    parentWindow.MainContentArea.Content = new ManageSubjectControl(_dbPath, selectedProject.ProjectId, selectedProject.ProjectName);
                }
            }
        }
    }
}