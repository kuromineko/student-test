using System;
using System.Windows;
using Microsoft.Data.Sqlite;

namespace StudentTest.Views
{
    public partial class AddTeacherWindow : Window
    {
        private string _dbPath;

        public AddTeacherWindow(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;

            // สร้างรหัสผ่านเริ่มต้นให้สุ่มง่ายๆ เผื่อแอดมินขี้เกียจพิมพ์ (เช่น 1234)
            TxtPassword.Text = "1234";
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtTeacherId.Text) || string.IsNullOrWhiteSpace(TxtTeacherName.Text) || string.IsNullOrWhiteSpace(TxtPassword.Text))
            {
                MessageBox.Show("กรุณากรอกข้อมูลให้ครบทุกช่อง", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // รับค่าจากหน้าจอ
            string code = TxtTeacherId.Text.Trim();
            string fullName = TxtTeacherName.Text.Trim();
            string password = TxtPassword.Text.Trim();

            // 🌟 พระเอกของเรา: แยกชื่อและนามสกุลด้วยช่องว่าง
            string[] nameParts = fullName.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
            string firstName = nameParts.Length > 0 ? nameParts[0] : "";
            string lastName = nameParts.Length > 1 ? nameParts[1] : ""; // ถ้าพิมพ์แค่ชื่อ ไม่เว้นวรรคนามสกุล ก็จะว่างไว้

            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();

                    // 🌟 เปลี่ยนคำสั่ง SQL ให้ตรงกับชื่อคอลัมน์ในฐานข้อมูลเป๊ะๆ
                    string insertQuery = @"
                        INSERT INTO Teachers (TeacherCode, FirstName, LastName, Password) 
                        VALUES (@code, @fname, @lname, @password)";

                    using (var command = new SqliteCommand(insertQuery, connection))
                    {
                        command.Parameters.AddWithValue("@code", code);
                        command.Parameters.AddWithValue("@fname", firstName);
                        command.Parameters.AddWithValue("@lname", lastName);
                        command.Parameters.AddWithValue("@password", password);
                        command.ExecuteNonQuery();
                    }
                }

                MessageBox.Show("บันทึกข้อมูลครูเรียบร้อยแล้ว!", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
                this.DialogResult = true;
                this.Close();
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                MessageBox.Show($"รหัสประจำตัว '{code}' มีอยู่ในระบบแล้ว!", "ข้อมูลซ้ำ", MessageBoxButton.OK, MessageBoxImage.Warning);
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