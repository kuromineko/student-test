using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Data.Sqlite;

namespace StudentTest.Services
{
    public class SchoolDatabaseService
    {
        public static string BuildDefaultFileName(string schoolId, string schoolName)
        {
            string safeSchoolName = SanitizeFileName(schoolName);
            return $"{schoolId}_{safeSchoolName}_STUDENTTEST.STDB";
        }

        public static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return "Unnamed";
            }

            return string.Join("_", name.Trim().Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
        }

        public static void EnsureSchema(string dbPath)
        {
            using var connection = new SqliteConnection($"Data Source={dbPath}");
            connection.Open();
            EnsureSchema(connection);
        }

        public static void EnsureSchema(SqliteConnection connection)
        {
            string createTablesQuery = @"
                CREATE TABLE IF NOT EXISTS MasterSchoolInfo (
                    SchoolId TEXT PRIMARY KEY,
                    SchoolName TEXT,
                    SchoolType TEXT,
                    Address TEXT,
                    SchoolLogo BLOB
                );

                CREATE TABLE IF NOT EXISTS Users (
                    UserId INTEGER PRIMARY KEY AUTOINCREMENT,
                    Username TEXT NOT NULL,
                    Password TEXT NOT NULL,
                    Role TEXT NOT NULL,
                    FullName TEXT
                );

                CREATE TABLE IF NOT EXISTS Subjects (
                    SubjectCode TEXT PRIMARY KEY,
                    SubjectName TEXT NOT NULL,
                    Level TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS Teachers (
                    TeacherId INTEGER PRIMARY KEY AUTOINCREMENT,
                    TeacherCode TEXT NOT NULL UNIQUE,
                    Prefix TEXT,
                    FirstName TEXT NOT NULL,
                    LastName TEXT NOT NULL,
                    Password TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS Students (
                    CitizenId TEXT,
                    StudentId TEXT PRIMARY KEY,
                    StudentName TEXT NOT NULL,
                    Level TEXT NOT NULL,
                    Room TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS ExamProjects (
                    ProjectId INTEGER PRIMARY KEY AUTOINCREMENT,
                    ProjectName TEXT NOT NULL,
                    AcademicYear TEXT NOT NULL,
                    Semester TEXT NOT NULL,
                    CreatedDate DATETIME DEFAULT CURRENT_TIMESTAMP,
                    IsActive INTEGER DEFAULT 1
                );

                CREATE TABLE IF NOT EXISTS ExamSubjects (
                    SubjectId INTEGER PRIMARY KEY AUTOINCREMENT,
                    ProjectId INTEGER NOT NULL,
                    SubjectCode TEXT NOT NULL,
                    SubjectName TEXT NOT NULL,
                    ClassLevel TEXT NOT NULL,
                    TeacherCode TEXT,
                    TeacherName TEXT,
                    TotalQuestions INTEGER
                );

                CREATE TABLE IF NOT EXISTS Questions (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    SubjectCode TEXT,
                    QuestionNo INTEGER,
                    QuestionText TEXT,
                    Choice1 TEXT,
                    Choice2 TEXT,
                    Choice3 TEXT,
                    Choice4 TEXT,
                    CorrectAnswer INTEGER,
                    ImagePath TEXT,
                    ImageData BLOB
                );

                CREATE TABLE IF NOT EXISTS AnswerKeys (
                    SubjectCode TEXT NOT NULL,
                    TestSet INTEGER NOT NULL,
                    Answers TEXT NOT NULL,
                    PRIMARY KEY(SubjectCode, TestSet)
                );

                CREATE TABLE IF NOT EXISTS ExamResults (
                    ResultId INTEGER PRIMARY KEY AUTOINCREMENT,
                    ProjectId INTEGER NOT NULL DEFAULT 0,
                    SubjectCode TEXT NOT NULL,
                    StudentId TEXT NOT NULL,
                    Score REAL NOT NULL,
                    ImportedDate DATETIME DEFAULT CURRENT_TIMESTAMP
                );";

            using (var command = new SqliteCommand(createTablesQuery, connection))
            {
                command.ExecuteNonQuery();
            }

            // อัปเกรดคอลัมน์สำหรับฐานข้อมูล .STDB เวอร์ชันเก่าแบบปลอดภัย
            EnsureColumn(connection, "ExamSubjects", "TeacherCode", "TEXT");
            EnsureColumn(connection, "Questions", "ImagePath", "TEXT");
            EnsureColumn(connection, "Questions", "ImageData", "BLOB");
            EnsureColumn(connection, "ExamResults", "ProjectId", "INTEGER NOT NULL DEFAULT 0");
            EnsureColumn(connection, "ExamResults", "ImportedDate", "DATETIME");
            EnsureColumn(connection, "Students", "CitizenId", "TEXT");

            // รองรับตาราง Teachers เวอร์ชันเก่าที่เคยสร้างด้วย (TeacherId TEXT, TeacherName TEXT, Password TEXT)
            var teacherColumns = GetTableColumns(connection, "Teachers");
            if (!teacherColumns.Contains("TeacherCode"))
            {
                EnsureColumn(connection, "Teachers", "TeacherCode", "TEXT");
                EnsureColumn(connection, "Teachers", "Prefix", "TEXT");
                EnsureColumn(connection, "Teachers", "FirstName", "TEXT");
                EnsureColumn(connection, "Teachers", "LastName", "TEXT");

                if (teacherColumns.Contains("TeacherName"))
                {
                    using var migrateCmd = new SqliteCommand(
                        @"UPDATE Teachers
                          SET TeacherCode = COALESCE(TeacherCode, CAST(TeacherId AS TEXT)),
                              FirstName = COALESCE(FirstName, TeacherName),
                              LastName = COALESCE(LastName, '')
                          WHERE TeacherCode IS NULL OR FirstName IS NULL;",
                        connection);
                    migrateCmd.ExecuteNonQuery();
                }
            }
        }

        private static HashSet<string> GetTableColumns(SqliteConnection connection, string tableName)
        {
            var cols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using var cmd = new SqliteCommand($"PRAGMA table_info({tableName});", connection);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                cols.Add(reader["name"]?.ToString() ?? string.Empty);
            }

            return cols;
        }

        private static void EnsureColumn(SqliteConnection connection, string tableName, string columnName, string columnDefinition)
        {
            var existing = GetTableColumns(connection, tableName);
            if (!existing.Contains(columnName))
            {
                using var alterCmd = new SqliteCommand($"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnDefinition};", connection);
                alterCmd.ExecuteNonQuery();
            }
        }

        public static void CreateSchoolDatabase(
            string outputFilePath,
            string schoolId,
            string schoolName,
            string schoolType,
            string address,
            string logoPath,
            string adminUser,
            string adminPass)
        {
            if (File.Exists(outputFilePath))
            {
                SqliteConnection.ClearAllPools();
                File.Delete(outputFilePath);
            }

            string connectionString = $"Data Source={outputFilePath}";
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                EnsureSchema(connection);

                byte[] logoBytes = Array.Empty<byte>();
                if (!string.IsNullOrEmpty(logoPath) && File.Exists(logoPath))
                {
                    logoBytes = File.ReadAllBytes(logoPath);
                }

                string insertSchoolQuery = @"
                    INSERT INTO MasterSchoolInfo (SchoolId, SchoolName, SchoolType, Address, SchoolLogo)
                    VALUES (@id, @name, @type, @address, @logo)";

                using (var command = new SqliteCommand(insertSchoolQuery, connection))
                {
                    command.Parameters.AddWithValue("@id", schoolId);
                    command.Parameters.AddWithValue("@name", schoolName);
                    command.Parameters.AddWithValue("@type", schoolType);
                    command.Parameters.AddWithValue("@address", address);
                    command.Parameters.AddWithValue("@logo", logoBytes);
                    command.ExecuteNonQuery();
                }

                string insertAdminQuery = @"
                    INSERT INTO Users (Username, Password, Role, FullName)
                    VALUES (@user, @pass, 'SchoolAdmin', 'ผู้ดูแลระบบ ฝ่ายวิชาการ')";

                using (var adminCommand = new SqliteCommand(insertAdminQuery, connection))
                {
                    adminCommand.Parameters.AddWithValue("@user", adminUser);
                    adminCommand.Parameters.AddWithValue("@pass", PasswordHasher.HashPassword(adminPass));
                    adminCommand.ExecuteNonQuery();
                }
            }
        }

        /// <summary>
        /// ส่งออกไฟล์ฐานข้อมูล .STDB แบบ 1 ไฟล์ต่อครู 1 คน (รวมทุกวิชาและทุกระดับชั้นที่ครูคนนั้นสอนในโครงการที่เลือก)
        /// โดยลบบัญชีฝ่ายวิชาการและข้อมูลครู/วิชาอื่นออกทั้งหมด
        /// </summary>
        public static int ExportTeacherDatabase(
            string masterDbPath,
            string exportPath,
            int projectId,
            string teacherCode,
            string teacherName)
        {
            if (string.Equals(Path.GetFullPath(masterDbPath), Path.GetFullPath(exportPath), StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("ไม่สามารถบันทึกทับไฟล์ฐานข้อมูลหลักที่กำลังใช้งานอยู่ได้");
            }

            EnsureSchema(masterDbPath);
            SqliteConnection.ClearAllPools();

            File.Copy(masterDbPath, exportPath, true);

            int exportedSubjectCount = 0;

            using (var connection = new SqliteConnection($"Data Source={exportPath}"))
            {
                connection.Open();
                EnsureSchema(connection);

                // 1. ลบบัญชีฝ่ายวิชาการ (Users) ออกจากไฟล์ครูทั้งหมด
                using (var cmd = new SqliteCommand("DELETE FROM Users;", connection))
                {
                    cmd.ExecuteNonQuery();
                }

                // 2. เก็บเฉพาะข้อมูลของครูคนนี้
                if (!string.IsNullOrWhiteSpace(teacherCode))
                {
                    using var cmd = new SqliteCommand("DELETE FROM Teachers WHERE TeacherCode != @teacherCode;", connection);
                    cmd.Parameters.AddWithValue("@teacherCode", teacherCode.Trim());
                    cmd.ExecuteNonQuery();
                }
                else if (!string.IsNullOrWhiteSpace(teacherName))
                {
                    using var cmd = new SqliteCommand("DELETE FROM Teachers WHERE TRIM(COALESCE(FirstName, '') || ' ' || COALESCE(LastName, '')) != @teacherName;", connection);
                    cmd.Parameters.AddWithValue("@teacherName", teacherName.Trim());
                    cmd.ExecuteNonQuery();
                }

                // 3. เก็บเฉพาะโครงการสอบปัจจุบัน
                using (var cmd = new SqliteCommand("DELETE FROM ExamProjects WHERE ProjectId != @projectId;", connection))
                {
                    cmd.Parameters.AddWithValue("@projectId", projectId);
                    cmd.ExecuteNonQuery();
                }

                // 4. เก็บทุกวิชาในโครงการนี้ที่มอบหมายให้ครูคนนี้ (รวมทุกระดับชั้นที่ครูสอน)
                if (!string.IsNullOrWhiteSpace(teacherCode))
                {
                    using var cmd = new SqliteCommand(
                        @"DELETE FROM ExamSubjects
                          WHERE NOT (
                              ProjectId = @projectId
                              AND (
                                  TeacherCode = @teacherCode
                                  OR (COALESCE(TeacherCode, '') = '' AND TRIM(COALESCE(TeacherName, '')) = @teacherName)
                              )
                          );",
                        connection);
                    cmd.Parameters.AddWithValue("@projectId", projectId);
                    cmd.Parameters.AddWithValue("@teacherCode", teacherCode.Trim());
                    cmd.Parameters.AddWithValue("@teacherName", teacherName.Trim());
                    cmd.ExecuteNonQuery();
                }
                else
                {
                    using var cmd = new SqliteCommand(
                        @"DELETE FROM ExamSubjects
                          WHERE NOT (
                              ProjectId = @projectId
                              AND TRIM(COALESCE(TeacherName, '')) = @teacherName
                          );",
                        connection);
                    cmd.Parameters.AddWithValue("@projectId", projectId);
                    cmd.Parameters.AddWithValue("@teacherName", teacherName.Trim());
                    cmd.ExecuteNonQuery();
                }

                using (var countCmd = new SqliteCommand("SELECT COUNT(*) FROM ExamSubjects;", connection))
                {
                    exportedSubjectCount = Convert.ToInt32(countCmd.ExecuteScalar() ?? 0);
                }

                // 5. เก็บเฉพาะนักเรียนในทุกระดับชั้นที่ครูคนนี้สอนในโครงการนี้
                using (var cmd = new SqliteCommand("DELETE FROM Students WHERE Level NOT IN (SELECT DISTINCT ClassLevel FROM ExamSubjects);", connection))
                {
                    cmd.ExecuteNonQuery();
                }

                // 6. เก็บเฉพาะรายวิชา ข้อสอบ เฉลย และผลสอบของวิชาที่ครูคนนี้สอน
                using (var cmd = new SqliteCommand("DELETE FROM Subjects WHERE SubjectCode NOT IN (SELECT DISTINCT SubjectCode FROM ExamSubjects);", connection))
                {
                    cmd.ExecuteNonQuery();
                }

                using (var cmd = new SqliteCommand("DELETE FROM Questions WHERE SubjectCode NOT IN (SELECT DISTINCT SubjectCode FROM ExamSubjects);", connection))
                {
                    cmd.ExecuteNonQuery();
                }

                using (var cmd = new SqliteCommand("DELETE FROM AnswerKeys WHERE SubjectCode NOT IN (SELECT DISTINCT SubjectCode FROM ExamSubjects);", connection))
                {
                    cmd.ExecuteNonQuery();
                }

                using (var cmd = new SqliteCommand(
                    @"DELETE FROM ExamResults
                      WHERE SubjectCode NOT IN (SELECT DISTINCT SubjectCode FROM ExamSubjects)
                         OR (ProjectId != @projectId AND ProjectId != 0);",
                    connection))
                {
                    cmd.Parameters.AddWithValue("@projectId", projectId);
                    cmd.ExecuteNonQuery();
                }

                using (var cmd = new SqliteCommand("VACUUM;", connection))
                {
                    cmd.ExecuteNonQuery();
                }
            }

            SqliteConnection.ClearAllPools();
            return exportedSubjectCount;
        }
    }
}
