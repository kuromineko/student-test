using System;
using System.IO;
using System.Windows;
using Microsoft.Data.Sqlite;

namespace StudentTest.Views
{
    public partial class LoginWindow : Window
    {
        private string _dbPath;

        public LoginWindow(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;
        }

        private void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            string inputUser = TxtUsername.Text;
            string inputPass = TxtPassword.Password;

            // 🌟 1. เปลี่ยนมาใช้ตัวแปร _dbPath ที่รับค่ามาจากหน้าแรกแล้ว!
            string currentDbPath = _dbPath;

            bool isLoginSuccess = false;
            string userRole = string.Empty;

            try
            {
                using (var connection = new SqliteConnection($"Data Source={currentDbPath}"))
                {
                    connection.Open();

                    // 🌟 2. สั่งค้นหา Username และ Password ในตาราง Users
                    string query = "SELECT Role FROM Users WHERE Username = @user AND Password = @pass";

                    using (var command = new SqliteCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@user", inputUser);
                        command.Parameters.AddWithValue("@pass", inputPass);

                        object result = command.ExecuteScalar();

                        if (result != null)
                        {
                            isLoginSuccess = true;
                            userRole = result.ToString(); // จะได้ค่า 'SchoolAdmin' กลับมา
                        }
                    }
                }

                // 🌟 3. ตรวจสอบผลลัพธ์
                if (isLoginSuccess)
                {
                    MessageBox.Show($"เข้าสู่ระบบสำเร็จ! สถานะ: {userRole}", "ยินดีต้อนรับ", MessageBoxButton.OK, MessageBoxImage.Information);

                    // เรียกฟังก์ชันเปิดหน้าต่างพร้อมส่ง Role และชื่อไป
                    OpenMainWindow(userRole, inputUser);
                }
                else
                {
                    MessageBox.Show("Username หรือ Password ไม่ถูกต้อง!", "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"เกิดข้อผิดพลาดในการเชื่อมต่อฐานข้อมูล: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ฟังก์ชันสำหรับเปิดพื้นที่ทำงาน
        private void OpenMainWindow(string role, string name)
        {
            // 🌟 แก้ไขเงื่อนไขให้เช็คเป็นคำว่า SchoolAdmin (ตามที่เราสร้างไว้ในฐานข้อมูล)
            if (role == "SchoolAdmin")
            {
                // เรียกใช้หน้า Dashboard ของเดิมของคุณ (พร้อมส่งที่อยู่ไฟล์ฐานข้อมูลไปให้)
                SchoolAdminDashboardWindow dashboard = new SchoolAdminDashboardWindow(_dbPath);
                dashboard.Show();
            }
            // (เดี๋ยวส่วนของครูเราค่อยมาทำเพิ่มครับ)

            // ปิดหน้าต่าง Login
            this.Close();
        }
    }
}