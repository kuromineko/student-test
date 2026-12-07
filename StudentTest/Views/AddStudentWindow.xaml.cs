using System;
using System.Windows;
using Microsoft.Data.Sqlite;

namespace StudentTest.Views
{
    public partial class AddStudentWindow : Window
    {
        private string _dbPath;

        public AddStudentWindow(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            // ดักจับว่ากรอกบัตร ปชช. หรือยัง
            if (string.IsNullOrWhiteSpace(TxtCitizenId.Text) ||
                string.IsNullOrWhiteSpace(TxtStudentId.Text) ||
                string.IsNullOrWhiteSpace(TxtStudentName.Text) ||
                string.IsNullOrWhiteSpace(CmbLevel.Text) ||
                string.IsNullOrWhiteSpace(TxtRoom.Text))
            {
                MessageBox.Show("กรุณากรอกข้อมูลนักเรียนให้ครบทุกช่อง", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string citizenId = TxtCitizenId.Text.Trim();
            string id = TxtStudentId.Text.Trim();
            string name = TxtStudentName.Text.Trim();
            string level = CmbLevel.Text.Trim();
            string room = TxtRoom.Text.Trim();

            if (citizenId.Length != 13 || !citizenId.All(char.IsDigit))
            {
                MessageBox.Show("กรุณากรอกเลขประจำตัวประชาชนเป็นตัวเลขให้ครบ 13 หลัก", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    // เพิ่ม CitizenId ในคำสั่ง INSERT
                    string insertQuery = "INSERT INTO Students (CitizenId, StudentId, StudentName, Level, Room) VALUES (@citizenId, @id, @name, @level, @room)";

                    using (var command = new SqliteCommand(insertQuery, connection))
                    {
                        command.Parameters.AddWithValue("@citizenId", citizenId); // โยนค่าบัตร ปชช.
                        command.Parameters.AddWithValue("@id", id);
                        command.Parameters.AddWithValue("@name", name);
                        command.Parameters.AddWithValue("@level", level);
                        command.Parameters.AddWithValue("@room", room);
                        command.ExecuteNonQuery();
                    }
                }

                MessageBox.Show("บันทึกข้อมูลนักเรียนเรียบร้อยแล้ว!", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
                this.DialogResult = true;
                this.Close();
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                MessageBox.Show($"รหัสนักเรียน '{id}' มีอยู่ในระบบแล้ว!", "ข้อมูลซ้ำ", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาด: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}