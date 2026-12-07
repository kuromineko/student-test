using System;
using System.Windows;
using Microsoft.Data.Sqlite;
using StudentTest.Models;
using StudentTest.Services;

namespace StudentTest.Views
{
    public partial class EditTeacherWindow : Window
    {
        private readonly string _dbPath;

        public EditTeacherWindow(string dbPath, TeacherModel selectedTeacher)
        {
            InitializeComponent();
            _dbPath = dbPath;

            TxtTeacherId.Text = selectedTeacher.TeacherId;
            TxtTeacherName.Text = selectedTeacher.TeacherName;
            TxtPassword.Text = string.Empty; // เว้นว่างไว้ หากไม่เปลี่ยนรหัสผ่าน
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtTeacherName.Text))
            {
                MessageBox.Show("กรุณากรอกชื่อ-นามสกุลให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string code = TxtTeacherId.Text.Trim();
            string newName = TxtTeacherName.Text.Trim();
            string newPassword = TxtPassword.Text.Trim();

            string[] nameParts = newName.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
            string firstName = nameParts.Length > 0 ? nameParts[0] : string.Empty;
            string lastName = nameParts.Length > 1 ? nameParts[1] : string.Empty;

            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    SchoolDatabaseService.EnsureSchema(connection);

                    string updateQuery = string.IsNullOrEmpty(newPassword)
                        ? "UPDATE Teachers SET FirstName = @fname, LastName = @lname WHERE TeacherCode = @code"
                        : "UPDATE Teachers SET FirstName = @fname, LastName = @lname, Password = @password WHERE TeacherCode = @code";

                    using (var command = new SqliteCommand(updateQuery, connection))
                    {
                        command.Parameters.AddWithValue("@fname", firstName);
                        command.Parameters.AddWithValue("@lname", lastName);
                        if (!string.IsNullOrEmpty(newPassword))
                        {
                            command.Parameters.AddWithValue("@password", PasswordHasher.HashPassword(newPassword));
                        }
                        command.Parameters.AddWithValue("@code", code);

                        int affected = command.ExecuteNonQuery();
                        if (affected == 0)
                        {
                            MessageBox.Show("ไม่พบข้อมูลครูที่ต้องการแก้ไขในฐานข้อมูล", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }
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