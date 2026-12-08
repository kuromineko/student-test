using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using StudentTest.Services;

namespace StudentTest.Views
{
    public class GradeApprovalItem
    {
        public int Id { get; set; }
        public string Semester { get; set; } = string.Empty;
        public string AcademicYear { get; set; } = string.Empty;
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string ClassLevel { get; set; } = string.Empty;
        public string TeacherName { get; set; } = string.Empty;
        public int RecordedCount { get; set; }
        public double AvgScore { get; set; }
        public int FailCount { get; set; }
        public int IsPublished { get; set; }

        public string TermDisplay => $"{Semester}/{AcademicYear}";
        public string RecordedDisplay => $"{RecordedCount} คน";
        public string AvgDisplay => RecordedCount > 0 ? $"{AvgScore:0.0}" : "-";
        public string FailDisplay => FailCount.ToString();
        public string StatusDisplay => IsPublished == 1 ? "อนุมัติประกาศแล้ว" : "รอตรวจสอบ";
        public string ToggleText => IsPublished == 1 ? "ยกเลิกประกาศ" : "อนุมัติประกาศ";
    }

    public partial class AdminGradeApprovalControl : UserControl
    {
        private readonly string _dbPath;

        public AdminGradeApprovalControl(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;
            SchoolDatabaseService.EnsureSchema(_dbPath);
            LoadGradeList();
        }

        private void LoadGradeList()
        {
            var list = new List<GradeApprovalItem>();
            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                string sql = @"
                    SELECT gs.Id, gs.Semester, gs.AcademicYear, gs.SubjectCode, gs.SubjectName, gs.ClassLevel, gs.TeacherName, gs.IsPublished,
                           COUNT(gr.Id) AS RecCnt,
                           COALESCE(AVG(gr.TotalScore), 0) AS AvgSc,
                           SUM(CASE WHEN gr.GradeCode IN ('0','ร','มส.') THEN 1 ELSE 0 END) AS FailCnt
                    FROM GradeStructures gs
                    LEFT JOIN GradeRecords gr ON gr.StructureId = gs.Id
                    GROUP BY gs.Id
                    ORDER BY gs.AcademicYear DESC, gs.Semester DESC, gs.ClassLevel, gs.SubjectCode";
                using var cmd = new SqliteCommand(sql, conn);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    list.Add(new GradeApprovalItem
                    {
                        Id = Convert.ToInt32(r["Id"]),
                        Semester = r["Semester"]?.ToString() ?? "",
                        AcademicYear = r["AcademicYear"]?.ToString() ?? "",
                        SubjectCode = r["SubjectCode"]?.ToString() ?? "",
                        SubjectName = r["SubjectName"]?.ToString() ?? "",
                        ClassLevel = r["ClassLevel"]?.ToString() ?? "",
                        TeacherName = r["TeacherName"]?.ToString() ?? "",
                        RecordedCount = Convert.ToInt32(r["RecCnt"]),
                        AvgScore = Convert.ToDouble(r["AvgSc"]),
                        FailCount = r["FailCnt"] == DBNull.Value ? 0 : Convert.ToInt32(r["FailCnt"]),
                        IsPublished = Convert.ToInt32(r["IsPublished"])
                    });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("โหลดรายการ ปพ.5 ไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }

            DgGrades.ItemsSource = list;
            int pub = list.Count(x => x.IsPublished == 1);
            TxtSummary.Text = $"รายการผลการเรียน ปพ.5 ทั้งหมด {list.Count} รายวิชา (อนุมัติแล้ว {pub} · รอตรวจสอบ {list.Count - pub})";
        }

        private void BtnRefresh_Click(object sender, RoutedEventArgs e) => LoadGradeList();

        private void BtnPrintPp5_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.DataContext is not GradeApprovalItem item) return;
            var doc = AcademicPrintService.BuildGradebookPp5Document(_dbPath, item.Id);
            new PrintPreviewWindow(doc, $"ปพ.5 {item.SubjectCode} {item.SubjectName}") { Owner = Window.GetWindow(this) }.ShowDialog();
        }

        private void BtnTogglePublish_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.DataContext is not GradeApprovalItem item) return;
            using var conn = new SqliteConnection($"Data Source={_dbPath}");
            conn.Open();
            using var cmd = new SqliteCommand("UPDATE GradeStructures SET IsPublished = CASE WHEN IsPublished=1 THEN 0 ELSE 1 END WHERE Id=@id", conn);
            cmd.Parameters.AddWithValue("@id", item.Id);
            cmd.ExecuteNonQuery();
            LoadGradeList();
        }

        private void BtnApproveAll_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("ยืนยันอนุมัติประกาศเกรด ปพ.5 ทุกรายวิชา (เพื่อให้พร้อมส่งออกขึ้นเว็บและพิมพ์รายงาน)?", "ยืนยันอนุมัติทั้งหมด", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            using var conn = new SqliteConnection($"Data Source={_dbPath}");
            conn.Open();
            using var cmd = new SqliteCommand("UPDATE GradeStructures SET IsPublished = 1", conn);
            cmd.ExecuteNonQuery();
            LoadGradeList();
            MessageBox.Show("อนุมัติประกาศเกรด ปพ.5 ทุกรายวิชาเรียบร้อยแล้ว", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}

