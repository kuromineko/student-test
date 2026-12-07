using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Data.Sqlite;

namespace StudentTest.Views
{
    public partial class SchoolAdminDashboardWindow : Window
    {
        private string _activeStdbPath;

        public SchoolAdminDashboardWindow(string stdbPath)
        {
            InitializeComponent();
            _activeStdbPath = stdbPath;

            // ใช้ Path.GetFileName เพื่อดึงมาแค่ชื่อไฟล์ (เช่น 1111111111_โรงเรียนทดสอบ_STUDENTTEST.STDB)
            string dbFileName = System.IO.Path.GetFileName(_activeStdbPath);

            TxtDbStatus.Text = $"ไฟล์ฐานข้อมูลที่ใช้งาน : {dbFileName}";
            TxtStatusBarPath.Text = $"ฐานข้อมูล : {_activeStdbPath}";

            LoadSchoolInfoToTopBar();
        }

        private void LoadSchoolInfoToTopBar()
        {
            try
            {
                using (var connection = new SqliteConnection($"Data Source={_activeStdbPath}"))
                {
                    connection.Open();
                    string query = "SELECT SchoolId, SchoolName, SchoolLogo FROM MasterSchoolInfo LIMIT 1";

                    using (var command = new SqliteCommand(query, connection))
                    {
                        using (var reader = command.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                // เอาข้อความไปใส่ตรงมุมขวาบน
                                TxtTopSchoolName.Text = reader["SchoolName"].ToString();
                                TxtTopSchoolId.Text = "รหัสสถานศึกษา: " + reader["SchoolId"].ToString();

                                // เอาโลโก้ไปใส่ที่มุมขวาบน
                                if (reader["SchoolLogo"] != DBNull.Value)
                                {
                                    byte[] imageBytes = (byte[])reader["SchoolLogo"];
                                    if (imageBytes.Length > 0)
                                    {
                                        using (var ms = new MemoryStream(imageBytes))
                                        {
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
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("ไม่สามารถโหลดข้อมูลโรงเรียนได้: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ==========================================
        // ฟังก์ชันสลับกลับมา "หน้าแรก"
        // ==========================================
        private void BtnMenuHome_Click(object sender, RoutedEventArgs e)
        {
            TxtTopBarTitle.Text = "1. หน้าหลัก (ภาพรวม)";

            // เคลียร์หน้าย่อยออก และซ่อนกรอบ
            MainContentArea.Content = null;
            MainContentArea.Visibility = Visibility.Collapsed;

            // โชว์กรอบหน้าแรก (ต้อนรับ) กลับมา
            ViewHome.Visibility = Visibility.Visible;
        }

        // ==========================================
        // ฟังก์ชันสลับไปหน้า "จัดการข้อมูลพื้นฐาน"
        // ==========================================
        private void BtnMenuData_Click(object sender, RoutedEventArgs e)
        {
            TxtTopBarTitle.Text = "2. จัดการข้อมูลพื้นฐาน (รายวิชา, ครูผู้สอน, นักเรียน)";
            ViewHome.Visibility = Visibility.Collapsed;

            // ส่ง _activeStdbPath ไปให้ UserControl เพื่อให้มันรู้ว่าจะต่อ Database ไฟล์ไหน
            MainContentArea.Content = new ManageDataControl(_activeStdbPath);
            MainContentArea.Visibility = Visibility.Visible;
        }

        // ==========================================
        // ฟังก์ชันสลับไปหน้า "สร้างโครงการสอบ"
        // ==========================================
        private void BtnMenuExam_Click(object sender, RoutedEventArgs e)
        {
            TxtTopBarTitle.Text = "3. โครงการสอบและส่งออกไฟล์รายครู";
            ViewHome.Visibility = Visibility.Collapsed;

            // เรียกใช้ UserControl ตัวใหม่แทน
            MainContentArea.Content = new ManageExamProjectControl(_activeStdbPath);
            MainContentArea.Visibility = Visibility.Visible;
        }

        // ==========================================
        // ฟังก์ชันสลับไปหน้า "สรุปผลและอัปโหลดเว็บ"
        // ==========================================
        private void BtnUpload_Click(object sender, RoutedEventArgs e)
        {
            TxtTopBarTitle.Text = "4. รับผลสอบและส่งออกรายงาน Excel";

            ViewHome.Visibility = Visibility.Collapsed;
            MainContentArea.Content = new SummaryAndUploadControl(_activeStdbPath);
            MainContentArea.Visibility = Visibility.Visible;
        }

        private void BtnMenuWebExport_Click(object sender, RoutedEventArgs e)
        {
            TxtTopBarTitle.Text = "5. ส่งออกฐานข้อมูลสำหรับเว็บ (ปลอดข้อมูลลับ)";

            ViewHome.Visibility = Visibility.Collapsed;
            MainContentArea.Content = new WebExportControl(_activeStdbPath);
            MainContentArea.Visibility = Visibility.Visible;
        }

        private void BtnMenuAbout_Click(object sender, RoutedEventArgs e)
        {
            AboutWindow about = new AboutWindow { Owner = this };
            about.ShowDialog();
        }

        private void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}