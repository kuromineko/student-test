using System;
using System.Windows;
using Microsoft.Data.Sqlite;
using StudentTest.Models;

namespace StudentTest.Views
{
    public partial class EditTeacherWindow : Window
    {
        private string _dbPath;

        public EditTeacherWindow(string dbPath, TeacherModel selectedTeacher)
        {
            InitializeComponent();
            _dbPath = dbPath;

            // นำข้อมูลเดิมที่ถูกส่งมา แสดงลงในช่อง Text
            TxtTeacherId.Text = selectedTeacher.TeacherId;
            TxtTeacherName.Text = selectedTeacher.TeacherName;
            TxtPassword.Text = selectedTeacher.Password;
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            // เช็คว่าไม่ได้เผลอลบชื่อหรือรหัสผ่านจนว่างเปล่า
            if (string.IsNullOrWhiteSpace(TxtTeacherName.Text) || string.IsNullOrWhiteSpace(TxtPassword.Text))
            {
                MessageBox.Show("กรุณากรอกชื่อและรหัสผ่านให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string id = TxtTeacherId.Text.Trim(); // ใช้เป็นเงื่อนไขในการอัปเดต
            string newName = TxtTeacherName.Text.Trim();
            string newPassword = TxtPassword.Text.Trim();

            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string updateQuery = "UPDATE Teachers SET TeacherName = @name, Password = @password WHERE TeacherId = @id";

                    using (var command = new SqliteCommand(updateQuery, connection))
                    {
                        command.Parameters.AddWithValue("@name", newName);
                        command.Parameters.AddWithValue("@password", newPassword);
                        command.Parameters.AddWithValue("@id", id);

                        command.ExecuteNonQuery();
                    }
                }

                MessageBox.Show("อัปเดตข้อมูลครูเรียบร้อยแล้ว!", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
                this.DialogResult = true;
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการอัปเดตข้อมูล: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}