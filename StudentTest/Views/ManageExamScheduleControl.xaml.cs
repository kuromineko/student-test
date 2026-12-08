using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using StudentTest.Services;

namespace StudentTest.Views
{
    public class ExamScheduleRowModel
    {
        public int Id { get; set; }
        public string ExamDate { get; set; } = string.Empty;
        public string StartTime { get; set; } = string.Empty;
        public string EndTime { get; set; } = string.Empty;
        public string ClassLevel { get; set; } = string.Empty;
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string ExamRoom { get; set; } = string.Empty;
        public string ProctorName { get; set; } = string.Empty;
        public string Note { get; set; } = string.Empty;

        public string ThaiDate => AcademicHelper.FormatThaiDateWeekday(ExamDate);
        public string TimeRange => $"{StartTime}–{EndTime} น.";
        public string LevelDisplay => string.IsNullOrWhiteSpace(ClassLevel) ? "ทุกชั้น" : ClassLevel;
    }

    public partial class ManageExamScheduleControl : UserControl
    {
        private readonly string _dbPath;
        private bool _loading = true;

        private sealed class QuickSubjItem
        {
            public string Code { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
            public string Level { get; set; } = string.Empty;
            public string Display => string.IsNullOrEmpty(Code) ? Name : $"{Code} {Name} ({Level})";
            public override string ToString() => Display;
        }

        public ManageExamScheduleControl(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;
            SchoolDatabaseService.EnsureSchema(_dbPath);
            DpExamDate.SelectedDate = DateTime.Today;

            LoadProjectsAndLevels();
            _loading = false;
            LoadQuickSubjects();
            LoadSchedules();
        }

        private void LoadProjectsAndLevels()
        {
            var projs = new List<SummaryProjectItem>();
            CmbLevel.Items.Clear();
            CmbFilterLevel.Items.Clear();
            CmbLevel.Items.Add(string.Empty);
            CmbFilterLevel.Items.Add("ทุกระดับชั้น");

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
                        CmbLevel.Items.Add(lv);
                        CmbFilterLevel.Items.Add(lv);
                    }
                }
            }
            catch { }

