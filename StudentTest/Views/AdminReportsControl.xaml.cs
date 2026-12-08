using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using StudentTest.Services;

namespace StudentTest.Views
{
    public partial class AdminReportsControl : UserControl
    {
        private readonly string _dbPath;

        public AdminReportsControl(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;
            SchoolDatabaseService.EnsureSchema(_dbPath);

            LoadSigners();
            LoadLookups();
        }

        private void LoadSigners()
        {
            var school = AcademicHelper.GetSchoolHeaderInfo(_dbPath);
            TxtSignerName.Text = school.SignerName;
            TxtSignerTitle.Text = school.SignerTitle;
            TxtDirectorName.Text = school.DirectorName;
            TxtDirectorTitle.Text = school.DirectorTitle;
        }

        private void LoadLookups()
        {
            var projs = new List<SummaryProjectItem>();
            CmbScheduleLevel.Items.Clear();
            CmbStuLevel.Items.Clear();
            CmbScheduleLevel.Items.Add("ทุกระดับชั้น");
            CmbStuLevel.Items.Add("ทุกระดับชั้น");

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();

                using (var cmd = new SqliteCommand("SELECT ProjectId, ProjectName, AcademicYear, Semester FROM ExamProjects ORDER BY ProjectId DESC", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        projs.Add(new SummaryProjectItem
                        {
                            ProjectId = Convert.ToInt32(r["ProjectId"]),
                            ProjectName = r["ProjectName"]?.ToString() ?? "",
                            AcademicYear = r["AcademicYear"]?.ToString() ?? "",
                            Semester = r["Semester"]?.ToString() ?? ""
                        });
                    }
                }

                using (var cmd = new SqliteCommand("SELECT DISTINCT Level FROM Students WHERE Level != '' ORDER BY Level", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        string lv = r[0]?.ToString() ?? string.Empty;
                        CmbScheduleLevel.Items.Add(lv);
                        CmbStuLevel.Items.Add(lv);
                    }
                }
            }
            catch { }

            CmbProjectSummary.ItemsSource = projs;
            CmbProjectSummary.DisplayMemberPath = "DisplayText";
            CmbScheduleProject.ItemsSource = projs;
            CmbScheduleProject.DisplayMemberPath = "DisplayText";
            if (projs.Count > 0)
            {
                CmbProjectSummary.SelectedIndex = 0;
                CmbScheduleProject.SelectedIndex = 0;
                TxtDoorExamTitle.Text = projs[0].DisplayText;
            }
            CmbScheduleLevel.SelectedIndex = 0;
            CmbStuLevel.SelectedIndex = 0;
        }

        private void BtnSaveSigners_Click(object sender, RoutedEventArgs e)
        {
            AcademicHelper.SetSetting(_dbPath, "SignerName", TxtSignerName.Text.Trim());
            AcademicHelper.SetSetting(_dbPath, "SignerTitle", string.IsNullOrWhiteSpace(TxtSignerTitle.Text) ? "หัวหน้ากลุ่มบริหารงานวิชาการ" : TxtSignerTitle.Text.Trim());
            AcademicHelper.SetSetting(_dbPath, "DirectorName", TxtDirectorName.Text.Trim());
            AcademicHelper.SetSetting(_dbPath, "DirectorTitle", string.IsNullOrWhiteSpace(TxtDirectorTitle.Text) ? "ผู้อำนวยการสถานศึกษา" : TxtDirectorTitle.Text.Trim());
            MessageBox.Show("บันทึกชื่อผู้ลงนามเรียบร้อยแล้ว จะแสดงในเอกสารราชการ A4 ทุกฉบับอัตโนมัติ", "บันทึกสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnPrintProjectSummary_Click(object sender, RoutedEventArgs e)
        {
            if (CmbProjectSummary.SelectedItem is not SummaryProjectItem proj)
            {
                MessageBox.Show("ยังไม่มีโครงการสอบในระบบ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var doc = AcademicPrintService.BuildProjectOverviewDocument(_dbPath, proj.ProjectId);
            new PrintPreviewWindow(doc, $"สรุปภาพรวม {proj.DisplayText}") { Owner = Window.GetWindow(this) }.ShowDialog();
        }

        private void BtnPrintExamSchedule_Click(object sender, RoutedEventArgs e)
        {
            int pid = (CmbScheduleProject.SelectedItem as SummaryProjectItem)?.ProjectId ?? 0;
            string lvl = CmbScheduleLevel.SelectedIndex <= 0 ? string.Empty : (CmbScheduleLevel.SelectedItem?.ToString() ?? string.Empty);
            var doc = AcademicPrintService.BuildExamScheduleDocument(_dbPath, pid, lvl);
            new PrintPreviewWindow(doc, "ประกาศตารางกำหนดการสอบ (A4)") { Owner = Window.GetWindow(this) }.ShowDialog();
        }

        private void BtnPrintStudentRoster_Click(object sender, RoutedEventArgs e)
        {
            string lvl = CmbStuLevel.SelectedIndex <= 0 ? string.Empty : (CmbStuLevel.SelectedItem?.ToString() ?? string.Empty);
            string rm = TxtStuRoom.Text.Trim();
            string fmt = (CmbStuFormat.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "examsign";
            bool landscape = fmt == "attend15" || fmt == "score10";
            var doc = AcademicPrintService.BuildStudentRosterDocument(_dbPath, fmt, lvl, rm);
            new PrintPreviewWindow(doc, "บัญชีรายชื่อนักเรียน (A4)", landscape) { Owner = Window.GetWindow(this) }.ShowDialog();
        }

        private void BtnPrintTeacherRoster_Click(object sender, RoutedEventArgs e)
        {
            bool handover = ((CmbTeacherFormat.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "handover") == "handover";
            var doc = AcademicPrintService.BuildTeacherRosterDocument(_dbPath, handover);
            new PrintPreviewWindow(doc, handover ? "ใบรับ-ส่งซองข้อสอบ (A4)" : "บัญชีรายชื่อครูผู้สอน (A4)") { Owner = Window.GetWindow(this) }.ShowDialog();
        }

        private void BtnPrintDoorSign_Click(object sender, RoutedEventArgs e)
        {
            var doc = AcademicPrintService.BuildExamDoorSignDocument(_dbPath, TxtDoorExamTitle.Text.Trim(), TxtDoorRoom.Text.Trim(), TxtDoorClass.Text.Trim(), TxtDoorSeats.Text.Trim());
            new PrintPreviewWindow(doc, $"ป้ายหน้าห้องสอบ {TxtDoorRoom.Text.Trim()}") { Owner = Window.GetWindow(this) }.ShowDialog();
        }
    }
}

