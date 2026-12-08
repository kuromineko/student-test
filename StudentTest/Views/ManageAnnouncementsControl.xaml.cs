using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using StudentTest.Services;

namespace StudentTest.Views
{
    public class AnnouncementRowModel
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string AuthorRole { get; set; } = "admin";
        public string AuthorCode { get; set; } = string.Empty;
        public string AuthorName { get; set; } = string.Empty;
        public string TargetAudience { get; set; } = "all";
        public string TargetLevel { get; set; } = string.Empty;
        public string TargetRoom { get; set; } = string.Empty;
        public int IsPinned { get; set; }
        public int IsActive { get; set; }
        public string CreatedAt { get; set; } = string.Empty;
        public bool CanManage { get; set; }

        public string PinDisplay => IsPinned == 1 ? "ปักหมุด" : "-";
        public string StatusDisplay => IsActive == 1 ? "แสดงผล" : "ซ่อน";
        public string SummaryDisplay => $"{Title} — {(Content.Length > 90 ? Content.Substring(0, 90) + "..." : Content)}";
        public string AuthorDisplay => $"{(AuthorRole == "teacher" ? "ครู" : "วิชาการ")}: {AuthorName}";
        public Visibility CanManageVisibility => CanManage ? Visibility.Visible : Visibility.Collapsed;

