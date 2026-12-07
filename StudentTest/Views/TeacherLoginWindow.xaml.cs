using System;
using System.Windows;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using StudentTest.Services;

namespace StudentTest.Views
{
    public partial class TeacherLoginWindow : Window
    {
        public string SelectedDbPath { get; private set; } = string.Empty;
        public string LoggedInTeacherCode { get; private set; } = string.Empty;
        public string LoggedInTeacherName { get; private set; } = string.Empty;

        public TeacherLoginWindow()
        {
            InitializeComponent();
        }

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Filter = "StudentTest Database (*.STDB)|*.STDB",
                Title = "เลือกไฟล์ข้อมูลรายวิชาของคุณ"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                SelectedDbPath = openFileDialog.FileName;
                TxtDbPath.Text = SelectedDbPath;
            }
        }

        private void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            string username = TxtUsername.Text.Trim();
            string password = TxtPassword.Password.Trim();

            if (string.IsNullOrEmpty(SelectedDbPath))
            {
                MessageBox.Show("กรุณาเลือกไฟล์ข้อมูลรายวิชา (.STDB) ก่อนครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("กรุณากรอกรหัสประจำตัวและรหัสผ่านให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                using var connection = new SqliteConnection($"Data Source={SelectedDbPath}");
                connection.Open();
                SchoolDatabaseService.EnsureSchema(connection);

                string query = @"SELECT TeacherId, TeacherCode, FirstName, LastName, Password
                                 FROM Teachers
                                 WHERE TeacherCode = @code";

                using var command = new SqliteCommand(query, connection);
                command.Parameters.AddWithValue("@code", username);

                long matchedDbId = -1;
                string? storedPassword = null;
                string teacherCode = username;
                string teacherName = string.Empty;

                using (var reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        string? dbPass = reader["Password"]?.ToString();
                        if (PasswordHasher.VerifyPassword(password, dbPass))
                        {
                            matchedDbId = Convert.ToInt64(reader["TeacherId"]);
                            storedPassword = dbPass;
                            teacherCode = reader["TeacherCode"]?.ToString() ?? username;
                            teacherName = $"{reader["FirstName"]} {reader["LastName"]}".Trim();
                        }
                    }
                }

                if (matchedDbId >= 0)
                {
                    // อัปเกรดรหัสผ่าน plain text เก่าให้เป็น PBKDF2 hash อัตโนมัติ
                    if (!PasswordHasher.IsHashed(storedPassword))
                    {
                        using var upgradeCmd = new SqliteCommand("UPDATE Teachers SET Password = @hash WHERE TeacherId = @id", connection);
                        upgradeCmd.Parameters.AddWithValue("@hash", PasswordHasher.HashPassword(password));
                        upgradeCmd.Parameters.AddWithValue("@id", matchedDbId);
                        upgradeCmd.ExecuteNonQuery();
                    }

                    if (string.IsNullOrWhiteSpace(teacherName))
                    {
                        teacherName = "คุณครู";
                    }

                    LoggedInTeacherCode = teacherCode;
                    LoggedInTeacherName = teacherName;

                    this.DialogResult = true;
                    this.Close();
                }
                else
                {
                    MessageBox.Show("รหัสประจำตัวครู (TeacherCode) หรือ รหัสผ่านไม่ถูกต้องครับ", "เข้าสู่ระบบล้มเหลว", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการอ่านไฟล์ (ไฟล์อาจไม่ถูกต้อง): " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}