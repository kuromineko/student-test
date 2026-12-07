using System;
using System.Windows;
using Microsoft.Data.Sqlite;
using StudentTest.Models;

namespace StudentTest.Views
{
    public partial class EditStudentWindow : Window
    {
        private string _dbPath;

        public EditStudentWindow(string dbPath, StudentModel selectedStudent)
        {
            InitializeComponent();
            _dbPath = dbPath;

            // เอาข้อมูลเดิมมาใส่ไว้ในช่องให้พร้อมแก้ไข
            TxtCitizenId.Text = selectedStudent.CitizenId; // <--- เพิ่มบรรทัดนี้
            TxtStudentId.Text = selectedStudent.StudentId;
            TxtStudentName.Text = selectedStudent.StudentName;
            CmbLevel.Text = selectedStudent.Level;
            TxtRoom.Text = selectedStudent.Room;
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtCitizenId.Text) ||
                string.IsNullOrWhiteSpace(TxtStudentName.Text) ||
                string.IsNullOrWhiteSpace(CmbLevel.Text) ||
                string.IsNullOrWhiteSpace(TxtRoom.Text))
            {
                MessageBox.Show("กรุณากรอกข้อมูลให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string newCitizenId = TxtCitizenId.Text.Trim();
            string id = TxtStudentId.Text.Trim();
            string newName = TxtStudentName.Text.Trim();
            string newLevel = CmbLevel.Text.Trim();
            string newRoom = TxtRoom.Text.Trim();

            if (newCitizenId.Length != 13 || !newCitizenId.All(char.IsDigit))
            {
                MessageBox.Show("กรุณากรอกเลขประจำตัวประชาชนเป็นตัวเลขให้ครบ 13 หลัก", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    // เพิ่ม CitizenId ในคำสั่ง UPDATE
                    string updateQuery = "UPDATE Students SET CitizenId = @citizenId, StudentName = @name, Level = @level, Room = @room WHERE StudentId = @id";

                    using (var command = new SqliteCommand(updateQuery, connection))
                    {
                        command.Parameters.AddWithValue("@citizenId", newCitizenId); // โยนค่าบัตร ปชช. ใหม่
                        command.Parameters.AddWithValue("@name", newName);
                        command.Parameters.AddWithValue("@level", newLevel);
                        command.Parameters.AddWithValue("@room", newRoom);
                        command.Parameters.AddWithValue("@id", id);
                        command.ExecuteNonQuery();
                    }
                }

                MessageBox.Show("อัปเดตข้อมูลนักเรียนเรียบร้อยแล้ว!", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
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