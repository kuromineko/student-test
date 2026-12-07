using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using StudentTest.Services;
using StudentTest.Views;

namespace StudentTest
{
    public partial class MainWindow : Window
    {
        private string _activeStdbPath = string.Empty;

        public MainWindow()
        {
            InitializeComponent();
        }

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

                    using (var connection = new SqliteConnection($"Data Source={stdbPath}"))
                    {
                        connection.Open();
                        SchoolDatabaseService.EnsureSchema(connection);

                        string query = "SELECT SchoolId, SchoolName, Address, SchoolLogo FROM MasterSchoolInfo LIMIT 1";
                        using var command = new SqliteCommand(query, connection);
                        using var reader = command.ExecuteReader();
                        if (!reader.Read())
                        {
                            MessageBox.Show("ไม่พบข้อมูลสถานศึกษาในไฟล์ฐานข้อมูล (.STDB) นี้", "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
                            return;
                        }

                        TxtSchoolIdDisplay.Text = "รหัสสถานศึกษา สพฐ. : " + reader["SchoolId"]?.ToString();
                        TxtSchoolName.Text = reader["SchoolName"]?.ToString() ?? string.Empty;
                        TxtSchoolAddress.Text = "ที่ตั้ง : " + reader["Address"]?.ToString();

                        ImgSchoolLogo.Source = null;
                        IconSchoolFallback.Visibility = Visibility.Visible;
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
                                ImgSchoolLogo.Source = bitmap;
                                IconSchoolFallback.Visibility = Visibility.Collapsed;
                            }
                        }
                    }

                    _activeStdbPath = stdbPath;
                    TxtDbPathDisplay.Text = stdbPath;
                    TxtDbPathDisplay.Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59));

                    BadgeConnection.Background = new SolidColorBrush(Color.FromRgb(30, 126, 74));
                    BadgeConnection.BorderBrush = new SolidColorBrush(Color.FromRgb(21, 93, 54));
                    TxtConnectionBadge.Text = "เชื่อมต่อฐานข้อมูลแล้ว";
                    TxtConnectionBadge.Foreground = Brushes.White;
                    IconConnectionStatus.Data = (Geometry)FindResource("IconCheck");
                    IconConnectionStatus.Fill = Brushes.White;

                    BtnSchoolAdmin.IsEnabled = true;
                    BtnTeacher.IsEnabled = true;

                    MessageBox.Show("เชื่อมต่อฐานข้อมูลสถานศึกษาเรียบร้อยแล้ว", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("ไม่สามารถเปิดไฟล์ฐานข้อมูล (.STDB) ได้ หรือไฟล์ไม่ถูกต้อง\n\n" + ex.Message,
                                    "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnSchoolAdmin_Click(object sender, RoutedEventArgs e)
        {
            LoginWindow loginWindow = new LoginWindow(_activeStdbPath)
            {
                Owner = this
            };

            if (loginWindow.ShowDialog() == true && loginWindow.AuthenticatedRole == "SchoolAdmin")
            {
                this.Hide();
                SchoolAdminDashboardWindow dashboard = new SchoolAdminDashboardWindow(_activeStdbPath);
                dashboard.Closed += (_, _) => this.Show();
                dashboard.Show();
            }
        }

        private void BtnSuperAdmin_Click(object sender, RoutedEventArgs e)
        {
            SuperAdminWindow adminWindow = new SuperAdminWindow
            {
                Owner = this
            };
            adminWindow.ShowDialog();
        }

        private void BtnTeacher_Click(object sender, RoutedEventArgs e)
        {
            this.Hide();
            TeacherLoginWindow teacherLogin = new TeacherLoginWindow();

            if (teacherLogin.ShowDialog() == true)
            {
                TeacherDashboardWindow dashboard = new TeacherDashboardWindow(
                    teacherLogin.SelectedDbPath,
                    teacherLogin.LoggedInTeacherCode,
                    teacherLogin.LoggedInTeacherName);
                dashboard.Closed += (_, _) => this.Show();
                dashboard.Show();
            }
            else
            {
                this.Show();
            }
        }

        private void BtnAbout_Click(object sender, RoutedEventArgs e)
        {
            AboutWindow about = new AboutWindow { Owner = this };
            about.ShowDialog();
        }
    }
}