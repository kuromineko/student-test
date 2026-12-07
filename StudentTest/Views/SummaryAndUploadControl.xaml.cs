using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace StudentTest.Views
{
    // โมเดลสำหรับโครงการสอบ
    public class SummaryProjectItem
    {
        public int ProjectId { get; set; }
        public string ProjectName { get; set; }
        public string DisplayText { get { return $"{ProjectName}"; } }
    }

    // โมเดลสำหรับสถานะรายวิชา
    public class SubjectStatusModel
    {
        public string SubjectCode { get; set; }
        public string SubjectName { get; set; }
        public string ClassLevel { get; set; }
        public string TeacherName { get; set; }
        public string Status { get; set; } // เช่น "รอผลสอบ" หรือ "ส่งผลแล้ว (50 คน)"
    }

    public partial class SummaryAndUploadControl : UserControl
    {
        private string _dbPath;

        public SummaryAndUploadControl(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;

            // ตรวจสอบและสร้างตารางเก็บผลสอบ (ถ้ายังไม่มี)
            InitializeResultTable();

            // โหลดโครงการสอบมาใส่ Dropdown
            LoadProjects();
        }

        private void InitializeResultTable()
        {
            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                // สร้างตาราง ExamResults ไว้เก็บคะแนนเด็ก
                string createTableQuery = @"
                    CREATE TABLE IF NOT EXISTS ExamResults (
                        ResultId INTEGER PRIMARY KEY AUTOINCREMENT,
                        ProjectId INTEGER NOT NULL,
                        SubjectCode TEXT NOT NULL,
                        StudentId TEXT NOT NULL,
                        Score REAL NOT NULL,
                        ImportedDate DATETIME DEFAULT CURRENT_TIMESTAMP
                    )";
                using (var command = new SqliteCommand(createTableQuery, connection))
                {
                    command.ExecuteNonQuery();
                }
            }
        }

        private void LoadProjects()
        {
            try
            {
                List<SummaryProjectItem> projects = new List<SummaryProjectItem>();
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string query = "SELECT ProjectId, ProjectName FROM ExamProjects ORDER BY ProjectId DESC";
                    using (var cmd = new SqliteCommand(query, connection))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            projects.Add(new SummaryProjectItem
                            {
                                ProjectId = Convert.ToInt32(reader["ProjectId"]),
                                ProjectName = reader["ProjectName"].ToString()
                            });
                        }
                    }
                }
                CmbProjects.ItemsSource = projects;
                CmbProjects.DisplayMemberPath = "DisplayText";

                if (projects.Count > 0)
                    CmbProjects.SelectedIndex = 0; // เลือกอันแรกอัตโนมัติ
            }
            catch (Exception ex)
            {
                MessageBox.Show("โหลดโครงการไม่สำเร็จ: " + ex.Message);
            }
        }

        private void CmbProjects_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbProjects.SelectedItem is SummaryProjectItem selectedProject)
            {
                LoadSubjectStatus(selectedProject.ProjectId);
            }
        }

        private void LoadSubjectStatus(int projectId)
        {
            try
            {
                List<SubjectStatusModel> statusList = new List<SubjectStatusModel>();
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    // ดึงวิชาในโครงการนี้มาแสดง
                    string query = "SELECT SubjectCode, SubjectName, ClassLevel, TeacherName FROM ExamSubjects WHERE ProjectId = @projectId";
                    using (var cmd = new SqliteCommand(query, connection))
                    {
                        cmd.Parameters.AddWithValue("@projectId", projectId);
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                string subjCode = reader["SubjectCode"].ToString();

                                // TODO: เช็คจากตาราง ExamResults ว่ามีการนำเข้าคะแนนวิชานี้หรือยัง
                                // ตอนนี้จำลองให้ขึ้น "รอผลสอบ" ไปก่อน
                                string currentStatus = "⏳ รอผลสอบ";

                                statusList.Add(new SubjectStatusModel
                                {
                                    SubjectCode = subjCode,
                                    SubjectName = reader["SubjectName"].ToString(),
                                    ClassLevel = reader["ClassLevel"].ToString(),
                                    TeacherName = reader["TeacherName"].ToString(),
                                    Status = currentStatus
                                });
                            }
                        }
                    }
                }
                DgSubjectStatus.ItemsSource = statusList;
            }
            catch (Exception ex)
            {
                MessageBox.Show("โหลดข้อมูลไม่สำเร็จ: " + ex.Message);
            }
        }

        private void BtnImportTeacherResult_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("เดี๋ยวเราจะเขียนระบบดึงไฟล์ผลสอบจากครู (ไฟล์ .STDB ที่ครูตรวจเสร็จแล้ว) เข้ามารวมกันที่นี่ครับ!", "Comming Soon");
        }

        private void BtnExportExcel_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("เดี๋ยวเราจะดึงผลสอบทั้งหมดของโครงการนี้ ออกเป็นไฟล์ Excel ให้ฝ่ายวิชาการครับ!", "Comming Soon");
        }
    }
}