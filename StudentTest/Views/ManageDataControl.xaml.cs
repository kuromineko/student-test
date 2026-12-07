using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using StudentTest.Models;
using ClosedXML.Excel;
using Microsoft.Win32; // สำหรับเปิดหน้าต่าง เลือกไฟล์/บันทึกไฟล์

namespace StudentTest.Views
{
    public partial class ManageDataControl : UserControl
    {
        private string _dbPath;

        // แก้ไข Constructor ให้รับค่า path ของฐานข้อมูล
        public ManageDataControl(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;

            // 1. สร้างตารางล่วงหน้า (ถ้ายังไม่มี)
            InitializeDatabase();

            // 2. โหลดข้อมูลมาแสดงใน DataGrid
            LoadSubjects();
            LoadTeachers();
            LoadStudents();
        }

        private void InitializeDatabase()
        {
            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();

                // 1. สร้างตารางวิชา (ของคุณมีอยู่แล้ว)
                string createSubjectsTable = @"
                    CREATE TABLE IF NOT EXISTS Subjects (
                        SubjectCode TEXT PRIMARY KEY,
                        SubjectName TEXT NOT NULL,
                        Level TEXT NOT NULL
                    )";
                using (var command = new SqliteCommand(createSubjectsTable, connection))
                {
                    command.ExecuteNonQuery();
                }

                // 2. สร้างตารางครูผู้สอน (เพิ่มส่วนนี้เข้าไป)
                string createTeachersTable = @"
                    CREATE TABLE IF NOT EXISTS Teachers (
                        TeacherId TEXT PRIMARY KEY,
                        TeacherName TEXT NOT NULL,
                        Password TEXT NOT NULL
                    )";
                using (var command = new SqliteCommand(createTeachersTable, connection))
                {
                    command.ExecuteNonQuery();
                }
                // 3. สร้างตารางนักเรียน
                string createStudentsTable = @"
                    CREATE TABLE IF NOT EXISTS Students (
                        CitizenId TEXT,
                        StudentId TEXT PRIMARY KEY,
                        StudentName TEXT NOT NULL,
                        Level TEXT NOT NULL,
                        Room TEXT NOT NULL
                    )";
                using (var command = new SqliteCommand(createStudentsTable, connection))
                {
                    command.ExecuteNonQuery();
                }
            }
        }

