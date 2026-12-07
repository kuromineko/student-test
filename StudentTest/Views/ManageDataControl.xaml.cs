using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using StudentTest.Models;
using StudentTest.Services;

namespace StudentTest.Views
{
    public partial class ManageDataControl : UserControl
    {
        private readonly string _dbPath;

        public ManageDataControl(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;

            InitializeDatabase();

            LoadSubjects();
            LoadTeachers();
            LoadStudents();
        }

        private void InitializeDatabase()
        {
            SchoolDatabaseService.EnsureSchema(_dbPath);
        }

        private void LoadSubjects()
        {
            List<SubjectModel> subjects = new List<SubjectModel>();

            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                string query = "SELECT SubjectCode, SubjectName, Level FROM Subjects ORDER BY SubjectCode";
                using (var command = new SqliteCommand(query, connection))
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        subjects.Add(new SubjectModel
                        {
                            SubjectCode = reader["SubjectCode"]?.ToString() ?? string.Empty,
                            SubjectName = reader["SubjectName"]?.ToString() ?? string.Empty,
                            Level = reader["Level"]?.ToString() ?? string.Empty
                        });
                    }
                }
            }

            DgSubjects.ItemsSource = subjects;
        }

        private void LoadTeachers()
        {
            List<TeacherModel> teachers = new List<TeacherModel>();

            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                string query = @"SELECT TeacherCode,
                                        TRIM(COALESCE(FirstName, '') || ' ' || COALESCE(LastName, '')) AS TeacherName,
                                        Password
                                 FROM Teachers
                                 ORDER BY TeacherCode";
                using (var command = new SqliteCommand(query, connection))
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        teachers.Add(new TeacherModel
                        {
                            TeacherId = reader["TeacherCode"]?.ToString() ?? string.Empty,
                            TeacherName = reader["TeacherName"]?.ToString() ?? string.Empty,
                            Password = reader["Password"]?.ToString() ?? string.Empty
                        });
                    }
                }
            }

            DgTeachers.ItemsSource = teachers;
        }

        private void LoadStudents()
        {
            List<StudentModel> students = new List<StudentModel>();

            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                string query = "SELECT CitizenId, StudentId, StudentName, Level, Room FROM Students ORDER BY Level, Room, StudentId";
                using (var command = new SqliteCommand(query, connection))
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        students.Add(new StudentModel
                        {
                            CitizenId = reader["CitizenId"]?.ToString() ?? string.Empty,
                            StudentId = reader["StudentId"]?.ToString() ?? string.Empty,
                            StudentName = reader["StudentName"]?.ToString() ?? string.Empty,
                            Level = reader["Level"]?.ToString() ?? string.Empty,
                            Room = reader["Room"]?.ToString() ?? string.Empty
                        });
                    }
                }
            }

            DgStudents.ItemsSource = students;
        }

        private void BtnAddSubject_Click(object sender, RoutedEventArgs e)
        {
            AddSubjectWindow addWindow = new AddSubjectWindow(_dbPath)
            {
                Owner = Window.GetWindow(this)
            };

            if (addWindow.ShowDialog() == true)
            {
                LoadSubjects();
            }
        }

        private void BtnDeleteSubject_Click(object sender, RoutedEventArgs e)
        {
            if (DgSubjects.SelectedItem is SubjectModel selectedSubject)
            {
                MessageBoxResult ask = MessageBox.Show(
                    $"คุณต้องการลบรายวิชา '{selectedSubject.SubjectCode} - {selectedSubject.SubjectName}' ออกจากระบบใช่หรือไม่?\n\n*การกระทำนี้ไม่สามารถกู้คืนได้",
                    "ยืนยันการลบข้อมูล", MessageBoxButton.YesNo, MessageBoxImage.Warning);

                if (ask == MessageBoxResult.Yes)
                {
                    try
                    {
                        using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                        {
                            connection.Open();
                            string deleteQuery = "DELETE FROM Subjects WHERE SubjectCode = @code";
                            using (var command = new SqliteCommand(deleteQuery, connection))
                            {
                                command.Parameters.AddWithValue("@code", selectedSubject.SubjectCode);
                                command.ExecuteNonQuery();
                            }
                        }

                        LoadSubjects();
                        MessageBox.Show("ลบข้อมูลสำเร็จ", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("เกิดข้อผิดพลาดในการลบข้อมูล: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
            else
            {
                MessageBox.Show("กรุณาคลิกเลือกรายวิชาในตารางที่ต้องการลบก่อนครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnEditSubject_Click(object sender, RoutedEventArgs e)
        {
            if (DgSubjects.SelectedItem is SubjectModel selectedSubject)
            {
                EditSubjectWindow editWindow = new EditSubjectWindow(_dbPath, selectedSubject)
                {
                    Owner = Window.GetWindow(this)
                };

                if (editWindow.ShowDialog() == true)
                {
                    LoadSubjects();
                }
            }
            else
            {
                MessageBox.Show("กรุณาคลิกเลือกรายวิชาในตารางที่ต้องการแก้ไขก่อนครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // ==========================================
        // ระบบจัดการข้อมูลครูผู้สอน
        // ==========================================
        private void BtnAddTeacher_Click(object sender, RoutedEventArgs e)
        {
            AddTeacherWindow addWindow = new AddTeacherWindow(_dbPath)
            {
                Owner = Window.GetWindow(this)
            };

            if (addWindow.ShowDialog() == true)
            {
                LoadTeachers();
            }
        }

        private void BtnEditTeacher_Click(object sender, RoutedEventArgs e)
        {
            if (DgTeachers.SelectedItem is TeacherModel selectedTeacher)
            {
                EditTeacherWindow editWindow = new EditTeacherWindow(_dbPath, selectedTeacher)
                {
                    Owner = Window.GetWindow(this)
                };

                if (editWindow.ShowDialog() == true)
                {
                    LoadTeachers();
                }
            }
            else
            {
                MessageBox.Show("กรุณาคลิกเลือกชื่อครูในตารางที่ต้องการแก้ไขก่อนครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnDeleteTeacher_Click(object sender, RoutedEventArgs e)
        {
            if (DgTeachers.SelectedItem is TeacherModel selectedTeacher)
            {
                MessageBoxResult ask = MessageBox.Show(
                    $"คุณต้องการลบข้อมูลครู '{selectedTeacher.TeacherName}' ({selectedTeacher.TeacherId}) ใช่หรือไม่?",
                    "ยืนยันการลบ", MessageBoxButton.YesNo, MessageBoxImage.Warning);

                if (ask == MessageBoxResult.Yes)
                {
                    try
                    {
                        using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                        {
                            connection.Open();
                            string deleteQuery = "DELETE FROM Teachers WHERE TeacherCode = @code";
                            using (var command = new SqliteCommand(deleteQuery, connection))
                            {
                                command.Parameters.AddWithValue("@code", selectedTeacher.TeacherId);
                                command.ExecuteNonQuery();
                            }
                        }

                        LoadTeachers();
                        MessageBox.Show("ลบข้อมูลครูสำเร็จ", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("เกิดข้อผิดพลาดในการลบ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
            else
            {
                MessageBox.Show("กรุณาคลิกเลือกชื่อครูในตารางที่ต้องการลบก่อนครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // ==========================================
        // ระบบจัดการข้อมูลนักเรียน
        // ==========================================
        private void BtnAddStudent_Click(object sender, RoutedEventArgs e)
        {
            AddStudentWindow addWindow = new AddStudentWindow(_dbPath)
            {
                Owner = Window.GetWindow(this)
            };

            if (addWindow.ShowDialog() == true)
            {
                LoadStudents();
            }
        }

        private void BtnEditStudent_Click(object sender, RoutedEventArgs e)
        {
            if (DgStudents.SelectedItem is StudentModel selectedStudent)
            {
                EditStudentWindow editWindow = new EditStudentWindow(_dbPath, selectedStudent)
                {
                    Owner = Window.GetWindow(this)
                };

                if (editWindow.ShowDialog() == true)
                {
                    LoadStudents();
                }
            }
            else
            {
                MessageBox.Show("กรุณาคลิกเลือกชื่อนักเรียนในตารางที่ต้องการแก้ไขก่อนครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnDeleteStudent_Click(object sender, RoutedEventArgs e)
        {
            if (DgStudents.SelectedItem is StudentModel selectedStudent)
            {
                MessageBoxResult ask = MessageBox.Show(
                    $"คุณต้องการลบข้อมูลนักเรียน '{selectedStudent.StudentName}' ใช่หรือไม่?",
                    "ยืนยันการลบ", MessageBoxButton.YesNo, MessageBoxImage.Warning);

                if (ask == MessageBoxResult.Yes)
                {
                    try
                    {
                        using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                        {
                            connection.Open();
                            string deleteQuery = "DELETE FROM Students WHERE StudentId = @id";
                            using (var command = new SqliteCommand(deleteQuery, connection))
                            {
                                command.Parameters.AddWithValue("@id", selectedStudent.StudentId);
                                command.ExecuteNonQuery();
                            }
                        }

                        LoadStudents();
                        MessageBox.Show("ลบข้อมูลนักเรียนสำเร็จ", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("เกิดข้อผิดพลาดในการลบ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
            else
            {
                MessageBox.Show("กรุณาคลิกเลือกชื่อนักเรียนในตารางที่ต้องการลบก่อนครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // ==========================================
        // ระบบ Excel - ข้อมูลนักเรียน
        // ==========================================
        private void BtnTemplateStudent_Click(object sender, RoutedEventArgs e)
        {
            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                Filter = "Excel Files|*.xlsx",
                FileName = "Template_Students.xlsx",
                Title = "บันทึกไฟล์เทมเพลตข้อมูลนักเรียน"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                using (var workbook = new XLWorkbook())
                {
                    var worksheet = workbook.Worksheets.Add("Students");

                    worksheet.Cell(1, 1).Value = "เลขบัตร ปชช.";
                    worksheet.Cell(1, 2).Value = "รหัสนักเรียน";
                    worksheet.Cell(1, 3).Value = "ชื่อ-นามสกุล";
                    worksheet.Cell(1, 4).Value = "ระดับชั้น";
                    worksheet.Cell(1, 5).Value = "ห้อง";

                    worksheet.Cell(2, 1).Value = "1234567890123";
                    worksheet.Cell(2, 2).Value = "66001";
                    worksheet.Cell(2, 3).Value = "นายสมชาย ตัวอย่าง";
                    worksheet.Cell(2, 4).Value = "ม.1";
                    worksheet.Cell(2, 5).Value = "1";

                    var header = worksheet.Range("A1:E1");
                    header.Style.Font.Bold = true;
                    header.Style.Fill.BackgroundColor = XLColor.LightGray;
                    worksheet.Columns().AdjustToContents();

                    workbook.SaveAs(saveFileDialog.FileName);
                }

                MessageBox.Show("ดาวน์โหลดไฟล์เทมเพลตสำเร็จ! สามารถนำไฟล์ไปกรอกข้อมูลแล้วอัปโหลดกลับเข้ามาได้เลยครับ", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void BtnImportStudent_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Filter = "Excel Files|*.xlsx",
                Title = "เลือกไฟล์ Excel ข้อมูลนักเรียน"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                try
                {
                    int successCount = 0;
                    int failCount = 0;

                    using (var workbook = new XLWorkbook(openFileDialog.FileName))
                    {
                        var worksheet = workbook.Worksheet(1);
                        var rangeUsed = worksheet.RangeUsed();
                        if (rangeUsed == null)
                        {
                            MessageBox.Show("ไม่พบข้อมูลในไฟล์ Excel ที่เลือก", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }

                        var rows = rangeUsed.RowsUsed().Skip(1);

                        using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                        {
                            connection.Open();
                            foreach (var row in rows)
                            {
                                string citizenId = row.Cell(1).GetString().Trim();
                                string studentId = row.Cell(2).GetString().Trim();
                                string name = row.Cell(3).GetString().Trim();
                                string level = row.Cell(4).GetString().Trim();
                                string room = row.Cell(5).GetString().Trim();

                                if (string.IsNullOrEmpty(studentId) || string.IsNullOrEmpty(name)) continue;

                                try
                                {
                                    string insertQuery = "INSERT INTO Students (CitizenId, StudentId, StudentName, Level, Room) VALUES (@citizenId, @id, @name, @level, @room)";
                                    using (var command = new SqliteCommand(insertQuery, connection))
                                    {
                                        command.Parameters.AddWithValue("@citizenId", citizenId);
                                        command.Parameters.AddWithValue("@id", studentId);
                                        command.Parameters.AddWithValue("@name", name);
                                        command.Parameters.AddWithValue("@level", level);
                                        command.Parameters.AddWithValue("@room", room);
                                        command.ExecuteNonQuery();
                                        successCount++;
                                    }
                                }
                                catch
                                {
                                    failCount++;
                                }
                            }
                        }
                    }

                    LoadStudents();
                    MessageBox.Show($"อัปโหลดข้อมูลเสร็จสิ้น!\n- สำเร็จ: {successCount} รายการ\n- ข้ามข้อมูลซ้ำ/ผิดพลาด: {failCount} รายการ", "สรุปผลการนำเข้า", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("ไม่สามารถอ่านไฟล์ Excel ได้ (ไฟล์อาจถูกเปิดค้างไว้ที่อื่น): \n" + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        // ==========================================
        // ระบบ Excel - ข้อมูลรายวิชา
        // ==========================================
        private void BtnTemplateSubject_Click(object sender, RoutedEventArgs e)
        {
            SaveFileDialog saveFileDialog = new SaveFileDialog { Filter = "Excel Files|*.xlsx", FileName = "Template_Subjects.xlsx", Title = "บันทึกเทมเพลตรายวิชา" };
            if (saveFileDialog.ShowDialog() == true)
            {
                using (var workbook = new XLWorkbook())
                {
                    var worksheet = workbook.Worksheets.Add("Subjects");
                    worksheet.Cell(1, 1).Value = "รหัสวิชา";
                    worksheet.Cell(1, 2).Value = "ชื่อวิชา";
                    worksheet.Cell(1, 3).Value = "ระดับชั้น";
                    worksheet.Cell(2, 1).Value = "ว31101";
                    worksheet.Cell(2, 2).Value = "วิทยาศาสตร์พื้นฐาน";
                    worksheet.Cell(2, 3).Value = "ม.4";

                    var header = worksheet.Range("A1:C1");
                    header.Style.Font.Bold = true;
                    header.Style.Fill.BackgroundColor = XLColor.LightGray;
                    worksheet.Columns().AdjustToContents();
                    workbook.SaveAs(saveFileDialog.FileName);
                }
                MessageBox.Show("ดาวน์โหลดไฟล์เทมเพลตวิชาสำเร็จ!", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void BtnImportSubject_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog { Filter = "Excel Files|*.xlsx", Title = "เลือกไฟล์ Excel รายวิชา" };
            if (openFileDialog.ShowDialog() == true)
            {
                try
                {
                    int successCount = 0, failCount = 0;
                    using (var workbook = new XLWorkbook(openFileDialog.FileName))
                    {
                        var worksheet = workbook.Worksheet(1);
                        var rangeUsed = worksheet.RangeUsed();
                        if (rangeUsed == null)
                        {
                            MessageBox.Show("ไม่พบข้อมูลในไฟล์ Excel ที่เลือก", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }

                        var rows = rangeUsed.RowsUsed().Skip(1);
                        using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                        {
                            connection.Open();
                            foreach (var row in rows)
                            {
                                string code = row.Cell(1).GetString().Trim();
                                string name = row.Cell(2).GetString().Trim();
                                string level = row.Cell(3).GetString().Trim();
                                if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(name)) continue;

                                try
                                {
                                    using (var command = new SqliteCommand("INSERT INTO Subjects (SubjectCode, SubjectName, Level) VALUES (@code, @name, @level)", connection))
                                    {
                                        command.Parameters.AddWithValue("@code", code);
                                        command.Parameters.AddWithValue("@name", name);
                                        command.Parameters.AddWithValue("@level", level);
                                        command.ExecuteNonQuery();
                                        successCount++;
                                    }
                                }
                                catch { failCount++; }
                            }
                        }
                    }

                    LoadSubjects();
                    MessageBox.Show($"อัปโหลดสำเร็จ: {successCount} รายการ\nข้ามข้อมูลซ้ำ: {failCount} รายการ", "สรุป", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex) { MessageBox.Show("Error: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error); }
            }
        }

        // ==========================================
        // ระบบ Excel - ข้อมูลครูผู้สอน
        // ==========================================
        private void BtnTemplateTeacher_Click(object sender, RoutedEventArgs e)
        {
            SaveFileDialog saveFileDialog = new SaveFileDialog { Filter = "Excel Files|*.xlsx", FileName = "Template_Teachers.xlsx", Title = "บันทึกเทมเพลตครูผู้สอน" };
            if (saveFileDialog.ShowDialog() == true)
            {
                using (var workbook = new XLWorkbook())
                {
                    var worksheet = workbook.Worksheets.Add("Teachers");
                    worksheet.Cell(1, 1).Value = "รหัสประจำตัว (Username)";
                    worksheet.Cell(1, 2).Value = "ชื่อ-นามสกุล";
                    worksheet.Cell(1, 3).Value = "รหัสผ่านเริ่มต้น";
                    worksheet.Cell(2, 1).Value = "T001";
                    worksheet.Cell(2, 2).Value = "ครูใจดี มีเวลาให้";
                    worksheet.Cell(2, 3).Value = "1234";

                    var header = worksheet.Range("A1:C1");
                    header.Style.Font.Bold = true;
                    header.Style.Fill.BackgroundColor = XLColor.LightGray;
                    worksheet.Columns().AdjustToContents();
                    workbook.SaveAs(saveFileDialog.FileName);
                }
                MessageBox.Show("ดาวน์โหลดไฟล์เทมเพลตครูสำเร็จ!", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void BtnImportTeacher_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog { Filter = "Excel Files|*.xlsx", Title = "เลือกไฟล์ Excel ครูผู้สอน" };
            if (openFileDialog.ShowDialog() == true)
            {
                try
                {
                    int successCount = 0, failCount = 0;
                    using (var workbook = new XLWorkbook(openFileDialog.FileName))
                    {
                        var worksheet = workbook.Worksheet(1);
                        var rangeUsed = worksheet.RangeUsed();
                        if (rangeUsed == null)
                        {
                            MessageBox.Show("ไม่พบข้อมูลในไฟล์ Excel ที่เลือก", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }

                        var rows = rangeUsed.RowsUsed().Skip(1);
                        using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                        {
                            connection.Open();
                            foreach (var row in rows)
                            {
                                string code = row.Cell(1).GetString().Trim();
                                string fullName = row.Cell(2).GetString().Trim();
                                string pwd = row.Cell(3).GetString().Trim();

                                if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(fullName)) continue;
                                if (string.IsNullOrEmpty(pwd)) pwd = "1234";

                                string[] nameParts = fullName.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
                                string firstName = nameParts.Length > 0 ? nameParts[0] : string.Empty;
                                string lastName = nameParts.Length > 1 ? nameParts[1] : string.Empty;

                                try
                                {
                                    using (var command = new SqliteCommand("INSERT INTO Teachers (TeacherCode, FirstName, LastName, Password) VALUES (@code, @fname, @lname, @pwd)", connection))
                                    {
                                        command.Parameters.AddWithValue("@code", code);
                                        command.Parameters.AddWithValue("@fname", firstName);
                                        command.Parameters.AddWithValue("@lname", lastName);
                                        command.Parameters.AddWithValue("@pwd", PasswordHasher.HashPassword(pwd));
                                        command.ExecuteNonQuery();
                                        successCount++;
                                    }
                                }
                                catch { failCount++; }
                            }
                        }
                    }

                    LoadTeachers();
                    MessageBox.Show($"อัปโหลดข้อมูลครูสำเร็จ: {successCount} รายการ\nข้ามข้อมูลซ้ำหรือผิดพลาด: {failCount} รายการ", "สรุป", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex) { MessageBox.Show("Error: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error); }
            }
        }
    }
}