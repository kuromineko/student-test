using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Data.Sqlite;
using StudentTest.Services;

namespace StudentTest.Views
{
    public partial class SchoolAdminDashboardWindow : Window
    {
        private readonly string _activeStdbPath;

        public SchoolAdminDashboardWindow(string stdbPath)
        {
            InitializeComponent();
            _activeStdbPath = stdbPath;
            SchoolDatabaseService.EnsureSchema(_activeStdbPath);

            string dbFileName = Path.GetFileName(_activeStdbPath);
            TxtDbStatus.Text = $"ไฟล์ฐานข้อมูลที่ใช้งาน : {dbFileName}";
            TxtStatusBarPath.Text = $"ฐานข้อมูล : {_activeStdbPath}";

            LoadSchoolInfoToTopBar();
        }

        private void LoadSchoolInfoToTopBar()
        {
            try
            {
                using var connection = new SqliteConnection($"Data Source={_activeStdbPath}");
                connection.Open();
                using var command = new SqliteCommand("SELECT SchoolId, SchoolName, SchoolLogo FROM MasterSchoolInfo LIMIT 1", connection);
                using var reader = command.ExecuteReader();
                if (reader.Read())
                {
                    TxtTopSchoolName.Text = reader["SchoolName"]?.ToString() ?? string.Empty;
                    TxtTopSchoolId.Text = "กลุ่มบริหารงานวิชาการ";

                    if (reader["SchoolLogo"] != DBNull.Value)
                    {
                        byte[] imageBytes = (byte[])reader["SchoolLogo"];
                        if (imageBytes.Length > 0)
                        {
                            using var ms = new MemoryStream(imageBytes);
                            var bitmap = new BitmapImage();
                            bitmap.BeginInit();
                            bitmap.CacheOption = BitmapCacheOption.OnLoad;
                            bitmap.StreamSource = ms;
                            bitmap.EndInit();
                            ImgTopSchoolLogo.Source = bitmap;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("ไม่สามารถโหลดข้อมูลโรงเรียนได้: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ShowControl(string title, object content)
        {
            TxtTopBarTitle.Text = title;
            ViewHome.Visibility = Visibility.Collapsed;
            MainContentArea.Content = content;
            MainContentArea.Visibility = Visibility.Visible;
        }

        private void BtnMenuHome_Click(object sender, RoutedEventArgs e)
        {
            TxtTopBarTitle.Text = "หน้าหลัก (ภาพรวมฝ่ายวิชาการ)";
            MainContentArea.Content = null;
            MainContentArea.Visibility = Visibility.Collapsed;
            ViewHome.Visibility = Visibility.Visible;
        }

        private void BtnMenuData_Click(object sender, RoutedEventArgs e) => ShowControl("หมวด 1 · ข้อมูลพื้นฐาน (กลุ่มสาระฯ / รายวิชา / ครูผู้สอน / นักเรียน)", new ManageDataControl(_activeStdbPath));
        public void OpenCourseRegistration() => ShowControl("หมวด 1 · ลงทะเบียนเรียนรายห้อง (แยกตามกลุ่มสาระการเรียนรู้)", new ManageCourseRegistrationControl(_activeStdbPath));
        private void BtnMenuCourseReg_Click(object sender, RoutedEventArgs e) => OpenCourseRegistration();
        private void BtnMenuAnnouncements_Click(object sender, RoutedEventArgs e) => ShowControl("หมวด 1 · จัดการประกาศข่าวสารของสถานศึกษา", new ManageAnnouncementsControl(_activeStdbPath, isTeacherMode: false));
        private void BtnMenuTimetable_Click(object sender, RoutedEventArgs e) => ShowControl("หมวด 2 · จัดตารางสอน–ตารางเรียน (จ.–ศ. ตั้งเวลาคาบเรียนได้)", new ManageTimetableControl(_activeStdbPath));
        private void BtnMenuExamSchedule_Click(object sender, RoutedEventArgs e) => ShowControl("หมวด 2 · จัดตารางสอบ ห้องสอบ และกรรมการคุมสอบ", new ManageExamScheduleControl(_activeStdbPath));
        private void BtnMenuExam_Click(object sender, RoutedEventArgs e) => ShowControl("หมวด 3 · โครงการสอบและส่งออกไฟล์รายครู", new ManageExamProjectControl(_activeStdbPath));
        private void BtnUpload_Click(object sender, RoutedEventArgs e) => ShowControl("หมวด 3 · รับผลสอบ/เวลาเรียน/เกรด และส่งออกรายงาน Excel", new SummaryAndUploadControl(_activeStdbPath));
        private void BtnMenuWebExport_Click(object sender, RoutedEventArgs e) => ShowControl("หมวด 3 · ส่งออกฐานข้อมูลสำหรับเว็บ (.STDB ปลอดข้อมูลลับ)", new WebExportControl(_activeStdbPath));
        private void BtnMenuGradeApproval_Click(object sender, RoutedEventArgs e) => ShowControl("หมวด 4 · ตรวจสอบและอนุมัติผลการเรียน ปพ.5", new AdminGradeApprovalControl(_activeStdbPath));
        private void BtnMenuReports_Click(object sender, RoutedEventArgs e) => ShowControl("หมวด 4 · ศูนย์พิมพ์รายงานและเอกสารทะเบียนทางการ (A4)", new AdminReportsControl(_activeStdbPath));
        private void BtnMenuPromotion_Click(object sender, RoutedEventArgs e) => ShowControl("หมวด 5 · เลื่อนชั้นปีการศึกษา / ปรับสถานะจบการศึกษา", new ManagePromotionAndBackupControl(_activeStdbPath, 0));
        private void BtnMenuBackup_Click(object sender, RoutedEventArgs e) => ShowControl("หมวด 5 · สำรองและกู้คืนไฟล์ฐานข้อมูล (.STDB)", new ManagePromotionAndBackupControl(_activeStdbPath, 1));

        private void BtnMenuGuide_Click(object sender, RoutedEventArgs e)
        {
            var guide = new UserGuideWindow(0) { Owner = this };
            guide.ShowDialog();
        }

        private void BtnMenuAbout_Click(object sender, RoutedEventArgs e)
        {
            var about = new AboutWindow { Owner = this };
            about.ShowDialog();
        }

        private void BtnLogout_Click(object sender, RoutedEventArgs e) => Close();
    }
}