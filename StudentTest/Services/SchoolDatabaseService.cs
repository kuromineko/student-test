using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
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

        private static string ComputeSha256Hex(string input)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        public static string ComputeStudentCitizenFullHash(string studentId, string rawCitizenId)
        {
            string digits = new string((rawCitizenId ?? string.Empty).Where(char.IsDigit).ToArray());
            if (string.IsNullOrEmpty(digits)) return string.Empty;
            return ComputeSha256Hex($"ST_CID_FULL:{studentId.Trim()}:{digits}");
        }

        public static string ComputeStudentCitizenLast4Hash(string studentId, string rawCitizenId)
        {
            string digits = new string((rawCitizenId ?? string.Empty).Where(char.IsDigit).ToArray());
            if (string.IsNullOrEmpty(digits)) return string.Empty;
            string last4 = digits.Length >= 4 ? digits.Substring(digits.Length - 4) : digits;
            return ComputeSha256Hex($"ST_CID_LAST4:{studentId.Trim()}:{last4}");
        }

        /// <summary>
        /// ส่งออกไฟล์ .STDB เฉพาะสำหรับอัปโหลดขึ้นเว็บ (สร้างไฟล์ใหม่ทั้งหมด ไม่คัดลอกฐานข้อมูลหลัก)
        /// - projectId > 0 : ส่งออกเฉพาะโครงการสอบที่เลือก (DB แต่ละการสอบ)
        /// - projectId == null &amp; includeProjects == true : ส่งออกรวมทุกโครงการสอบทั้งหมดใน 1 ไฟล์
        /// - includeProjects == false : ส่งออกเฉพาะ DB ตั้งต้นสำหรับเว็บ (ข้อมูลโรงเรียน + โลโก้ + รายชื่อนักเรียนทั้งหมด)
        /// ไม่มีตาราง Users, Teachers, Questions, AnswerKeys และไม่เก็บเลขบัตร ปชช. แบบ Plain Text
        /// </summary>
        public static (int ProjectsExported, int SubjectsExported, int StudentsExported, int ResultsExported) ExportWebResultDatabase(
            string masterDbPath,
            string exportPath,
            int? projectId = null,
            bool includeProjects = true)
        {
            if (string.Equals(Path.GetFullPath(masterDbPath), Path.GetFullPath(exportPath), StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("ไม่สามารถบันทึกทับไฟล์ฐานข้อมูลหลักที่กำลังใช้งานอยู่ได้");
            }

            EnsureSchema(masterDbPath);
            SqliteConnection.ClearAllPools();

            if (File.Exists(exportPath))
            {
                File.Delete(exportPath);
            }

            int projectsExported = 0;
            int subjectsExported = 0;
            int studentsExported = 0;
            int resultsExported = 0;

            using var src = new SqliteConnection($"Data Source={masterDbPath};Mode=ReadOnly");
            src.Open();

            using var dst = new SqliteConnection($"Data Source={exportPath}");
            dst.Open();

            using var transaction = dst.BeginTransaction();

            string createWebSchema = @"
                CREATE TABLE WebExportMeta (
                    PackageType TEXT NOT NULL,
                    FormatVersion INTEGER NOT NULL,
                    ExportedDate TEXT NOT NULL,
                    ProjectId INTEGER NOT NULL,
                    SchoolId TEXT NOT NULL
                );

                CREATE TABLE MasterSchoolInfo (
                    SchoolId TEXT PRIMARY KEY,
                    SchoolName TEXT,
                    SchoolType TEXT,
                    Address TEXT,
                    SchoolLogo BLOB
                );

                CREATE TABLE ExamProjects (
                    ProjectId INTEGER PRIMARY KEY,
                    ProjectName TEXT NOT NULL,
                    AcademicYear TEXT NOT NULL,
                    Semester TEXT NOT NULL
                );

                CREATE TABLE ExamSubjects (
                    ProjectId INTEGER NOT NULL,
                    SubjectCode TEXT NOT NULL,
                    SubjectName TEXT NOT NULL,
                    ClassLevel TEXT NOT NULL,
                    TeacherName TEXT,
                    TotalQuestions INTEGER
                );

                CREATE TABLE Students (
                    StudentId TEXT PRIMARY KEY,
                    CitizenHash TEXT NOT NULL DEFAULT '',
                    CitizenLast4Hash TEXT NOT NULL DEFAULT '',
                    StudentName TEXT NOT NULL,
                    Level TEXT NOT NULL,
                    Room TEXT NOT NULL
                );

                CREATE TABLE ExamResults (
                    ProjectId INTEGER NOT NULL,
                    SubjectCode TEXT NOT NULL,
                    StudentId TEXT NOT NULL,
                    Score REAL NOT NULL,
                    ImportedDate TEXT
                );";

            using (var createCmd = new SqliteCommand(createWebSchema, dst, transaction))
            {
                createCmd.ExecuteNonQuery();
            }

            // 1. คัดลอกข้อมูลสาธารณะของโรงเรียน (MasterSchoolInfo)
            string schoolId = string.Empty;
            using (var cmd = new SqliteCommand("SELECT SchoolId, SchoolName, SchoolType, Address, SchoolLogo FROM MasterSchoolInfo LIMIT 1", src))
            using (var reader = cmd.ExecuteReader())
            {
                if (reader.Read())
                {
                    schoolId = reader["SchoolId"]?.ToString() ?? string.Empty;
                    using var ins = new SqliteCommand(
                        "INSERT INTO MasterSchoolInfo (SchoolId, SchoolName, SchoolType, Address, SchoolLogo) VALUES (@id, @name, @type, @addr, @logo)",
                        dst, transaction);
                    ins.Parameters.AddWithValue("@id", schoolId);
                    ins.Parameters.AddWithValue("@name", reader["SchoolName"] ?? DBNull.Value);
                    ins.Parameters.AddWithValue("@type", reader["SchoolType"] ?? DBNull.Value);
                    ins.Parameters.AddWithValue("@addr", reader["Address"] ?? DBNull.Value);
                    ins.Parameters.AddWithValue("@logo", reader["SchoolLogo"] ?? DBNull.Value);
                    ins.ExecuteNonQuery();
                }
            }

            string packageType = includeProjects ? "WEB_RESULT_ONLY" : "WEB_BASE_ONLY";

            // 2. เขียนลายเซ็นระบุว่าเป็นไฟล์ Web-Export ที่ปลอดภัยเท่านั้น
            using (var metaCmd = new SqliteCommand(
                "INSERT INTO WebExportMeta (PackageType, FormatVersion, ExportedDate, ProjectId, SchoolId) VALUES (@pkg, 1, @dt, @pid, @sid)",
                dst, transaction))
            {
                metaCmd.Parameters.AddWithValue("@pkg", packageType);
                metaCmd.Parameters.AddWithValue("@dt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                metaCmd.Parameters.AddWithValue("@pid", projectId ?? 0);
                metaCmd.Parameters.AddWithValue("@sid", schoolId);
                metaCmd.ExecuteNonQuery();
            }

            var exportedProjectIds = new HashSet<int>();
            var projectLevels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var projectSubjectPairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (includeProjects)
            {
                // 3. คัดลอกโครงการสอบ (เฉพาะ 1 โครงการ หรือทุกโครงการ)
                string projSql = projectId.HasValue
                    ? "SELECT ProjectId, ProjectName, AcademicYear, Semester FROM ExamProjects WHERE ProjectId = @pid"
                    : "SELECT ProjectId, ProjectName, AcademicYear, Semester FROM ExamProjects ORDER BY ProjectId ASC";

                using (var cmd = new SqliteCommand(projSql, src))
                {
                    if (projectId.HasValue) cmd.Parameters.AddWithValue("@pid", projectId.Value);
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {
                        int pid = Convert.ToInt32(reader["ProjectId"]);
                        exportedProjectIds.Add(pid);

                        using var ins = new SqliteCommand(
                            "INSERT INTO ExamProjects (ProjectId, ProjectName, AcademicYear, Semester) VALUES (@pid, @name, @year, @sem)",
                            dst, transaction);
                        ins.Parameters.AddWithValue("@pid", pid);
                        ins.Parameters.AddWithValue("@name", reader["ProjectName"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@year", reader["AcademicYear"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@sem", reader["Semester"]?.ToString() ?? string.Empty);
                        ins.ExecuteNonQuery();
                        projectsExported++;
                    }
                }

                if (projectId.HasValue && projectsExported == 0)
                {
                    throw new InvalidOperationException("ไม่พบโครงการสอบที่เลือกในฐานข้อมูลหลัก");
                }

                // 4. คัดลอกรายวิชาในโครงการที่เลือก (เก็บเฉพาะชื่อครูสำหรับแสดงผล ไม่เก็บรหัส/รหัสผ่านครู)
                string subjSql = projectId.HasValue
                    ? "SELECT ProjectId, SubjectCode, SubjectName, ClassLevel, COALESCE(TeacherName, '') AS TeacherName, COALESCE(TotalQuestions, 0) AS TotalQuestions FROM ExamSubjects WHERE ProjectId = @pid"
                    : "SELECT ProjectId, SubjectCode, SubjectName, ClassLevel, COALESCE(TeacherName, '') AS TeacherName, COALESCE(TotalQuestions, 0) AS TotalQuestions FROM ExamSubjects";

                using (var cmd = new SqliteCommand(subjSql, src))
                {
                    if (projectId.HasValue) cmd.Parameters.AddWithValue("@pid", projectId.Value);
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {
                        int pid = Convert.ToInt32(reader["ProjectId"]);
                        if (!exportedProjectIds.Contains(pid)) continue;

                        string code = reader["SubjectCode"]?.ToString() ?? string.Empty;
                        string level = reader["ClassLevel"]?.ToString() ?? string.Empty;
                        projectLevels.Add(level);
                        projectSubjectPairs.Add($"{pid}|{code}");

                        using var ins = new SqliteCommand(
                            "INSERT INTO ExamSubjects (ProjectId, SubjectCode, SubjectName, ClassLevel, TeacherName, TotalQuestions) VALUES (@pid, @code, @name, @lvl, @teacher, @total)",
                            dst, transaction);
                        ins.Parameters.AddWithValue("@pid", pid);
                        ins.Parameters.AddWithValue("@code", code);
                        ins.Parameters.AddWithValue("@name", reader["SubjectName"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@lvl", level);
                        ins.Parameters.AddWithValue("@teacher", reader["TeacherName"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@total", Convert.ToInt32(reader["TotalQuestions"]));
                        ins.ExecuteNonQuery();
                        subjectsExported++;
                    }
                }
            }

            // 5. คัดลอกนักเรียน (หากส่งออกรายโครงการคัดเฉพาะระดับชั้นของโครงการนั้น หากส่งออกฐานตั้งต้น/รวมทุกโครงการคัดนักเรียนทั้งหมด) พร้อม Hash บัตร ปชช.
            bool filterStudentsByProjectLevel = includeProjects && projectId.HasValue && projectLevels.Count > 0;
            using (var cmd = new SqliteCommand("SELECT StudentId, COALESCE(CitizenId, '') AS CitizenId, StudentName, Level, COALESCE(Room, '') AS Room FROM Students", src))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    string level = reader["Level"]?.ToString() ?? string.Empty;
                    if (filterStudentsByProjectLevel && !projectLevels.Contains(level))
                    {
                        continue;
                    }

                    string studentId = reader["StudentId"]?.ToString() ?? string.Empty;
                    string rawCitizen = reader["CitizenId"]?.ToString() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(studentId)) continue;

                    using var ins = new SqliteCommand(
                        "INSERT INTO Students (StudentId, CitizenHash, CitizenLast4Hash, StudentName, Level, Room) VALUES (@id, @hFull, @hLast4, @name, @lvl, @room)",
                        dst, transaction);
                    ins.Parameters.AddWithValue("@id", studentId);
                    ins.Parameters.AddWithValue("@hFull", ComputeStudentCitizenFullHash(studentId, rawCitizen));
                    ins.Parameters.AddWithValue("@hLast4", ComputeStudentCitizenLast4Hash(studentId, rawCitizen));
                    ins.Parameters.AddWithValue("@name", reader["StudentName"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@lvl", level);
                    ins.Parameters.AddWithValue("@room", reader["Room"]?.ToString() ?? string.Empty);
                    ins.ExecuteNonQuery();
                    studentsExported++;
                }
            }

            // 6. คัดลอกผลคะแนน
            if (includeProjects && exportedProjectIds.Count > 0)
            {
                string resSql = projectId.HasValue
                    ? "SELECT ProjectId, SubjectCode, StudentId, Score, COALESCE(ImportedDate, '') AS ImportedDate FROM ExamResults WHERE ProjectId = @pid OR ProjectId = 0"
                    : "SELECT ProjectId, SubjectCode, StudentId, Score, COALESCE(ImportedDate, '') AS ImportedDate FROM ExamResults";

                int fallbackPid = projectId ?? exportedProjectIds.First();

                using var cmd = new SqliteCommand(resSql, src);
                if (projectId.HasValue) cmd.Parameters.AddWithValue("@pid", projectId.Value);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    int rawPid = Convert.ToInt32(reader["ProjectId"]);
                    int effectivePid = rawPid == 0 ? fallbackPid : rawPid;
                    string code = reader["SubjectCode"]?.ToString() ?? string.Empty;

                    if (!exportedProjectIds.Contains(effectivePid)) continue;
                    if (projectSubjectPairs.Count > 0 && !projectSubjectPairs.Contains($"{effectivePid}|{code}")) continue;

                    using var ins = new SqliteCommand(
                        "INSERT INTO ExamResults (ProjectId, SubjectCode, StudentId, Score, ImportedDate) VALUES (@pid, @code, @sid, @score, @dt)",
                        dst, transaction);
                    ins.Parameters.AddWithValue("@pid", effectivePid);
                    ins.Parameters.AddWithValue("@code", code);
                    ins.Parameters.AddWithValue("@sid", reader["StudentId"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@score", Convert.ToDouble(reader["Score"]));
                    ins.Parameters.AddWithValue("@dt", reader["ImportedDate"]?.ToString() ?? string.Empty);
                    ins.ExecuteNonQuery();
                    resultsExported++;
                }
            }

            transaction.Commit();
            SqliteConnection.ClearAllPools();

            return (projectsExported, subjectsExported, studentsExported, resultsExported);
        }
    }
}