        private void LoadSubjects()
        {
            List<SubjectModel> subjects = new List<SubjectModel>();

            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                string query = "SELECT SubjectCode, SubjectName, Level FROM Subjects";
                using (var command = new SqliteCommand(query, connection))
                {
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            subjects.Add(new SubjectModel
                            {
                                SubjectCode = reader["SubjectCode"].ToString(),
                                SubjectName = reader["SubjectName"].ToString(),
                                Level = reader["Level"].ToString()
                            });
                        }
                    }
                }
            }


            // นำข้อมูลยัดใส่ DataGrid ที่อยู่บนหน้าจอ
            DgSubjects.ItemsSource = subjects;
        }
        private void LoadTeachers()
        {
            List<TeacherModel> teachers = new List<TeacherModel>();

            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                // ให้ SQLite เอาชื่อกับนามสกุลมาต่อกัน (เว้นวรรคตรงกลาง) แล้วตั้งชื่อ Alias ว่า TeacherName
                string query = "SELECT TeacherId, FirstName || ' ' || LastName AS TeacherName, Password FROM Teachers";
                using (var command = new SqliteCommand(query, connection))
                {
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            teachers.Add(new TeacherModel
                            {
                                TeacherId = reader["TeacherId"].ToString(),
                                TeacherName = reader["TeacherName"].ToString(),
                                Password = reader["Password"].ToString()
                            });
                        }
                    }
                }
            }

            // นำข้อมูลยัดใส่ตารางครู
            DgTeachers.ItemsSource = teachers;
        }
        private void LoadStudents()
        {
            List<StudentModel> students = new List<StudentModel>();

            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                // เพิ่ม CitizenId ในคำสั่ง SELECT
                string query = "SELECT CitizenId, StudentId, StudentName, Level, Room FROM Students";
                using (var command = new SqliteCommand(query, connection))
                {
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            students.Add(new StudentModel
                            {
                                CitizenId = reader["CitizenId"].ToString(), // ดึงค่าบัตร ปชช.
                                StudentId = reader["StudentId"].ToString(),
                                StudentName = reader["StudentName"].ToString(),
                                Level = reader["Level"].ToString(),
                                Room = reader["Room"].ToString()
                            });
                        }
                    }
                }
            }
            DgStudents.ItemsSource = students;
        }
        private void BtnAddSubject_Click(object sender, RoutedEventArgs e)
        {
            // เปิดหน้าต่างเพิ่มรายวิชา โดยส่งที่อยู่ฐานข้อมูลไปด้วย
            AddSubjectWindow addWindow = new AddSubjectWindow(_dbPath);

            // กำหนดให้หน้าต่างนี้เป็นเจ้าของ Pop-up (เพื่อให้เด้งอยู่ตรงกลางหน้าต่างหลักพอดี)
            addWindow.Owner = Window.GetWindow(this);

            // เปิดแบบ ShowDialog (บังคับให้ผู้ใช้ทำงานกับ Pop-up ให้เสร็จก่อน)
            bool? result = addWindow.ShowDialog();

            // ถ้าผลลัพธ์กลับมาเป็น true (บันทึกสำเร็จ) ให้รีเฟรชตารางใหม่
            if (result == true)
            {
                LoadSubjects();
            }
        }
        // ==========================================
        // ฟังก์ชันสำหรับ ลบรายวิชา
        // ==========================================
        private void BtnDeleteSubject_Click(object sender, RoutedEventArgs e)
        {
            // 1. เช็คว่าผู้ใช้ได้คลิกเลือกแถวในตารางหรือยัง
            if (DgSubjects.SelectedItem is SubjectModel selectedSubject)
            {
                // 2. ถามเพื่อความแน่ใจก่อนลบ (ป้องกันมือลั่น)
                MessageBoxResult ask = MessageBox.Show($"คุณต้องการลบรายวิชา '{selectedSubject.SubjectCode} - {selectedSubject.SubjectName}' ออกจากระบบใช่หรือไม่?\n\n*การกระทำนี้ไม่สามารถกู้คืนได้",
                                                       "ยืนยันการลบข้อมูล", MessageBoxButton.YesNo, MessageBoxImage.Warning);

                if (ask == MessageBoxResult.Yes)
                {
                    try
                    {
                        // 3. สั่งลบข้อมูลออกจากฐานข้อมูล SQLite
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

                        // 4. รีเฟรชตารางใหม่เพื่อให้ข้อมูลที่ถูกลบหายไปจากหน้าจอ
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
                // ถ้ายังไม่ได้เลือกข้อมูลในตาราง ให้แจ้งเตือน
                MessageBox.Show("กรุณาคลิกเลือกรายวิชาในตารางที่ต้องการลบก่อนครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        // ==========================================
        // ฟังก์ชันสำหรับ แก้ไขรายวิชา
        // ==========================================
        private void BtnEditSubject_Click(object sender, RoutedEventArgs e)
        {
            // 1. เช็คว่าผู้ใช้คลิกเลือกวิชาในตารางหรือยัง
            if (DgSubjects.SelectedItem is SubjectModel selectedSubject)
            {
                // 2. เปิดหน้าต่างแก้ไข พร้อมส่งที่อยู่ฐานข้อมูล และ "ข้อมูลวิชาที่เลือก" ไปให้
                EditSubjectWindow editWindow = new EditSubjectWindow(_dbPath, selectedSubject);
                editWindow.Owner = Window.GetWindow(this);

                bool? result = editWindow.ShowDialog();

                // 3. ถ้ารีเทิร์นกลับมาเป็น true (กดบันทึกสำเร็จ) ให้รีเฟรชตาราง
                if (result == true)
                {
                    LoadSubjects();
                }
            }
            else
            {
                // ถ้ายังไม่ได้เลือก ให้แจ้งเตือน
                MessageBox.Show("กรุณาคลิกเลือกรายวิชาในตารางที่ต้องการแก้ไขก่อนครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        // ==========================================
        // ระบบจัดการข้อมูลครูผู้สอน
        // ==========================================
        private void BtnAddTeacher_Click(object sender, RoutedEventArgs e)
        {
            // เปิดหน้าต่างเพิ่มครู
            AddTeacherWindow addWindow = new AddTeacherWindow(_dbPath);
            addWindow.Owner = Window.GetWindow(this);
            bool? result = addWindow.ShowDialog();

            if (result == true)
            {
                LoadTeachers();
            }
        }

        private void BtnEditTeacher_Click(object sender, RoutedEventArgs e)
        {
            // ตรวจสอบว่าคลิกเลือกครูในตารางหรือยัง
            if (DgTeachers.SelectedItem is TeacherModel selectedTeacher)
            {
                // เปิดหน้าต่างแก้ไข พร้อมส่งพารามิเตอร์ไปให้
                EditTeacherWindow editWindow = new EditTeacherWindow(_dbPath, selectedTeacher);
                editWindow.Owner = Window.GetWindow(this);

                bool? result = editWindow.ShowDialog();

                if (result == true)
                {
                    // ถ้ารีเทิร์นเป็น true ให้โหลดตารางใหม่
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
            // ระบบลบข้อมูลครู
            if (DgTeachers.SelectedItem is TeacherModel selectedTeacher)
            {
                MessageBoxResult ask = MessageBox.Show($"คุณต้องการลบข้อมูลครู '{selectedTeacher.TeacherName}' ใช่หรือไม่?",
                                                       "ยืนยันการลบ", MessageBoxButton.YesNo, MessageBoxImage.Warning);

                if (ask == MessageBoxResult.Yes)
                {
                    try
                    {
                        using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                        {
                            connection.Open();
                            string deleteQuery = "DELETE FROM Teachers WHERE TeacherId = @id";
                            using (var command = new SqliteCommand(deleteQuery, connection))
                            {
                                command.Parameters.AddWithValue("@id", selectedTeacher.TeacherId);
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
        // ระบบจัดการข้อมูลนักเรียน (วางไว้ตรงนี้ครับ)
        // ==========================================
        private void BtnAddStudent_Click(object sender, RoutedEventArgs e)
        {
            AddStudentWindow addWindow = new AddStudentWindow(_dbPath);
            addWindow.Owner = Window.GetWindow(this);
            bool? result = addWindow.ShowDialog();

            if (result == true) LoadStudents();
        }

        private void BtnEditStudent_Click(object sender, RoutedEventArgs e)
        {
            // เช็คว่าผู้ใช้คลิกเลือกนักเรียนในตารางหรือยัง
            if (DgStudents.SelectedItem is StudentModel selectedStudent)
            {
                // เปิดหน้าต่างแก้ไข พร้อมส่งข้อมูลไปให้
                EditStudentWindow editWindow = new EditStudentWindow(_dbPath, selectedStudent);
                editWindow.Owner = Window.GetWindow(this);

                bool? result = editWindow.ShowDialog();

                if (result == true)
                {
                    LoadStudents(); // ถ้ารีเทิร์นเป็น true ให้โหลดตารางใหม่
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
                MessageBoxResult ask = MessageBox.Show($"คุณต้องการลบข้อมูลนักเรียน '{selectedStudent.StudentName}' ใช่หรือไม่?",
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

                    // สร้างหัวตาราง
                    worksheet.Cell(1, 1).Value = "เลขบัตร ปชช.";
                    worksheet.Cell(1, 2).Value = "รหัสนักเรียน";
                    worksheet.Cell(1, 3).Value = "ชื่อ-นามสกุล";
                    worksheet.Cell(1, 4).Value = "ระดับชั้น";
                    worksheet.Cell(1, 5).Value = "ห้อง";

                    // ใส่ตัวอย่างข้อมูล 1 บรรทัด เพื่อให้ครูดูเป็นตัวอย่าง
                    worksheet.Cell(2, 1).Value = "1234567890123";
                    worksheet.Cell(2, 2).Value = "66001";
                    worksheet.Cell(2, 3).Value = "นายสมชาย ตัวอย่าง";
                    worksheet.Cell(2, 4).Value = "ม.1";
                    worksheet.Cell(2, 5).Value = "1";

                    // จัดรูปแบบหัวตารางให้สวยงามนิดหน่อย
                    var header = worksheet.Range("A1:E1");
                    header.Style.Font.Bold = true;
                    header.Style.Fill.BackgroundColor = XLColor.LightGray;
                    worksheet.Columns().AdjustToContents(); // ขยายความกว้างคอลัมน์อัตโนมัติ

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
                        var worksheet = workbook.Worksheet(1); // อ่านชีทแรก
                        var rows = worksheet.RangeUsed().RowsUsed().Skip(1); // ดึงข้อมูลทุกแถว แต่ข้ามแถวแรก (เพราะเป็นหัวตาราง)

                        using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                        {
                            connection.Open();
                            foreach (var row in rows)
                            {
                                // ดึงข้อมูลจากคอลัมน์ต่างๆ
                                string citizenId = row.Cell(1).GetString().Trim();
                                string studentId = row.Cell(2).GetString().Trim();
                                string name = row.Cell(3).GetString().Trim();
                                string level = row.Cell(4).GetString().Trim();
                                string room = row.Cell(5).GetString().Trim();

                                // ถ้าช่องรหัสนักเรียนหรือชื่อว่าง ให้ข้ามไปเลย (ป้องกันข้อมูลขยะ)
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
                                        successCount++; // นับจำนวนที่สำเร็จ
                                    }
                                }
                                catch
                                {
                                    failCount++; // ถ้ารหัสซ้ำ หรือฐานข้อมูล Error จะวิ่งมานี่
                                }
                            }
                        }
                    }

                    LoadStudents(); // รีเฟรชตาราง
                    MessageBox.Show($"อัปโหลดข้อมูลเสร็จสิ้น!\n✅ สำเร็จ: {successCount} รายการ\n❌ ข้ามข้อมูลซ้ำ/ผิดพลาด: {failCount} รายการ", "สรุปผลการนำเข้า", MessageBoxButton.OK, MessageBoxImage.Information);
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
                        var rows = worksheet.RangeUsed().RowsUsed().Skip(1);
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
                        var rows = worksheet.RangeUsed().RowsUsed().Skip(1);
                        using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                        {
                            connection.Open();
                            foreach (var row in rows)
                            {
                                string id = row.Cell(1).GetString().Trim();
                                string fullName = row.Cell(2).GetString().Trim();
                                string pwd = row.Cell(3).GetString().Trim();

                                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(fullName)) continue;

                                // 🌟 พระเอกของเรา: แยกชื่อ-นามสกุลก่อนบันทึก
                                string[] nameParts = fullName.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
                                string firstName = nameParts.Length > 0 ? nameParts[0] : "";
                                string lastName = nameParts.Length > 1 ? nameParts[1] : "";

                                try
                                {
                                    // 🌟 แก้ไขคำสั่ง INSERT ให้ตรงกับฐานข้อมูลเป๊ะๆ (TeacherCode, FirstName, LastName)
                                    using (var command = new SqliteCommand("INSERT INTO Teachers (TeacherCode, FirstName, LastName, Password) VALUES (@code, @fname, @lname, @pwd)", connection))
                                    {
                                        command.Parameters.AddWithValue("@code", id);
                                        command.Parameters.AddWithValue("@fname", firstName);
                                        command.Parameters.AddWithValue("@lname", lastName);
                                        command.Parameters.AddWithValue("@pwd", pwd);
                                        command.ExecuteNonQuery();
                                        successCount++;
                                    }
                                }
                                catch { failCount++; } // ถ้ารหัสซ้ำ หรือฐานข้อมูล Error จะนับเป็น failCount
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