            CmbProjects.ItemsSource = projs;
            CmbProjects.DisplayMemberPath = "DisplayText";
            if (projs.Count > 0) CmbProjects.SelectedIndex = 0;
            CmbLevel.SelectedIndex = 0;
            CmbFilterLevel.SelectedIndex = 0;
        }

        private int SelectedProjectId => (CmbProjects.SelectedItem as SummaryProjectItem)?.ProjectId ?? 0;

        private string SelectedFilterLevel
        {
            get
            {
                string val = CmbFilterLevel.SelectedItem?.ToString() ?? string.Empty;
                return val == "ทุกระดับชั้น" ? string.Empty : val;
            }
        }

        private void LoadQuickSubjects()
        {
            CmbQuickSubject.Items.Clear();
            CmbQuickSubject.Items.Add(new QuickSubjItem { Code = "", Name = "-- เลือกวิชาจากโครงการ --" });
            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                string sql = SelectedProjectId > 0
                    ? "SELECT SubjectCode, SubjectName, ClassLevel FROM ExamSubjects WHERE ProjectId=@pid ORDER BY ClassLevel, SubjectCode"
                    : "SELECT SubjectCode, SubjectName, Level AS ClassLevel FROM Subjects ORDER BY SubjectCode";
                using var cmd = new SqliteCommand(sql, conn);
                if (SelectedProjectId > 0) cmd.Parameters.AddWithValue("@pid", SelectedProjectId);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    CmbQuickSubject.Items.Add(new QuickSubjItem
                    {
                        Code = r["SubjectCode"]?.ToString() ?? "",
                        Name = r["SubjectName"]?.ToString() ?? "",
                        Level = r["ClassLevel"]?.ToString() ?? ""
                    });
                }
            }
            catch { }
            CmbQuickSubject.SelectedIndex = 0;
        }

        private void LoadSchedules()
        {
            var list = new List<ExamScheduleRowModel>();
            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                string sql = @"
                    SELECT Id, ExamDate, StartTime, EndTime, ClassLevel, SubjectCode, SubjectName, ExamRoom, ProctorName, Note
                    FROM ExamSchedules
                    WHERE (@pid=0 OR ProjectId=@pid) AND (@lv='' OR ClassLevel='' OR ClassLevel=@lv)
                    ORDER BY ExamDate ASC, StartTime ASC, Id ASC";
                using var cmd = new SqliteCommand(sql, conn);
                cmd.Parameters.AddWithValue("@pid", SelectedProjectId);
                cmd.Parameters.AddWithValue("@lv", SelectedFilterLevel);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    list.Add(new ExamScheduleRowModel
                    {
                        Id = Convert.ToInt32(r["Id"]),
                        ExamDate = r["ExamDate"]?.ToString() ?? "",
                        StartTime = r["StartTime"]?.ToString() ?? "",
                        EndTime = r["EndTime"]?.ToString() ?? "",
                        ClassLevel = r["ClassLevel"]?.ToString() ?? "",
                        SubjectCode = r["SubjectCode"]?.ToString() ?? "",
                        SubjectName = r["SubjectName"]?.ToString() ?? "",
                        ExamRoom = r["ExamRoom"]?.ToString() ?? "",
                        ProctorName = r["ProctorName"]?.ToString() ?? "",
                        Note = r["Note"]?.ToString() ?? ""
                    });
                }
            }
            catch { }
            DgSchedules.ItemsSource = list;
        }

        private void CmbProjects_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            LoadQuickSubjects();
            LoadSchedules();
        }

        private void CmbFilterLevel_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            LoadSchedules();
        }

        private void CmbQuickSubject_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbQuickSubject.SelectedItem is QuickSubjItem q && !string.IsNullOrEmpty(q.Code))
            {
                TxtSubjCode.Text = q.Code;
                TxtSubjName.Text = q.Name;
                if (!string.IsNullOrEmpty(q.Level)) CmbLevel.Text = q.Level;
            }
        }

        private void BtnAddSchedule_Click(object sender, RoutedEventArgs e)
        {
            if (DpExamDate.SelectedDate == null || string.IsNullOrWhiteSpace(TxtSubjName.Text))
            {
                MessageBox.Show("กรุณาระบุวันที่สอบและชื่อรายวิชาให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                using var cmd = new SqliteCommand(@"
                    INSERT INTO ExamSchedules (ProjectId, ExamDate, StartTime, EndTime, ClassLevel, SubjectCode, SubjectName, ExamRoom, ProctorName, Note, CreatedAt)
                    VALUES (@pid,@ed,@st,@et,@lv,@sc,@sn,@rm,@pr,@nt,@dt);", conn);
                cmd.Parameters.AddWithValue("@pid", SelectedProjectId);
                cmd.Parameters.AddWithValue("@ed", DpExamDate.SelectedDate.Value.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue("@st", TxtStart.Text.Trim());
                cmd.Parameters.AddWithValue("@et", TxtEnd.Text.Trim());
                cmd.Parameters.AddWithValue("@lv", (CmbLevel.Text ?? string.Empty).Trim());
                cmd.Parameters.AddWithValue("@sc", TxtSubjCode.Text.Trim());
                cmd.Parameters.AddWithValue("@sn", TxtSubjName.Text.Trim());
                cmd.Parameters.AddWithValue("@rm", TxtExamRoom.Text.Trim());
                cmd.Parameters.AddWithValue("@pr", TxtProctor.Text.Trim());
                cmd.Parameters.AddWithValue("@nt", TxtNote.Text.Trim());
                cmd.Parameters.AddWithValue("@dt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.ExecuteNonQuery();

                TxtSubjCode.Text = string.Empty;
                TxtSubjName.Text = string.Empty;
                TxtNote.Text = string.Empty;
                LoadSchedules();
            }
            catch (Exception ex)
            {
                MessageBox.Show("เพิ่มตารางสอบไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.DataContext is not ExamScheduleRowModel item) return;
            using var conn = new SqliteConnection($"Data Source={_dbPath}");
            conn.Open();
            using var cmd = new SqliteCommand("DELETE FROM ExamSchedules WHERE Id=@id", conn);
            cmd.Parameters.AddWithValue("@id", item.Id);
            cmd.ExecuteNonQuery();
            LoadSchedules();
        }

        private void BtnPrintSchedule_Click(object sender, RoutedEventArgs e)
        {
            var doc = AcademicPrintService.BuildExamScheduleDocument(_dbPath, SelectedProjectId, SelectedFilterLevel);
            var win = new PrintPreviewWindow(doc, "ประกาศตารางกำหนดการสอบ (A4)") { Owner = Window.GetWindow(this) };
            win.ShowDialog();
        }
    }
}

