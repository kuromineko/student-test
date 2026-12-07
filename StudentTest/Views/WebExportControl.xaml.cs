using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using StudentTest.Services;

namespace StudentTest.Views
{
    public class WebExportProjectItem
    {
        public int ProjectId { get; set; }
        public string ProjectName { get; set; } = string.Empty;
        public string AcademicYear { get; set; } = string.Empty;
        public string Semester { get; set; } = string.Empty;
        public string TermDisplay => $"{Semester}/{AcademicYear}";
        public int SubjectCount { get; set; }
        public int ResultCount { get; set; }
    }

    public partial class WebExportControl : UserControl
    {
        private readonly string _dbPath;
        private string _schoolId = string.Empty;

        public WebExportControl(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;

            SchoolDatabaseService.EnsureSchema(_dbPath);
            LoadExportSummary();
        }

        private void LoadExportSummary()
        {
            try
            {
                var projects = new List<WebExportProjectItem>();
                int studentCount = 0;
                int totalResults = 0;

                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();

                    using (var schoolCmd = new SqliteCommand("SELECT SchoolId FROM MasterSchoolInfo LIMIT 1", connection))
                    {
                        _schoolId = schoolCmd.ExecuteScalar()?.ToString() ?? string.Empty;
                    }

                    using (var stuCmd = new SqliteCommand("SELECT COUNT(*) FROM Students", connection))
                    {
                        studentCount = Convert.ToInt32(stuCmd.ExecuteScalar() ?? 0);
                    }

                    string query = @"
                        SELECT ep.ProjectId,
                               ep.ProjectName,
                               ep.AcademicYear,
                               ep.Semester,
                               (SELECT COUNT(*) FROM ExamSubjects es WHERE es.ProjectId = ep.ProjectId) AS SubjCount,
                               (SELECT COUNT(*) FROM ExamResults er WHERE er.ProjectId = ep.ProjectId) AS ResCount
                        FROM ExamProjects ep
                        ORDER BY ep.ProjectId DESC";

                    using var cmd = new SqliteCommand(query, connection);
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {
                        int resCount = Convert.ToInt32(reader["ResCount"]);
                        totalResults += resCount;
                        projects.Add(new WebExportProjectItem
                        {
                            ProjectId = Convert.ToInt32(reader["ProjectId"]),
                            ProjectName = reader["ProjectName"]?.ToString() ?? string.Empty,
                            AcademicYear = reader["AcademicYear"]?.ToString() ?? string.Empty,
                            Semester = reader["Semester"]?.ToString() ?? string.Empty,
                            SubjectCount = Convert.ToInt32(reader["SubjCount"]),
                            ResultCount = resCount
                        });
                    }
                }

                DgWebProjects.ItemsSource = projects;
                TxtBaseSummary.Text = $"ข้อมูลสถานศึกษา โลโก้ และรายชื่อนักเรียนทั้งหมด {studentCount:N0} คน (ยังไม่รวมผลสอบ) เหมาะสำหรับอัปโหลดตอนติดตั้งเว็บครั้งแรกหรืออัปเดตรายชื่อนักเรียน";
                TxtAllProjectsSummary.Text = $"รวมทุกโครงการสอบ ({projects.Count:N0} โครงการ | ผลคะแนน {totalResults:N0} รายการ) และนักเรียน {studentCount:N0} คน ไว้ในไฟล์เดียว";
            }
            catch (Exception ex)
            {
                MessageBox.Show("ไม่สามารถโหลดสรุปข้อมูลสำหรับเว็บได้: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            LoadExportSummary();
        }

        private void BtnExportBaseWebDb_Click(object sender, RoutedEventArgs e)
        {
            string schoolTag = string.IsNullOrWhiteSpace(_schoolId) ? "SCHOOL" : _schoolId;
            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                Title = "บันทึกฐานข้อมูลตั้งต้นสำหรับเว็บ (.STDB)",
                Filter = "StudentTest Web Database (*.STDB)|*.STDB",
                FileName = SchoolDatabaseService.SanitizeFileName($"WEB_BASE_{schoolTag}") + ".STDB"
            };

            if (saveFileDialog.ShowDialog() != true) return;

            try
            {
                var summary = SchoolDatabaseService.ExportWebResultDatabase(
                    _dbPath,
                    saveFileDialog.FileName,
                    projectId: null,
                    includeProjects: false);

                MessageBox.Show(
                    "ส่งออกฐานข้อมูลตั้งต้นสำหรับเว็บเรียบร้อยแล้ว!\n\n" +
                    $"- ข้อมูลสถานศึกษาและโลโก้: พร้อมใช้งาน\n" +
                    $"- รายชื่อนักเรียน: {summary.StudentsExported:N0} คน (เข้ารหัส SHA-256 บัตร ปชช. แล้ว)\n\n" +
                    "ไฟล์นี้ไม่มีบัญชีผู้ดูแล ไม่มีข้อมูลครู ไม่มีข้อสอบ และไม่มีเฉลย สามารถนำไปอัปโหลดที่หน้าติดตั้งหรือหน้า Admin ของเว็บได้ทันที\n\n" +
                    $"ตำแหน่งไฟล์: {saveFileDialog.FileName}",
                    "ส่งออก DB ตั้งต้นสำหรับเว็บสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการส่งออก: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnExportAllProjectsWebDb_Click(object sender, RoutedEventArgs e)
        {
            string schoolTag = string.IsNullOrWhiteSpace(_schoolId) ? "SCHOOL" : _schoolId;
            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                Title = "บันทึกฐานข้อมูลรวมทุกการสอบสำหรับเว็บ (.STDB)",
                Filter = "StudentTest Web Database (*.STDB)|*.STDB",
                FileName = SchoolDatabaseService.SanitizeFileName($"WEB_ALL_EXAMS_{schoolTag}") + ".STDB"
            };

            if (saveFileDialog.ShowDialog() != true) return;

            try
            {
                var summary = SchoolDatabaseService.ExportWebResultDatabase(
                    _dbPath,
                    saveFileDialog.FileName,
                    projectId: null,
                    includeProjects: true);

                MessageBox.Show(
                    "ส่งออกฐานข้อมูลรวมทุกโครงการสอบสำหรับเว็บเรียบร้อยแล้ว!\n\n" +
                    $"- โครงการสอบ: {summary.ProjectsExported:N0} โครงการ\n" +
                    $"- รายวิชา: {summary.SubjectsExported:N0} วิชา\n" +
                    $"- นักเรียน: {summary.StudentsExported:N0} คน (เข้ารหัส SHA-256 บัตร ปชช. แล้ว)\n" +
                    $"- ผลคะแนนสอบ: {summary.ResultsExported:N0} รายการ\n\n" +
                    "ไฟล์นี้ปลอดข้อมูลลับ 100% สามารถนำไปอัปโหลดที่หน้า Admin ของเว็บได้ทันที\n\n" +
                    $"ตำแหน่งไฟล์: {saveFileDialog.FileName}",
                    "ส่งออก DB รวมทุกการสอบสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการส่งออก: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnExportSingleProjectWebDb_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.DataContext is not WebExportProjectItem selectedProject)
            {
                return;
            }

            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                Title = $"บันทึกไฟล์ผลสอบสำหรับเว็บ - {selectedProject.ProjectName}",
                Filter = "StudentTest Web Database (*.STDB)|*.STDB",
                FileName = SchoolDatabaseService.SanitizeFileName($"WEB_{selectedProject.ProjectName}_{selectedProject.Semester}_{selectedProject.AcademicYear}") + ".STDB"
            };

            if (saveFileDialog.ShowDialog() != true) return;

            try
            {
                var summary = SchoolDatabaseService.ExportWebResultDatabase(
                    _dbPath,
                    saveFileDialog.FileName,
                    projectId: selectedProject.ProjectId,
                    includeProjects: true);

                MessageBox.Show(
                    "ส่งออกไฟล์ DB การสอบสำหรับเว็บเรียบร้อยแล้ว!\n\n" +
                    $"โครงการ: {selectedProject.ProjectName} ({selectedProject.TermDisplay})\n" +
                    $"- รายวิชา: {summary.SubjectsExported:N0} วิชา\n" +
                    $"- นักเรียน: {summary.StudentsExported:N0} คน (เข้ารหัส SHA-256 บัตร ปชช. แล้ว)\n" +
                    $"- ผลคะแนนสอบ: {summary.ResultsExported:N0} รายการ\n\n" +
                    "นำไปอัปโหลดที่หน้า Admin ของเว็บเพื่อประกาศผลสอบได้เลย\n\n" +
                    $"ตำแหน่งไฟล์: {saveFileDialog.FileName}",
                    "ส่งออก DB การสอบสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการส่งออก: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}

