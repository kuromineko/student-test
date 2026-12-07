using System;
using System.Windows;
using Microsoft.Win32;
using Microsoft.Data.Sqlite;

namespace StudentTest.Views
{
    public partial class TeacherLoginWindow : Window
    {
        private string _selectedDbPath = "";

        public TeacherLoginWindow()
        {
            InitializeComponent();
        }

        // ==========================================
        // 1. ปุ่มค้นหาไฟล์ฐานข้อมูลที่แอดมินให้มา
        // ==========================================
        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog();
            openFileDialog.Filter = "StudentTest Database (*.STDB)|*.STDB";
            openFileDialog.Title = "เลือกไฟล์ข้อมูลรายวิชาของคุณ";

            if (openFileDialog.ShowDialog() == true)
            {
                _selectedDbPath = openFileDialog.FileName;
                TxtDbPath.Text = _selectedDbPath; // แสดง path ในช่อง Textbox
            }
        }

        // ==========================================
        // 2. ปุ่มเข้าสู่ระบบ (เวอร์ชันค้นหาแม่นยำ)
        // ==========================================
        private void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            string username = TxtUsername.Text.Trim();
            string password = TxtPassword.Password.Trim();

            // เช็คว่าเลือกไฟล์หรือยัง
            if (string.IsNullOrEmpty(_selectedDbPath))
            {
                MessageBox.Show("กรุณาเลือกไฟล์ข้อมูลรายวิชา (.STDB) ก่อนครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // เช็คว่ากรอกข้อมูลครบไหม
            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("กรุณากรอกรหัสประจำตัวและรหัสผ่านให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                using (var connection = new SqliteConnection($"Data Source={_selectedDbPath}"))
                {
                    connection.Open();
                    // 🌟 อัปเกรดคำสั่ง: ให้ค้นหาจากทั้งช่อง TeacherId และ TeacherCode เผื่อไว้เลย
                    string query = "SELECT * FROM Teachers WHERE (TeacherId = @user OR TeacherCode = @user) AND Password = @pass";

                    using (var command = new SqliteCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@user", username);
                        command.Parameters.AddWithValue("@pass", password);

                        using (var reader = command.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                // ค้นหาชื่อครู (ใช้ Try-Catch ครอบไว้รองรับฐานข้อมูลทุกเวอร์ชัน)
                                string teacherName = "";
                                try { teacherName = $"{reader["FirstName"]} {reader["LastName"]}".Trim(); }
                                catch { teacherName = reader["TeacherName"].ToString(); }

                                if (string.IsNullOrWhiteSpace(teacherName)) teacherName = "คุณครู";

                                // เมื่อล็อกอินผ่าน ให้เปิดหน้า Dashboard ครู (ส่งทั้ง dbPath, username และชื่อครู)
                                TeacherDashboardWindow dashboard = new TeacherDashboardWindow(_selectedDbPath, username, teacherName);
                                dashboard.Show();
                                this.Close();
                            }
                            else
                            {
                                MessageBox.Show("รหัสประจำตัว หรือ รหัสผ่านไม่ถูกต้องครับ\n(ลองเช็คดูว่าพิมพ์รหัสถูกไหม เช่น '1' หรือ 'T001')", "เข้าสู่ระบบล้มเหลว", MessageBoxButton.OK, MessageBoxImage.Error);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการอ่านไฟล์ (ไฟล์อาจไม่ถูกต้อง): " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}