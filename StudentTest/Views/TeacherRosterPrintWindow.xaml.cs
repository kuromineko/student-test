using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using StudentTest.Services;

namespace StudentTest.Views
{
    public partial class TeacherRosterPrintWindow : Window
    {
        private readonly string _dbPath;
        private readonly TeacherSubjectModel _subject;
        private readonly string _teacherName;

        public TeacherRosterPrintWindow(string dbPath, TeacherSubjectModel subject, string teacherName)
        {
            InitializeComponent();
            _dbPath = dbPath;
            _subject = subject;
            _teacherName = teacherName;

            TxtSubjectInfo.Text = $"รายวิชา: {subject.SubjectCode} {subject.SubjectName} (ระดับชั้น {subject.ClassLevel})";

            CmbRoom.Items.Add("ทุกห้องในระดับชั้นนี้");
            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                using var cmd = new SqliteCommand("SELECT DISTINCT Room FROM Students WHERE Level=@lv AND Room != '' ORDER BY CAST(Room AS INTEGER), Room", conn);
                cmd.Parameters.AddWithValue("@lv", subject.ClassLevel);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    CmbRoom.Items.Add(r[0]?.ToString() ?? string.Empty);
                }
            }
            catch { }
            CmbRoom.SelectedIndex = 0;
        }

        private void BtnPreviewPrint_Click(object sender, RoutedEventArgs e)
        {
            string fmt = (CmbFormat.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "score5";
            string room = CmbRoom.SelectedIndex <= 0 ? string.Empty : (CmbRoom.SelectedItem?.ToString() ?? string.Empty);
            bool landscape = fmt == "attend15" || fmt == "score10";

            var doc = AcademicPrintService.BuildStudentRosterDocument(
                _dbPath,
                fmt,
                _subject.ClassLevel,
                room,
                $"รายวิชา {_subject.SubjectCode} {_subject.SubjectName}",
                _teacherName);

            var preview = new PrintPreviewWindow(doc, $"พิมพ์รายชื่อ {_subject.SubjectCode}", landscape) { Owner = this };
            preview.ShowDialog();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
    }
}

