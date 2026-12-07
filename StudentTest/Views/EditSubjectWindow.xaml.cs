using System;
using System.Windows;
using Microsoft.Data.Sqlite;
using StudentTest.Models;

namespace StudentTest.Views
{
    public partial class EditSubjectWindow : Window
    {
        private string _dbPath;

        // รับค่า dbPath และ ข้อมูลวิชาที่ถูกเลือก (selectedSubject) มาจากหน้าหลัก
        public EditSubjectWindow(string dbPath, SubjectModel selectedSubject)
        {
            InitializeComponent();
            _dbPath = dbPath;

            // เอาข้อมูลเก่ามาแสดงในช่องต่างๆ
            TxtSubjectCode.Text = selectedSubject.SubjectCode;
            TxtSubjectName.Text = selectedSubject.SubjectName;
            CmbLevel.Text = selectedSubject.Level;
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            // ดักจับการกรอกข้อมูลให้ครบถ้วน
            if (string.IsNullOrWhiteSpace(TxtSubjectName.Text) || string.IsNullOrWhiteSpace(CmbLevel.Text))
            {
                MessageBox.Show("กรุณากรอกชื่อวิชา และ ระดับชั้น ให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string code = TxtSubjectCode.Text.Trim(); // รหัสวิชาเดิม (เอาไว้ใช้อ้างอิงตอนอัปเดต)
            string newName = TxtSubjectName.Text.Trim();
            string newLevel = CmbLevel.Text.Trim();

            try
            {
                // บันทึกการแก้ไขลง SQLite
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    // คำสั่ง UPDATE เพื่อแก้ไขข้อมูลเฉพาะวิชาที่มีรหัสตรงกัน
                    string updateQuery = "UPDATE Subjects SET SubjectName = @name, Level = @level WHERE SubjectCode = @code";

                    using (var command = new SqliteCommand(updateQuery, connection))
                    {
                        command.Parameters.AddWithValue("@name", newName);
                        command.Parameters.AddWithValue("@level", newLevel);
                        command.Parameters.AddWithValue("@code", code);

                        command.ExecuteNonQuery();
                    }
                }

                MessageBox.Show("อัปเดตข้อมูลรายวิชาเรียบร้อยแล้ว!", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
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