        public string TargetDisplay
        {
            get
            {
                string aud = TargetAudience switch
                {
                    "students" => "นักเรียน",
                    "teachers" => "ครูผู้สอน",
                    _ => "ทุกคน"
                };
                if (!string.IsNullOrWhiteSpace(TargetLevel))
                    aud += $" ({TargetLevel}{(string.IsNullOrWhiteSpace(TargetRoom) ? "" : "/" + TargetRoom)})";
                return aud;
            }
        }
    }

    public partial class ManageAnnouncementsControl : UserControl
    {
        private readonly string _dbPath;
        private readonly bool _isTeacherMode;
        private readonly string _authorCode;
        private readonly string _authorName;

        public ManageAnnouncementsControl(string dbPath, bool isTeacherMode = false, string authorCode = "", string authorName = "ฝ่ายวิชาการ")
        {
            InitializeComponent();
            _dbPath = dbPath;
            _isTeacherMode = isTeacherMode;
            _authorCode = authorCode;
            _authorName = string.IsNullOrWhiteSpace(authorName) ? (isTeacherMode ? "ครูผู้สอน" : "ฝ่ายวิชาการ") : authorName;

            SchoolDatabaseService.EnsureSchema(_dbPath);

            if (_isTeacherMode)
            {
                TxtFormHeader.Text = "โพสต์ประกาศแจ้งเตือนถึงนักเรียน (ครูผู้สอน)";
                TxtListHeader.Text = "ประกาศจากฝ่ายวิชาการถึงครู และประกาศของคุณถึงนักเรียน";
                PanelAudience.Visibility = Visibility.Collapsed;
                ChkPinned.Visibility = Visibility.Collapsed;
            }

            LoadLevels();
            LoadAnnouncements();
        }

        private void LoadLevels()
        {
            CmbLevel.Items.Clear();
            CmbLevel.Items.Add(string.Empty);
            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                using var cmd = new SqliteCommand("SELECT DISTINCT Level FROM Students WHERE Level != '' ORDER BY Level", conn);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    CmbLevel.Items.Add(r[0]?.ToString() ?? string.Empty);
                }
            }
            catch { }
            CmbLevel.SelectedIndex = 0;
        }

        private void LoadAnnouncements()
        {
            var list = new List<AnnouncementRowModel>();
            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();

                string sql = _isTeacherMode
                    ? "SELECT * FROM Announcements WHERE (IsActive=1 AND AuthorRole='admin' AND TargetAudience IN ('all','teachers')) OR (AuthorRole='teacher' AND AuthorCode=@tc) ORDER BY IsPinned DESC, Id DESC"
                    : "SELECT * FROM Announcements ORDER BY IsPinned DESC, Id DESC";

                using var cmd = new SqliteCommand(sql, conn);
                if (_isTeacherMode) cmd.Parameters.AddWithValue("@tc", _authorCode);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    string aRole = r["AuthorRole"]?.ToString() ?? "admin";
                    string aCode = r["AuthorCode"]?.ToString() ?? string.Empty;
                    list.Add(new AnnouncementRowModel
                    {
                        Id = Convert.ToInt32(r["Id"]),
                        Title = r["Title"]?.ToString() ?? string.Empty,
                        Content = r["Content"]?.ToString() ?? string.Empty,
                        AuthorRole = aRole,
                        AuthorCode = aCode,
                        AuthorName = r["AuthorName"]?.ToString() ?? string.Empty,
                        TargetAudience = r["TargetAudience"]?.ToString() ?? "all",
                        TargetLevel = r["TargetLevel"]?.ToString() ?? string.Empty,
                        TargetRoom = r["TargetRoom"]?.ToString() ?? string.Empty,
                        IsPinned = Convert.ToInt32(r["IsPinned"]),
                        IsActive = Convert.ToInt32(r["IsActive"]),
                        CreatedAt = r["CreatedAt"]?.ToString() ?? string.Empty,
                        CanManage = !_isTeacherMode || (aRole == "teacher" && string.Equals(aCode, _authorCode, StringComparison.OrdinalIgnoreCase))
                    });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("ไม่สามารถโหลดประกาศได้: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }

            DgAnnouncements.ItemsSource = list;
        }

        private void BtnPost_Click(object sender, RoutedEventArgs e)
        {
            string title = TxtTitle.Text.Trim();
            string content = TxtContent.Text.Trim();
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(content))
            {
                MessageBox.Show("กรุณากรอกหัวข้อและรายละเอียดประกาศให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string audience = _isTeacherMode
                ? "students"
                : ((CmbAudience.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "all");
            string level = (CmbLevel.Text ?? string.Empty).Trim();
            string room = TxtRoom.Text.Trim();
            int pinned = (!_isTeacherMode && ChkPinned.IsChecked == true) ? 1 : 0;

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                using var cmd = new SqliteCommand(@"
                    INSERT INTO Announcements (Title, Content, AuthorRole, AuthorCode, AuthorName, TargetAudience, TargetLevel, TargetRoom, IsPinned, IsActive, CreatedAt)
                    VALUES (@t, @c, @ar, @ac, @an, @ta, @tl, @tr, @ip, 1, @dt);", conn);
                cmd.Parameters.AddWithValue("@t", title);
                cmd.Parameters.AddWithValue("@c", content);
                cmd.Parameters.AddWithValue("@ar", _isTeacherMode ? "teacher" : "admin");
                cmd.Parameters.AddWithValue("@ac", _authorCode);
                cmd.Parameters.AddWithValue("@an", _authorName);
                cmd.Parameters.AddWithValue("@ta", audience);
                cmd.Parameters.AddWithValue("@tl", level);
                cmd.Parameters.AddWithValue("@tr", room);
                cmd.Parameters.AddWithValue("@ip", pinned);
                cmd.Parameters.AddWithValue("@dt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.ExecuteNonQuery();

                TxtTitle.Text = string.Empty;
                TxtContent.Text = string.Empty;
                TxtRoom.Text = string.Empty;
                ChkPinned.IsChecked = false;
                LoadAnnouncements();
            }
            catch (Exception ex)
            {
                MessageBox.Show("บันทึกประกาศไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnTogglePin_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.DataContext is not AnnouncementRowModel item || _isTeacherMode) return;
            using var conn = new SqliteConnection($"Data Source={_dbPath}");
            conn.Open();
            using var cmd = new SqliteCommand("UPDATE Announcements SET IsPinned = CASE WHEN IsPinned=1 THEN 0 ELSE 1 END WHERE Id=@id", conn);
            cmd.Parameters.AddWithValue("@id", item.Id);
            cmd.ExecuteNonQuery();
            LoadAnnouncements();
        }

        private void BtnToggleActive_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.DataContext is not AnnouncementRowModel item || !item.CanManage) return;
            using var conn = new SqliteConnection($"Data Source={_dbPath}");
            conn.Open();
            using var cmd = new SqliteCommand("UPDATE Announcements SET IsActive = CASE WHEN IsActive=1 THEN 0 ELSE 1 END WHERE Id=@id", conn);
            cmd.Parameters.AddWithValue("@id", item.Id);
            cmd.ExecuteNonQuery();
            LoadAnnouncements();
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.DataContext is not AnnouncementRowModel item || !item.CanManage) return;
            if (MessageBox.Show($"ยืนยันการลบประกาศ \"{item.Title}\" ?", "ยืนยันการลบ", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            using var conn = new SqliteConnection($"Data Source={_dbPath}");
            conn.Open();
            using var cmd = new SqliteCommand("DELETE FROM Announcements WHERE Id=@id", conn);
            cmd.Parameters.AddWithValue("@id", item.Id);
            cmd.ExecuteNonQuery();
            LoadAnnouncements();
        }

        private void BtnRefresh_Click(object sender, RoutedEventArgs e) => LoadAnnouncements();
    }
}

