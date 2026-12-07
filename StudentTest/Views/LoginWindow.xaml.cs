using System;
using System.Windows;
using Microsoft.Data.Sqlite;
using StudentTest.Services;

namespace StudentTest.Views
{
    public partial class LoginWindow : Window
    {
        private readonly string _dbPath;

        public string AuthenticatedRole { get; private set; } = string.Empty;
        public string AuthenticatedUsername { get; private set; } = string.Empty;

        public LoginWindow(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;
        }

        private void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            TxtError.Visibility = Visibility.Collapsed;

            string inputUser = TxtUsername.Text.Trim();
            string inputPass = TxtPassword.Password;

            if (string.IsNullOrWhiteSpace(inputUser) || string.IsNullOrWhiteSpace(inputPass))
            {
                TxtError.Text = "กรุณากรอก Username และ Password ให้ครบถ้วน";
                TxtError.Visibility = Visibility.Visible;
                return;
            }

            try
            {
                using var connection = new SqliteConnection($"Data Source={_dbPath}");
                connection.Open();
                SchoolDatabaseService.EnsureSchema(connection);

                string query = "SELECT UserId, Password, Role FROM Users WHERE Username = @user";
                using var command = new SqliteCommand(query, connection);
                command.Parameters.AddWithValue("@user", inputUser);

                long matchedUserId = -1;
                string? storedPassword = null;
                string? matchedRole = null;

                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        string? dbPass = reader["Password"]?.ToString();
                        if (PasswordHasher.VerifyPassword(inputPass, dbPass))
                        {
                            matchedUserId = Convert.ToInt64(reader["UserId"]);
                            storedPassword = dbPass;
                            matchedRole = reader["Role"]?.ToString();
                            break;
                        }
                    }
                }

                if (matchedUserId >= 0 && !string.IsNullOrEmpty(matchedRole))
                {
                    // อัปเกรดรหัสผ่าน plain text เก่าให้เป็น PBKDF2 hash อัตโนมัติ
                    if (!PasswordHasher.IsHashed(storedPassword))
                    {
                        using var upgradeCmd = new SqliteCommand("UPDATE Users SET Password = @hash WHERE UserId = @id", connection);
                        upgradeCmd.Parameters.AddWithValue("@hash", PasswordHasher.HashPassword(inputPass));
                        upgradeCmd.Parameters.AddWithValue("@id", matchedUserId);
                        upgradeCmd.ExecuteNonQuery();
                    }

                    AuthenticatedRole = matchedRole;
                    AuthenticatedUsername = inputUser;

                    MessageBox.Show($"เข้าสู่ระบบสำเร็จ! สถานะ: {matchedRole}", "ยินดีต้อนรับ", MessageBoxButton.OK, MessageBoxImage.Information);
                    this.DialogResult = true;
                    this.Close();
                }
                else
                {
                    TxtError.Text = "Username หรือ Password ไม่ถูกต้อง!";
                    TxtError.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"เกิดข้อผิดพลาดในการเชื่อมต่อฐานข้อมูล: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}