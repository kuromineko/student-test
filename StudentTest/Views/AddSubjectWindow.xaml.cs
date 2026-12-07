using System;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;

namespace StudentTest.Views
{
    public partial class AddSubjectWindow : Window
    {
        private string _dbPath;

        public AddSubjectWindow(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;

            // ตั้งค่าเริ่มต้นให้ ComboBox เลือกอันแรกเสมอ
            CmbLevel.SelectedIndex = 0;
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            // 1. ตรวจสอบว่ากรอกข้อมูลครบหรือไม่ (วางเงื่อนไขใหม่ทับตรงนี้เลยครับ)
            if (string.IsNullOrWhiteSpace(TxtSubjectCode.Text) || string.IsNullOrWhiteSpace(TxtSubjectName.Text) || string.IsNullOrWhiteSpace(CmbLevel.Text))
            {
                MessageBox.Show("กรุณากรอกข้อมูล รหัสวิชา, ชื่อวิชา และ ระดับชั้น ให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return; // ถ้าข้อมูลไม่ครบ ให้เด้งออกจากการทำงานทันที จะได้ไม่พังตอนเซฟลงฐานข้อมูล
            }

            // 2. ถ้าด่านแรกผ่าน (ข้อมูลครบ) ก็มาดึงข้อความเตรียมเซฟ
            string code = TxtSubjectCode.Text.Trim();
            string name = TxtSubjectName.Text.Trim();
            string level = CmbLevel.Text.Trim(); // อ่านค่าจากช่องพิมพ์ตรงๆ

            try
            {
                // 2. บันทึกข้อมูลลง SQLite
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string insertQuery = "INSERT INTO Subjects (SubjectCode, SubjectName, Level) VALUES (@code, @name, @level)";

                    using (var command = new SqliteCommand(insertQuery, connection))
                    {
                        command.Parameters.AddWithValue("@code", code);
                        command.Parameters.AddWithValue("@name", name);
                        command.Parameters.AddWithValue("@level", level);

                        command.ExecuteNonQuery();
                    }
                }

                MessageBox.Show("บันทึกข้อมูลรายวิชาเรียบร้อยแล้ว!", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);

                // ส่งค่ากลับไปบอกหน้าหลักว่าบันทึกสำเร็จ (เพื่อให้หน้าหลักรีเฟรชตาราง)
                this.DialogResult = true;
                this.Close();
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19) // Error Code 19 คือ Constraint Violation (ข้อมูลซ้ำ)
            {
                MessageBox.Show($"รหัสวิชา '{code}' มีอยู่ในระบบแล้ว กรุณาใช้รหัสอื่น", "ข้อมูลซ้ำ", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการบันทึกข้อมูล: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}