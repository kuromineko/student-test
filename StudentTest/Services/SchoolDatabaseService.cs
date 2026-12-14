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

                CREATE TABLE IF NOT EXISTS SubjectGroups (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    GroupCode TEXT NOT NULL UNIQUE,
                    GroupName TEXT NOT NULL,
                    SortOrder INTEGER NOT NULL DEFAULT 0,
                    CreatedAt TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE IF NOT EXISTS Subjects (
                    SubjectCode TEXT PRIMARY KEY,
                    SubjectName TEXT NOT NULL,
                    Level TEXT NOT NULL,
                    GroupId INTEGER NOT NULL DEFAULT 0,
                    SubjectType TEXT NOT NULL DEFAULT 'พื้นฐาน',
                    Credits REAL NOT NULL DEFAULT 1.0
                );

                CREATE TABLE IF NOT EXISTS CourseRegistrations (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Semester TEXT NOT NULL DEFAULT '1',
                    AcademicYear TEXT NOT NULL DEFAULT '',
                    ClassLevel TEXT NOT NULL DEFAULT '',
                    Room TEXT NOT NULL DEFAULT '',
                    SubjectCode TEXT NOT NULL,
                    SubjectName TEXT NOT NULL DEFAULT '',
                    GroupId INTEGER NOT NULL DEFAULT 0,
                    GroupName TEXT NOT NULL DEFAULT '',
                    SubjectType TEXT NOT NULL DEFAULT 'พื้นฐาน',
                    Credits REAL NOT NULL DEFAULT 1.0,
                    TeacherCode TEXT NOT NULL DEFAULT '',
                    TeacherName TEXT NOT NULL DEFAULT '',
                    Classroom TEXT NOT NULL DEFAULT '',
                    CreatedAt TEXT NOT NULL DEFAULT '',
                    UNIQUE(Semester, AcademicYear, ClassLevel, Room, SubjectCode)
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
                );

                CREATE TABLE IF NOT EXISTS PortalSettings (
                    SettingKey TEXT PRIMARY KEY,
                    SettingValue TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE IF NOT EXISTS Announcements (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Title TEXT NOT NULL,
                    Content TEXT NOT NULL,
                    AuthorRole TEXT NOT NULL DEFAULT 'admin',
                    AuthorCode TEXT NOT NULL DEFAULT '',
                    AuthorName TEXT NOT NULL DEFAULT '',
                    TargetAudience TEXT NOT NULL DEFAULT 'all',
                    TargetLevel TEXT NOT NULL DEFAULT '',
                    TargetRoom TEXT NOT NULL DEFAULT '',
                    IsPinned INTEGER NOT NULL DEFAULT 0,
                    IsActive INTEGER NOT NULL DEFAULT 1,
                    CreatedAt TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE IF NOT EXISTS ClassTimetables (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Semester TEXT NOT NULL DEFAULT '1',
                    AcademicYear TEXT NOT NULL DEFAULT '',
                    DayOfWeek INTEGER NOT NULL,
                    PeriodNo INTEGER NOT NULL,
                    StartTime TEXT NOT NULL DEFAULT '',
                    EndTime TEXT NOT NULL DEFAULT '',
                    ClassLevel TEXT NOT NULL,
                    Room TEXT NOT NULL DEFAULT '',
                    SubjectCode TEXT NOT NULL DEFAULT '',
                    SubjectName TEXT NOT NULL DEFAULT '',
                    TeacherCode TEXT NOT NULL DEFAULT '',
                    TeacherName TEXT NOT NULL DEFAULT '',
                    Classroom TEXT NOT NULL DEFAULT '',
                    CreatedAt TEXT NOT NULL DEFAULT '',
                    UNIQUE(Semester, AcademicYear, DayOfWeek, PeriodNo, ClassLevel, Room)
                );

                CREATE TABLE IF NOT EXISTS ExamSchedules (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    ProjectId INTEGER NOT NULL DEFAULT 0,
                    ExamDate TEXT NOT NULL,
                    StartTime TEXT NOT NULL DEFAULT '09:00',
                    EndTime TEXT NOT NULL DEFAULT '10:00',
                    ClassLevel TEXT NOT NULL DEFAULT '',
                    SubjectCode TEXT NOT NULL DEFAULT '',
                    SubjectName TEXT NOT NULL DEFAULT '',
                    ExamRoom TEXT NOT NULL DEFAULT '',
                    ProctorName TEXT NOT NULL DEFAULT '',
                    Note TEXT NOT NULL DEFAULT '',
                    CreatedAt TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE IF NOT EXISTS AttendanceRecords (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    SubjectCode TEXT NOT NULL,
                    ClassLevel TEXT NOT NULL DEFAULT '',
                    Room TEXT NOT NULL DEFAULT '',
                    AttendDate TEXT NOT NULL,
                    PeriodNo INTEGER NOT NULL DEFAULT 1,
                    StudentId TEXT NOT NULL,
                    Status TEXT NOT NULL DEFAULT 'present',
                    Note TEXT NOT NULL DEFAULT '',
                    RecordedBy TEXT NOT NULL DEFAULT '',
                    UpdatedAt TEXT NOT NULL DEFAULT '',
                    UNIQUE(SubjectCode, AttendDate, PeriodNo, StudentId)
                );

                CREATE TABLE IF NOT EXISTS GradeStructures (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Semester TEXT NOT NULL DEFAULT '1',
                    AcademicYear TEXT NOT NULL DEFAULT '',
                    SubjectCode TEXT NOT NULL,
                    SubjectName TEXT NOT NULL DEFAULT '',
                    ClassLevel TEXT NOT NULL DEFAULT '',
                    TeacherCode TEXT NOT NULL DEFAULT '',
                    TeacherName TEXT NOT NULL DEFAULT '',
                    Credits REAL NOT NULL DEFAULT 1.0,
                    WCollect1 REAL NOT NULL DEFAULT 20,
                    WMidterm REAL NOT NULL DEFAULT 20,
                    WCollect2 REAL NOT NULL DEFAULT 30,
                    WFinal REAL NOT NULL DEFAULT 30,
                    LabelC1 TEXT NOT NULL DEFAULT 'เก็บก่อนกลางภาค',
                    LabelMid TEXT NOT NULL DEFAULT 'สอบกลางภาค',
                    LabelC2 TEXT NOT NULL DEFAULT 'เก็บหลังกลางภาค',
                    LabelFin TEXT NOT NULL DEFAULT 'สอบปลายภาค',
                    IsPublished INTEGER NOT NULL DEFAULT 0,
                    UpdatedAt TEXT NOT NULL DEFAULT '',
                    UNIQUE(Semester, AcademicYear, SubjectCode, ClassLevel)
                );

                CREATE TABLE IF NOT EXISTS GradeRecords (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    StructureId INTEGER NOT NULL,
                    StudentId TEXT NOT NULL,
                    SCollect1 REAL NOT NULL DEFAULT 0,
                    SMidterm REAL NOT NULL DEFAULT 0,
                    SCollect2 REAL NOT NULL DEFAULT 0,
                    SFinal REAL NOT NULL DEFAULT 0,
                    TotalScore REAL NOT NULL DEFAULT 0,
                    GradeCode TEXT NOT NULL DEFAULT '0',
                    SpecialStatus TEXT NOT NULL DEFAULT '',
                    Note TEXT NOT NULL DEFAULT '',
                    UpdatedAt TEXT NOT NULL DEFAULT '',
                    UNIQUE(StructureId, StudentId),
                    FOREIGN KEY (StructureId) REFERENCES GradeStructures(Id) ON DELETE CASCADE
                );

                CREATE INDEX IF NOT EXISTS idx_tt_class ON ClassTimetables(Semester, AcademicYear, ClassLevel, Room);
                CREATE INDEX IF NOT EXISTS idx_tt_teacher ON ClassTimetables(Semester, AcademicYear, TeacherCode);
                CREATE INDEX IF NOT EXISTS idx_att_subj ON AttendanceRecords(SubjectCode, AttendDate);
                CREATE INDEX IF NOT EXISTS idx_grade_rec_stu ON GradeRecords(StudentId);
                CREATE INDEX IF NOT EXISTS idx_creg_class ON CourseRegistrations(Semester, AcademicYear, ClassLevel, Room);
                CREATE INDEX IF NOT EXISTS idx_creg_teacher ON CourseRegistrations(Semester, AcademicYear, TeacherCode);

                CREATE TABLE IF NOT EXISTS PromotionLogs (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    AcademicYear TEXT NOT NULL DEFAULT '',
                    MovedCount INTEGER NOT NULL DEFAULT 0,
                    GraduatedCount INTEGER NOT NULL DEFAULT 0,
                    ExcludedCount INTEGER NOT NULL DEFAULT 0,
                    SummaryText TEXT NOT NULL DEFAULT '',
                    BackupFile TEXT NOT NULL DEFAULT '',
                    CreatedAt TEXT NOT NULL DEFAULT ''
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
            EnsureColumn(connection, "Subjects", "GroupId", "INTEGER NOT NULL DEFAULT 0");
            EnsureColumn(connection, "Subjects", "SubjectType", "TEXT NOT NULL DEFAULT 'พื้นฐาน'");
            EnsureColumn(connection, "Subjects", "Credits", "REAL NOT NULL DEFAULT 1.0");

            SeedDefaultSubjectGroups(connection);
            BackfillSubjectGroups(connection);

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

        private static void SeedDefaultSubjectGroups(SqliteConnection connection)
        {
            using var cntCmd = new SqliteCommand("SELECT COUNT(*) FROM SubjectGroups;", connection);
            long count = Convert.ToInt64(cntCmd.ExecuteScalar() ?? 0);
            if (count > 0) return;

            var defaults = new (string Code, string Name, int Order)[]
            {
                ("01", "ภาษาไทย", 1),
                ("02", "คณิตศาสตร์", 2),
                ("03", "วิทยาศาสตร์และเทคโนโลยี", 3),
                ("04", "สังคมศึกษา ศาสนา และวัฒนธรรม", 4),
                ("05", "สุขศึกษาและพลศึกษา", 5),
                ("06", "ศิลปะ", 6),
                ("07", "การงานอาชีพ", 7),
                ("08", "ภาษาต่างประเทศ", 8),
                ("09", "กิจกรรมพัฒนาผู้เรียน / อื่นๆ", 9),
            };
            string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            foreach (var d in defaults)
            {
                using var ins = new SqliteCommand(
                    "INSERT OR IGNORE INTO SubjectGroups (GroupCode, GroupName, SortOrder, CreatedAt) VALUES (@c, @n, @o, @t);",
                    connection);
                ins.Parameters.AddWithValue("@c", d.Code);
                ins.Parameters.AddWithValue("@n", d.Name);
                ins.Parameters.AddWithValue("@o", d.Order);
                ins.Parameters.AddWithValue("@t", now);
                ins.ExecuteNonQuery();
            }
        }

        public static string GuessGroupCodeBySubjectCode(string? subjectCode)
        {
            string s = (subjectCode ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(s)) return string.Empty;
            char ch = s[0];
            return ch switch
            {
                'ท' => "01",
                'ค' => "02",
                'ว' => "03",
                'ส' => "04",
                'พ' => "05",
                'ศ' => "06",
                'ง' => "07",
                'อ' or 'จ' or 'ฝ' or 'ญ' => "08",
                'ก' => "09",
                _ => string.Empty
            };
        }

        public static int GuessSubjectGroupIdByCode(SqliteConnection connection, string? subjectCode)
        {
            string gCode = GuessGroupCodeBySubjectCode(subjectCode);
            if (string.IsNullOrEmpty(gCode)) return 0;
            using var cmd = new SqliteCommand("SELECT Id FROM SubjectGroups WHERE GroupCode = @c LIMIT 1;", connection);
            cmd.Parameters.AddWithValue("@c", gCode);
            object? val = cmd.ExecuteScalar();
            return val != null && val != DBNull.Value ? Convert.ToInt32(val) : 0;
        }

        private static void BackfillSubjectGroups(SqliteConnection connection)
        {
            var pending = new List<string>();
            using (var cmd = new SqliteCommand("SELECT SubjectCode FROM Subjects WHERE COALESCE(GroupId, 0) = 0;", connection))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    string sc = r["SubjectCode"]?.ToString() ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(sc)) pending.Add(sc);
                }
            }
            foreach (var sc in pending)
            {
                int gid = GuessSubjectGroupIdByCode(connection, sc);
                if (gid > 0)
                {
                    using var upd = new SqliteCommand("UPDATE Subjects SET GroupId = @gid WHERE SubjectCode = @sc;", connection);
                    upd.Parameters.AddWithValue("@gid", gid);
                    upd.Parameters.AddWithValue("@sc", sc);
                    upd.ExecuteNonQuery();
                }
            }
        }

        public static List<StudentTest.Models.SubjectGroupModel> GetSubjectGroups(string dbPath)
        {
            var list = new List<StudentTest.Models.SubjectGroupModel>();
            using var conn = new SqliteConnection($"Data Source={dbPath}");
            conn.Open();
            EnsureSchema(conn);
            string sql = @"
                SELECT g.Id, g.GroupCode, g.GroupName, g.SortOrder,
                       (SELECT COUNT(*) FROM Subjects s WHERE s.GroupId = g.Id) AS SubjectCount
                FROM SubjectGroups g
                ORDER BY g.SortOrder ASC, g.GroupCode ASC, g.Id ASC;";
            using var cmd = new SqliteCommand(sql, conn);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new StudentTest.Models.SubjectGroupModel
                {
                    Id = Convert.ToInt32(r["Id"]),
                    GroupCode = r["GroupCode"]?.ToString() ?? string.Empty,
                    GroupName = r["GroupName"]?.ToString() ?? string.Empty,
                    SortOrder = Convert.ToInt32(r["SortOrder"]),
                    SubjectCount = Convert.ToInt32(r["SubjectCount"])
                });
            }
            return list;
        }

        public static string GetBackupDirectory(string masterDbPath)
        {
            string baseDir = Path.GetDirectoryName(Path.GetFullPath(masterDbPath)) ?? AppContext.BaseDirectory;
            string backupDir = Path.Combine(baseDir, "Backups");
            Directory.CreateDirectory(backupDir);
            return backupDir;
        }

        public static string CreateBackupSnapshot(string masterDbPath, string prefix = "backup", string? customOutputPath = null)
        {
            EnsureSchema(masterDbPath);
            using (var conn = new SqliteConnection($"Data Source={masterDbPath}"))
            {
                conn.Open();
                try
                {
                    using var cp = new SqliteCommand("PRAGMA wal_checkpoint(TRUNCATE);", conn);
                    cp.ExecuteNonQuery();
                }
                catch { }
            }
            SqliteConnection.ClearAllPools();

            string destPath;
            if (!string.IsNullOrWhiteSpace(customOutputPath))
            {
                destPath = customOutputPath;
            }
            else
            {
                string backupDir = GetBackupDirectory(masterDbPath);
                string baseName = SanitizeFileName(Path.GetFileNameWithoutExtension(masterDbPath));
                string safePref = SanitizeFileName(string.IsNullOrWhiteSpace(prefix) ? "backup" : prefix);
                destPath = Path.Combine(backupDir, $"{baseName}_{safePref}_{DateTime.Now:yyyyMMdd_HHmmss}.STDB");
            }

            File.Copy(masterDbPath, destPath, true);
            return destPath;
        }

        public static string RestoreFromBackup(string masterDbPath, string backupFilePath)
        {
            if (!File.Exists(backupFilePath))
                throw new FileNotFoundException("ไม่พบไฟล์สำรองข้อมูลที่ต้องการกู้คืน", backupFilePath);

            // ตรวจสอบว่าเป็นไฟล์ SQLite 3 ที่ถูกต้องและมีตารางหลัก
            byte[] header = new byte[16];
            using (var fs = File.OpenRead(backupFilePath))
            {
                if (fs.Read(header, 0, 16) < 16 || Encoding.ASCII.GetString(header) != "SQLite format 3\0")
                    throw new InvalidOperationException("ไฟล์ที่เลือกไม่ใช่ไฟล์ฐานข้อมูล .STDB (SQLite 3) ที่ถูกต้อง");
            }

            using (var testConn = new SqliteConnection($"Data Source={backupFilePath};Mode=ReadOnly"))
            {
                testConn.Open();
                using var cmd = new SqliteCommand("SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('MasterSchoolInfo','Students','Users')", testConn);
                long cnt = Convert.ToInt64(cmd.ExecuteScalar() ?? 0);
                if (cnt < 2)
                    throw new InvalidOperationException("ไฟล์นี้ไม่ใช่ฐานข้อมูลหลักของ StudentTest Desktop (ไม่พบตารางข้อมูลโรงเรียน/นักเรียน)");
            }

            // สำรองข้อมูลปัจจุบันเก็บไว้ก่อนกู้คืนเสมอ
            string safetyPath = CreateBackupSnapshot(masterDbPath, "pre_restore");

            SqliteConnection.ClearAllPools();
            try { if (File.Exists(masterDbPath + "-wal")) File.Delete(masterDbPath + "-wal"); } catch { }
            try { if (File.Exists(masterDbPath + "-shm")) File.Delete(masterDbPath + "-shm"); } catch { }

            File.Copy(backupFilePath, masterDbPath, true);
            EnsureSchema(masterDbPath);
            return safetyPath;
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

                // 7. เก็บเฉพาะตารางสอน, ลงทะเบียนเรียน, เช็คชื่อ, เก็บคะแนน/เกรด, ตารางสอบ และประกาศที่เกี่ยวข้องกับครูคนนี้
                if (!string.IsNullOrWhiteSpace(teacherCode))
                {
                    using var cmdTt = new SqliteCommand("DELETE FROM ClassTimetables WHERE TeacherCode != @tc;", connection);
                    cmdTt.Parameters.AddWithValue("@tc", teacherCode.Trim());
                    cmdTt.ExecuteNonQuery();

                    using var cmdCr = new SqliteCommand("DELETE FROM CourseRegistrations WHERE TeacherCode != @tc;", connection);
                    cmdCr.Parameters.AddWithValue("@tc", teacherCode.Trim());
                    cmdCr.ExecuteNonQuery();
                }

                using (var cmdAtt = new SqliteCommand("DELETE FROM AttendanceRecords WHERE SubjectCode NOT IN (SELECT DISTINCT SubjectCode FROM ExamSubjects UNION SELECT DISTINCT SubjectCode FROM CourseRegistrations);", connection))
                {
                    cmdAtt.ExecuteNonQuery();
                }

                using (var cmdGr = new SqliteCommand("DELETE FROM GradeRecords WHERE StructureId NOT IN (SELECT Id FROM GradeStructures WHERE SubjectCode IN (SELECT DISTINCT SubjectCode FROM ExamSubjects UNION SELECT DISTINCT SubjectCode FROM CourseRegistrations));", connection))
                {
                    cmdGr.ExecuteNonQuery();
                }
                using (var cmdGs = new SqliteCommand("DELETE FROM GradeStructures WHERE SubjectCode NOT IN (SELECT DISTINCT SubjectCode FROM ExamSubjects UNION SELECT DISTINCT SubjectCode FROM CourseRegistrations);", connection))
                {
                    cmdGs.ExecuteNonQuery();
                }

                using (var cmdSc = new SqliteCommand("DELETE FROM ExamSchedules WHERE ProjectId != @pid AND ProjectId != 0;", connection))
                {
                    cmdSc.Parameters.AddWithValue("@pid", projectId);
                    cmdSc.ExecuteNonQuery();
                }

                using (var cmdAnn = new SqliteCommand("DELETE FROM Announcements WHERE IsActive = 0;", connection))
                {
                    cmdAnn.ExecuteNonQuery();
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
                );

                CREATE TABLE PortalSettings (
                    SettingKey TEXT PRIMARY KEY,
                    SettingValue TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE SubjectGroups (
                    GroupCode TEXT NOT NULL UNIQUE,
                    GroupName TEXT NOT NULL,
                    SortOrder INTEGER NOT NULL DEFAULT 0,
                    CreatedAt TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE CourseRegistrations (
                    Semester TEXT NOT NULL,
                    AcademicYear TEXT NOT NULL,
                    ClassLevel TEXT NOT NULL,
                    Room TEXT NOT NULL DEFAULT '',
                    SubjectCode TEXT NOT NULL,
                    SubjectName TEXT NOT NULL DEFAULT '',
                    GroupName TEXT NOT NULL DEFAULT '',
                    SubjectType TEXT NOT NULL DEFAULT 'พื้นฐาน',
                    Credits REAL NOT NULL DEFAULT 1.0,
                    TeacherName TEXT NOT NULL DEFAULT '',
                    Classroom TEXT NOT NULL DEFAULT '',
                    CreatedAt TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE Announcements (
                    Id INTEGER PRIMARY KEY,
                    Title TEXT NOT NULL,
                    Content TEXT NOT NULL,
                    AuthorRole TEXT NOT NULL DEFAULT 'admin',
                    AuthorName TEXT NOT NULL DEFAULT '',
                    TargetAudience TEXT NOT NULL DEFAULT 'all',
                    TargetLevel TEXT NOT NULL DEFAULT '',
                    TargetRoom TEXT NOT NULL DEFAULT '',
                    IsPinned INTEGER NOT NULL DEFAULT 0,
                    IsActive INTEGER NOT NULL DEFAULT 1,
                    CreatedAt TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE ClassTimetables (
                    Semester TEXT NOT NULL,
                    AcademicYear TEXT NOT NULL,
                    DayOfWeek INTEGER NOT NULL,
                    PeriodNo INTEGER NOT NULL,
                    StartTime TEXT NOT NULL DEFAULT '',
                    EndTime TEXT NOT NULL DEFAULT '',
                    ClassLevel TEXT NOT NULL,
                    Room TEXT NOT NULL DEFAULT '',
                    SubjectCode TEXT NOT NULL DEFAULT '',
                    SubjectName TEXT NOT NULL DEFAULT '',
                    TeacherName TEXT NOT NULL DEFAULT '',
                    Classroom TEXT NOT NULL DEFAULT '',
                    CreatedAt TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE ExamSchedules (
                    ProjectId INTEGER NOT NULL DEFAULT 0,
                    ExamDate TEXT NOT NULL,
                    StartTime TEXT NOT NULL DEFAULT '09:00',
                    EndTime TEXT NOT NULL DEFAULT '10:00',
                    ClassLevel TEXT NOT NULL DEFAULT '',
                    SubjectCode TEXT NOT NULL DEFAULT '',
                    SubjectName TEXT NOT NULL DEFAULT '',
                    ExamRoom TEXT NOT NULL DEFAULT '',
                    ProctorName TEXT NOT NULL DEFAULT '',
                    Note TEXT NOT NULL DEFAULT '',
                    CreatedAt TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE AttendanceRecords (
                    SubjectCode TEXT NOT NULL,
                    ClassLevel TEXT NOT NULL DEFAULT '',
                    Room TEXT NOT NULL DEFAULT '',
                    AttendDate TEXT NOT NULL,
                    PeriodNo INTEGER NOT NULL DEFAULT 1,
                    StudentId TEXT NOT NULL,
                    Status TEXT NOT NULL DEFAULT 'present',
                    Note TEXT NOT NULL DEFAULT '',
                    UpdatedAt TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE GradeStructures (
                    Id INTEGER PRIMARY KEY,
                    Semester TEXT NOT NULL,
                    AcademicYear TEXT NOT NULL,
                    SubjectCode TEXT NOT NULL,
                    SubjectName TEXT NOT NULL DEFAULT '',
                    ClassLevel TEXT NOT NULL DEFAULT '',
                    TeacherName TEXT NOT NULL DEFAULT '',
                    Credits REAL NOT NULL DEFAULT 1.0,
                    WCollect1 REAL NOT NULL DEFAULT 20,
                    WMidterm REAL NOT NULL DEFAULT 20,
                    WCollect2 REAL NOT NULL DEFAULT 30,
                    WFinal REAL NOT NULL DEFAULT 30,
                    LabelC1 TEXT NOT NULL DEFAULT 'เก็บก่อนกลางภาค',
                    LabelMid TEXT NOT NULL DEFAULT 'สอบกลางภาค',
                    LabelC2 TEXT NOT NULL DEFAULT 'เก็บหลังกลางภาค',
                    LabelFin TEXT NOT NULL DEFAULT 'สอบปลายภาค',
                    IsPublished INTEGER NOT NULL DEFAULT 1,
                    UpdatedAt TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE GradeRecords (
                    StructureId INTEGER NOT NULL,
                    StudentId TEXT NOT NULL,
                    SCollect1 REAL NOT NULL DEFAULT 0,
                    SMidterm REAL NOT NULL DEFAULT 0,
                    SCollect2 REAL NOT NULL DEFAULT 0,
                    SFinal REAL NOT NULL DEFAULT 0,
                    TotalScore REAL NOT NULL DEFAULT 0,
                    GradeCode TEXT NOT NULL DEFAULT '0',
                    SpecialStatus TEXT NOT NULL DEFAULT '',
                    Note TEXT NOT NULL DEFAULT '',
                    UpdatedAt TEXT NOT NULL DEFAULT ''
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

            // 2. เขียนลายเซ็นระบุว่าเป็นไฟล์ Web-Export ที่ปลอดภัยเท่านั้น (FormatVersion 2 รองรับตารางสอน/สอบ/ประกาศ/เวลาเรียน/เกรด)
            using (var metaCmd = new SqliteCommand(
                "INSERT INTO WebExportMeta (PackageType, FormatVersion, ExportedDate, ProjectId, SchoolId) VALUES (@pkg, 2, @dt, @pid, @sid)",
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

            // 7. ส่งออกข้อมูลวิชาการสาธารณะสำหรับเว็บ (ตั้งค่าเวลาคาบ, กลุ่มสาระ, ลงทะเบียนเรียนรายห้อง, ประกาศ, ตารางเรียน, ตารางสอบ, เวลาเรียน และเกรด ปพ.5 ที่อนุมัติแล้ว)
            using (var cmd = new SqliteCommand("SELECT GroupCode, GroupName, SortOrder, CreatedAt FROM SubjectGroups ORDER BY SortOrder ASC, GroupCode ASC", src))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    using var ins = new SqliteCommand("INSERT INTO SubjectGroups (GroupCode, GroupName, SortOrder, CreatedAt) VALUES (@c, @n, @o, @dt)", dst, transaction);
                    ins.Parameters.AddWithValue("@c", reader["GroupCode"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@n", reader["GroupName"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@o", Convert.ToInt32(reader["SortOrder"]));
                    ins.Parameters.AddWithValue("@dt", reader["CreatedAt"]?.ToString() ?? string.Empty);
                    ins.ExecuteNonQuery();
                }
            }

            using (var cmd = new SqliteCommand("SELECT Semester, AcademicYear, ClassLevel, Room, SubjectCode, SubjectName, GroupName, SubjectType, Credits, TeacherName, Classroom, CreatedAt FROM CourseRegistrations", src))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    using var ins = new SqliteCommand("INSERT INTO CourseRegistrations (Semester, AcademicYear, ClassLevel, Room, SubjectCode, SubjectName, GroupName, SubjectType, Credits, TeacherName, Classroom, CreatedAt) VALUES (@s,@y,@lv,@rm,@sc,@sn,@gn,@st,@cr,@tn,@cl,@dt)", dst, transaction);
                    ins.Parameters.AddWithValue("@s", reader["Semester"]?.ToString() ?? "1");
                    ins.Parameters.AddWithValue("@y", reader["AcademicYear"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@lv", reader["ClassLevel"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@rm", reader["Room"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@sc", reader["SubjectCode"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@sn", reader["SubjectName"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@gn", reader["GroupName"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@st", reader["SubjectType"]?.ToString() ?? "พื้นฐาน");
                    ins.Parameters.AddWithValue("@cr", Convert.ToDouble(reader["Credits"]));
                    ins.Parameters.AddWithValue("@tn", reader["TeacherName"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@cl", reader["Classroom"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@dt", reader["CreatedAt"]?.ToString() ?? string.Empty);
                    ins.ExecuteNonQuery();
                }
            }

            using (var cmd = new SqliteCommand("SELECT SettingKey, SettingValue FROM PortalSettings WHERE SettingKey IN ('TimetableConfig','SignerName','SignerTitle','DirectorName','DirectorTitle')", src))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    using var ins = new SqliteCommand("INSERT INTO PortalSettings (SettingKey, SettingValue) VALUES (@k, @v)", dst, transaction);
                    ins.Parameters.AddWithValue("@k", reader["SettingKey"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@v", reader["SettingValue"]?.ToString() ?? string.Empty);
                    ins.ExecuteNonQuery();
                }
            }

            using (var cmd = new SqliteCommand("SELECT Id, Title, Content, AuthorRole, AuthorName, TargetAudience, TargetLevel, TargetRoom, IsPinned, IsActive, CreatedAt FROM Announcements WHERE IsActive = 1", src))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    using var ins = new SqliteCommand("INSERT INTO Announcements (Id, Title, Content, AuthorRole, AuthorName, TargetAudience, TargetLevel, TargetRoom, IsPinned, IsActive, CreatedAt) VALUES (@id,@t,@c,@ar,@an,@ta,@tl,@tr,@ip,@ia,@dt)", dst, transaction);
                    ins.Parameters.AddWithValue("@id", Convert.ToInt32(reader["Id"]));
                    ins.Parameters.AddWithValue("@t", reader["Title"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@c", reader["Content"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@ar", reader["AuthorRole"]?.ToString() ?? "admin");
                    ins.Parameters.AddWithValue("@an", reader["AuthorName"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@ta", reader["TargetAudience"]?.ToString() ?? "all");
                    ins.Parameters.AddWithValue("@tl", reader["TargetLevel"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@tr", reader["TargetRoom"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@ip", Convert.ToInt32(reader["IsPinned"]));
                    ins.Parameters.AddWithValue("@ia", Convert.ToInt32(reader["IsActive"]));
                    ins.Parameters.AddWithValue("@dt", reader["CreatedAt"]?.ToString() ?? string.Empty);
                    ins.ExecuteNonQuery();
                }
            }

            using (var cmd = new SqliteCommand("SELECT Semester, AcademicYear, DayOfWeek, PeriodNo, StartTime, EndTime, ClassLevel, Room, SubjectCode, SubjectName, TeacherName, Classroom, CreatedAt FROM ClassTimetables", src))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    using var ins = new SqliteCommand("INSERT INTO ClassTimetables (Semester, AcademicYear, DayOfWeek, PeriodNo, StartTime, EndTime, ClassLevel, Room, SubjectCode, SubjectName, TeacherName, Classroom, CreatedAt) VALUES (@s,@y,@d,@p,@st,@et,@lv,@rm,@sc,@sn,@tn,@cr,@dt)", dst, transaction);
                    ins.Parameters.AddWithValue("@s", reader["Semester"]?.ToString() ?? "1");
                    ins.Parameters.AddWithValue("@y", reader["AcademicYear"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@d", Convert.ToInt32(reader["DayOfWeek"]));
                    ins.Parameters.AddWithValue("@p", Convert.ToInt32(reader["PeriodNo"]));
                    ins.Parameters.AddWithValue("@st", reader["StartTime"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@et", reader["EndTime"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@lv", reader["ClassLevel"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@rm", reader["Room"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@sc", reader["SubjectCode"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@sn", reader["SubjectName"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@tn", reader["TeacherName"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@cr", reader["Classroom"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@dt", reader["CreatedAt"]?.ToString() ?? string.Empty);
                    ins.ExecuteNonQuery();
                }
            }

            if (includeProjects)
            {
                string schedSql = projectId.HasValue
                    ? "SELECT ProjectId, ExamDate, StartTime, EndTime, ClassLevel, SubjectCode, SubjectName, ExamRoom, ProctorName, Note, CreatedAt FROM ExamSchedules WHERE ProjectId = @pid OR ProjectId = 0"
                    : "SELECT ProjectId, ExamDate, StartTime, EndTime, ClassLevel, SubjectCode, SubjectName, ExamRoom, ProctorName, Note, CreatedAt FROM ExamSchedules";
                using var cmd = new SqliteCommand(schedSql, src);
                if (projectId.HasValue) cmd.Parameters.AddWithValue("@pid", projectId.Value);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    using var ins = new SqliteCommand("INSERT INTO ExamSchedules (ProjectId, ExamDate, StartTime, EndTime, ClassLevel, SubjectCode, SubjectName, ExamRoom, ProctorName, Note, CreatedAt) VALUES (@pid,@ed,@st,@et,@lv,@sc,@sn,@rm,@pr,@nt,@dt)", dst, transaction);
                    ins.Parameters.AddWithValue("@pid", Convert.ToInt32(reader["ProjectId"]));
                    ins.Parameters.AddWithValue("@ed", reader["ExamDate"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@st", reader["StartTime"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@et", reader["EndTime"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@lv", reader["ClassLevel"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@sc", reader["SubjectCode"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@sn", reader["SubjectName"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@rm", reader["ExamRoom"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@pr", reader["ProctorName"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@nt", reader["Note"]?.ToString() ?? string.Empty);
                    ins.Parameters.AddWithValue("@dt", reader["CreatedAt"]?.ToString() ?? string.Empty);
                    ins.ExecuteNonQuery();
                }

                // ส่งออกสถิติเวลาเรียนและเกรด ปพ.5 ที่ฝ่ายวิชาการอนุมัติแล้วเท่านั้น
                using (var attCmd = new SqliteCommand("SELECT SubjectCode, ClassLevel, Room, AttendDate, PeriodNo, StudentId, Status, Note, UpdatedAt FROM AttendanceRecords", src))
                using (var attReader = attCmd.ExecuteReader())
                {
                    while (attReader.Read())
                    {
                        using var ins = new SqliteCommand("INSERT INTO AttendanceRecords (SubjectCode, ClassLevel, Room, AttendDate, PeriodNo, StudentId, Status, Note, UpdatedAt) VALUES (@sc,@lv,@rm,@dt,@p,@sid,@st,@nt,@up)", dst, transaction);
                        ins.Parameters.AddWithValue("@sc", attReader["SubjectCode"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@lv", attReader["ClassLevel"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@rm", attReader["Room"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@dt", attReader["AttendDate"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@p", Convert.ToInt32(attReader["PeriodNo"]));
                        ins.Parameters.AddWithValue("@sid", attReader["StudentId"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@st", attReader["Status"]?.ToString() ?? "present");
                        ins.Parameters.AddWithValue("@nt", attReader["Note"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@up", attReader["UpdatedAt"]?.ToString() ?? string.Empty);
                        ins.ExecuteNonQuery();
                    }
                }

                var pubStructIds = new HashSet<int>();
                using (var gsCmd = new SqliteCommand("SELECT Id, Semester, AcademicYear, SubjectCode, SubjectName, ClassLevel, TeacherName, Credits, WCollect1, WMidterm, WCollect2, WFinal, LabelC1, LabelMid, LabelC2, LabelFin, IsPublished, UpdatedAt FROM GradeStructures WHERE IsPublished = 1", src))
                using (var gsReader = gsCmd.ExecuteReader())
                {
                    while (gsReader.Read())
                    {
                        int sid = Convert.ToInt32(gsReader["Id"]);
                        pubStructIds.Add(sid);
                        using var ins = new SqliteCommand("INSERT INTO GradeStructures (Id, Semester, AcademicYear, SubjectCode, SubjectName, ClassLevel, TeacherName, Credits, WCollect1, WMidterm, WCollect2, WFinal, LabelC1, LabelMid, LabelC2, LabelFin, IsPublished, UpdatedAt) VALUES (@id,@s,@y,@sc,@sn,@lv,@tn,@cr,@w1,@wm,@w2,@wf,@l1,@lm,@l2,@lf,@pub,@up)", dst, transaction);
                        ins.Parameters.AddWithValue("@id", sid);
                        ins.Parameters.AddWithValue("@s", gsReader["Semester"]?.ToString() ?? "1");
                        ins.Parameters.AddWithValue("@y", gsReader["AcademicYear"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@sc", gsReader["SubjectCode"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@sn", gsReader["SubjectName"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@lv", gsReader["ClassLevel"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@tn", gsReader["TeacherName"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@cr", Convert.ToDouble(gsReader["Credits"]));
                        ins.Parameters.AddWithValue("@w1", Convert.ToDouble(gsReader["WCollect1"]));
                        ins.Parameters.AddWithValue("@wm", Convert.ToDouble(gsReader["WMidterm"]));
                        ins.Parameters.AddWithValue("@w2", Convert.ToDouble(gsReader["WCollect2"]));
                        ins.Parameters.AddWithValue("@wf", Convert.ToDouble(gsReader["WFinal"]));
                        ins.Parameters.AddWithValue("@l1", gsReader["LabelC1"]?.ToString() ?? "เก็บก่อนกลางภาค");
                        ins.Parameters.AddWithValue("@lm", gsReader["LabelMid"]?.ToString() ?? "สอบกลางภาค");
                        ins.Parameters.AddWithValue("@l2", gsReader["LabelC2"]?.ToString() ?? "เก็บหลังกลางภาค");
                        ins.Parameters.AddWithValue("@lf", gsReader["LabelFin"]?.ToString() ?? "สอบปลายภาค");
                        ins.Parameters.AddWithValue("@pub", 1);
                        ins.Parameters.AddWithValue("@up", gsReader["UpdatedAt"]?.ToString() ?? string.Empty);
                        ins.ExecuteNonQuery();
                    }
                }

                if (pubStructIds.Count > 0)
                {
                    using var grCmd = new SqliteCommand("SELECT StructureId, StudentId, SCollect1, SMidterm, SCollect2, SFinal, TotalScore, GradeCode, SpecialStatus, Note, UpdatedAt FROM GradeRecords", src);
                    using var grReader = grCmd.ExecuteReader();
                    while (grReader.Read())
                    {
                        int stId = Convert.ToInt32(grReader["StructureId"]);
                        if (!pubStructIds.Contains(stId)) continue;
                        using var ins = new SqliteCommand("INSERT INTO GradeRecords (StructureId, StudentId, SCollect1, SMidterm, SCollect2, SFinal, TotalScore, GradeCode, SpecialStatus, Note, UpdatedAt) VALUES (@stid,@sid,@c1,@m,@c2,@f,@tot,@g,@sp,@nt,@up)", dst, transaction);
                        ins.Parameters.AddWithValue("@stid", stId);
                        ins.Parameters.AddWithValue("@sid", grReader["StudentId"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@c1", Convert.ToDouble(grReader["SCollect1"]));
                        ins.Parameters.AddWithValue("@m", Convert.ToDouble(grReader["SMidterm"]));
                        ins.Parameters.AddWithValue("@c2", Convert.ToDouble(grReader["SCollect2"]));
                        ins.Parameters.AddWithValue("@f", Convert.ToDouble(grReader["SFinal"]));
                        ins.Parameters.AddWithValue("@tot", Convert.ToDouble(grReader["TotalScore"]));
                        ins.Parameters.AddWithValue("@g", grReader["GradeCode"]?.ToString() ?? "0");
                        ins.Parameters.AddWithValue("@sp", grReader["SpecialStatus"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@nt", grReader["Note"]?.ToString() ?? string.Empty);
                        ins.Parameters.AddWithValue("@up", grReader["UpdatedAt"]?.ToString() ?? string.Empty);
                        ins.ExecuteNonQuery();
                    }
                }
            }

            transaction.Commit();
            SqliteConnection.ClearAllPools();

            return (projectsExported, subjectsExported, studentsExported, resultsExported);
        }
    }
}
