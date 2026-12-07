using System;
using System.IO;
using Microsoft.Data.Sqlite;

namespace StudentTest.Services
{
    public class SchoolDatabaseService
    {
        public static string BuildDefaultFileName(string schoolId, string schoolName)
        {
            string safeSchoolName = string.Join("_", schoolName.Split(Path.GetInvalidFileNameChars()));
            return $"{schoolId}_{safeSchoolName}_STUDENTTEST.STDB";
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

                string createTableQuery = @"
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

                    CREATE TABLE IF NOT EXISTS Teachers (
                        TeacherId INTEGER PRIMARY KEY AUTOINCREMENT,
                        TeacherCode TEXT NOT NULL UNIQUE,
                        Prefix TEXT,
                        FirstName TEXT NOT NULL,
                        LastName TEXT NOT NULL,
                        Password TEXT NOT NULL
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
                        TeacherName TEXT,
                        TotalQuestions INTEGER
                    );";

                using (var command = new SqliteCommand(createTableQuery, connection))
                {
                    command.ExecuteNonQuery();
                }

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
                    adminCommand.Parameters.AddWithValue("@pass", adminPass);
                    adminCommand.ExecuteNonQuery();
                }
            }
        }
    }
}
