using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using StudentTest.Views;

namespace StudentTest
{
    public partial class MainWindow : Window
    {
        // เก็บพาธของไฟล์ STDB ไว้ใช้ต่อตอนกดเข้าสู่ระบบ
        private string _activeStdbPath = string.Empty;

        public MainWindow()
        {
            InitializeComponent();
        }

        // ==========================================
        // 1. ปุ่มเชื่อมต่อฐานข้อมูล (.STDB)
        // ==========================================
        private void BtnConnectDB_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Title = "เลือกไฟล์ฐานข้อมูลของสถานศึกษา (.STDB)",
                Filter = "StudentTest Database (*.STDB)|*.STDB"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                try
                {
                    string stdbPath = openFileDialog.FileName;

                    // เชื่อมต่อ SQLite เพื่อดึงข้อมูลสถานศึกษา โลโก้ และที่อยู่
                    using (var connection = new SqliteConnection($"Data Source={stdbPath}"))
                    {
                        connection.Open();
                        string query = "SELECT SchoolId, SchoolName, Address, SchoolLogo FROM MasterSchoolInfo LIMIT 1";
                        using (var command = new SqliteCommand(query, connection))
                        {
                            using (var reader = command.ExecuteReader())
                            {
                                if (!reader.Read())
                                {
                                    MessageBox.Show("ไม่พบข้อมูลสถานศึกษาในไฟล์ฐานข้อมูล (.STDB) นี้!", "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
                                    return;
                                }

                                TxtSchoolIdDisplay.Text = "รหัสสถานศึกษา: " + reader["SchoolId"]?.ToString();
                                TxtSchoolName.Text = reader["SchoolName"]?.ToString() ?? string.Empty;
                                TxtSchoolAddress.Text = "ที่ตั้ง: " + reader["Address"]?.ToString();

                                // อัปเดตโลโก้ (แปลง Byte[] กลับเป็นรูปภาพ)
                                ImgSchoolLogo.Source = null;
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
                                            ImgSchoolLogo.Source = bitmap;
                                        }
                                    }
                                }
                            }
                        }
                    }

                    // ปลดล็อคปุ่มเข้าสู่ระบบ
                    _activeStdbPath = stdbPath;
                    BtnSchoolAdmin.IsEnabled = true;
                    BtnTeacher.IsEnabled = true;
                    BtnConnectDB.Content = "✅ ฐานข้อมูลพร้อมใช้งาน";
                    BtnConnectDB.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(39, 174, 96));

                    MessageBox.Show("เชื่อมต่อฐานข้อมูลสำเร็จ", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("ไม่สามารถเปิดไฟล์ฐานข้อมูล (.STDB) ได้ หรือไฟล์ไม่ถูกต้อง!\n\n" + ex.Message,
                                    "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        // ==========================================
        // 2. ปุ่มเข้าสู่ระบบ ฝ่ายวิชาการ
        // ==========================================
        private void BtnSchoolAdmin_Click(object sender, RoutedEventArgs e)
        {
            LoginWindow loginWindow = new LoginWindow(_activeStdbPath);
            loginWindow.Owner = this;
            loginWindow.ShowDialog();
        }

        // ==========================================
        // 3. ปุ่มสร้างฐานข้อมูลสถานศึกษาใหม่
        // ==========================================
        private void BtnSuperAdmin_Click(object sender, RoutedEventArgs e)
        {
            SuperAdminWindow adminWindow = new SuperAdminWindow();
            adminWindow.Owner = this;
            adminWindow.ShowDialog();
        }

        // ==========================================
        // 4. ปุ่มเข้าสู่ระบบฝั่งคุณครูผู้สอน
        // ==========================================
        private void BtnTeacher_Click(object sender, RoutedEventArgs e)
        {
            TeacherLoginWindow teacherLogin = new TeacherLoginWindow();
            teacherLogin.Show();
            this.Close();
        }
    }
}
