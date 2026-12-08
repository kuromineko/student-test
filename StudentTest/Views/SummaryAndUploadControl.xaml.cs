using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using StudentTest.Services;

namespace StudentTest.Views
{
    public class SummaryProjectItem
    {
        public int ProjectId { get; set; }
        public string ProjectName { get; set; } = string.Empty;
        public string AcademicYear { get; set; } = string.Empty;
        public string Semester { get; set; } = string.Empty;
        public string DisplayText => $"{ProjectName} ({Semester}/{AcademicYear})";
    }

    public class SubjectStatusModel
    {
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string ClassLevel { get; set; } = string.Empty;
        public string TeacherName { get; set; } = string.Empty;
        public int TotalQuestions { get; set; }
        public int GradedCount { get; set; }
        public int TotalStudents { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public partial class SummaryAndUploadControl : UserControl
    {
        private readonly string _dbPath;

        public SummaryAndUploadControl(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;

            InitializeResultTable();
            LoadProjects();
        }

        private void InitializeResultTable()
        {
            SchoolDatabaseService.EnsureSchema(_dbPath);
        }

        private void LoadProjects()
        {
            try
            {
                List<SummaryProjectItem> projects = new List<SummaryProjectItem>();
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string query = "SELECT ProjectId, ProjectName, AcademicYear, Semester FROM ExamProjects ORDER BY ProjectId DESC";
                    using (var cmd = new SqliteCommand(query, connection))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            projects.Add(new SummaryProjectItem
                            {
                                ProjectId = Convert.ToInt32(reader["ProjectId"]),
                                ProjectName = reader["ProjectName"]?.ToString() ?? string.Empty,
                                AcademicYear = reader["AcademicYear"]?.ToString() ?? string.Empty,
                                Semester = reader["Semester"]?.ToString() ?? string.Empty
                            });
                        }
                    }
                }
                CmbProjects.ItemsSource = projects;
                CmbProjects.DisplayMemberPath = "DisplayText";

                if (projects.Count > 0)
                {
                    CmbProjects.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("โหลดโครงการไม่สำเร็จ: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CmbProjects_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbProjects.SelectedItem is SummaryProjectItem selectedProject)
            {
                LoadSubjectStatus(selectedProject.ProjectId);
            }
        }

        private void LoadSubjectStatus(int projectId)
        {
            try
            {
                List<SubjectStatusModel> statusList = new List<SubjectStatusModel>();
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string query = @"
                        SELECT es.SubjectCode,
                               es.SubjectName,
                               es.ClassLevel,
                               COALESCE(es.TeacherName, '') AS TeacherName,
                               COALESCE(es.TotalQuestions, 0) AS TotalQuestions,
                               (SELECT COUNT(DISTINCT er.StudentId)
                                FROM ExamResults er
                                WHERE er.SubjectCode = es.SubjectCode
                                  AND (er.ProjectId = es.ProjectId OR er.ProjectId = 0)) AS GradedCount,
                               (SELECT COUNT(*)
                                FROM Students s
                                WHERE s.Level = es.ClassLevel) AS TotalStudents
                        FROM ExamSubjects es
                        WHERE es.ProjectId = @projectId
                        ORDER BY es.SubjectCode";

                    using (var cmd = new SqliteCommand(query, connection))
                    {
                        cmd.Parameters.AddWithValue("@projectId", projectId);
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                int graded = Convert.ToInt32(reader["GradedCount"]);
                                int totalStu = Convert.ToInt32(reader["TotalStudents"]);

                                string currentStatus = graded > 0
                                    ? $"ส่งผลแล้ว ({graded}/{totalStu} คน)"
                                    : "รอผลสอบ";

                                statusList.Add(new SubjectStatusModel
                                {
                                    SubjectCode = reader["SubjectCode"]?.ToString() ?? string.Empty,
                                    SubjectName = reader["SubjectName"]?.ToString() ?? string.Empty,
                                    ClassLevel = reader["ClassLevel"]?.ToString() ?? string.Empty,
                                    TeacherName = reader["TeacherName"]?.ToString() ?? string.Empty,
                                    TotalQuestions = Convert.ToInt32(reader["TotalQuestions"]),
                                    GradedCount = graded,
                                    TotalStudents = totalStu,
                                    Status = currentStatus
                                });
                            }
                        }
                    }
                }
                DgSubjectStatus.ItemsSource = statusList;
            }
            catch (Exception ex)
            {
                MessageBox.Show("โหลดข้อมูลไม่สำเร็จ: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnImportTeacherResult_Click(object sender, RoutedEventArgs e)
        {
            if (CmbProjects.SelectedItem is not SummaryProjectItem selectedProject)
            {
                MessageBox.Show("กรุณาเลือกโครงการสอบก่อนนำเข้าผลสอบครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Title = "เลือกไฟล์ผลสอบจากครูผู้สอน (.STDB)",
                Filter = "StudentTest Database (*.STDB)|*.STDB",
                Multiselect = true
            };

            if (openFileDialog.ShowDialog() != true)
            {
                return;
            }

            try
            {
                int totalImported = 0;
                int attImported = 0;
                int gradeImported = 0;
                int filesProcessed = 0;

                using (var masterConn = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    masterConn.Open();
                    SchoolDatabaseService.EnsureSchema(masterConn);

                    using var transaction = masterConn.BeginTransaction();

                    foreach (string filePath in openFileDialog.FileNames)
                    {
                        using var teacherConn = new SqliteConnection($"Data Source={filePath}");
                        teacherConn.Open();
                        SchoolDatabaseService.EnsureSchema(teacherConn);

                        // 1. นำเข้าคะแนนสอบ ExamResults
                        using (var readCmd = new SqliteCommand("SELECT SubjectCode, StudentId, Score FROM ExamResults", teacherConn))
                        using (var reader = readCmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                string subjectCode = reader["SubjectCode"]?.ToString() ?? string.Empty;
                                string studentId = reader["StudentId"]?.ToString() ?? string.Empty;
                                double score = Convert.ToDouble(reader["Score"]);

                                if (string.IsNullOrWhiteSpace(subjectCode) || string.IsNullOrWhiteSpace(studentId))
                                {
                                    continue;
                                }

                                using (var delCmd = new SqliteCommand(
                                    "DELETE FROM ExamResults WHERE (ProjectId = @projectId OR ProjectId = 0) AND SubjectCode = @code AND StudentId = @studentId",
                                    masterConn, transaction))
                                {
                                    delCmd.Parameters.AddWithValue("@projectId", selectedProject.ProjectId);
                                    delCmd.Parameters.AddWithValue("@code", subjectCode);
                                    delCmd.Parameters.AddWithValue("@studentId", studentId);
                                    delCmd.ExecuteNonQuery();
                                }

                                using (var insCmd = new SqliteCommand(
                                    "INSERT INTO ExamResults (ProjectId, SubjectCode, StudentId, Score, ImportedDate) VALUES (@projectId, @code, @studentId, @score, CURRENT_TIMESTAMP)",
                                    masterConn, transaction))
                                {
                                    insCmd.Parameters.AddWithValue("@projectId", selectedProject.ProjectId);
                                    insCmd.Parameters.AddWithValue("@code", subjectCode);
                                    insCmd.Parameters.AddWithValue("@studentId", studentId);
                                    insCmd.Parameters.AddWithValue("@score", score);
                                    insCmd.ExecuteNonQuery();
                                }

                                totalImported++;
                            }
                        }

                        // 2. นำเข้าบันทึกเวลาเรียน (AttendanceRecords)
                        using (var attCmd = new SqliteCommand("SELECT SubjectCode, ClassLevel, Room, AttendDate, PeriodNo, StudentId, Status, Note, RecordedBy, UpdatedAt FROM AttendanceRecords", teacherConn))
                        using (var ar = attCmd.ExecuteReader())
                        {
                            while (ar.Read())
                            {
                                using var upAtt = new SqliteCommand(@"
                                    INSERT INTO AttendanceRecords (SubjectCode, ClassLevel, Room, AttendDate, PeriodNo, StudentId, Status, Note, RecordedBy, UpdatedAt)
                                    VALUES (@sc,@lv,@rm,@dt,@p,@sid,@st,@nt,@by,@up)
                                    ON CONFLICT(SubjectCode, AttendDate, PeriodNo, StudentId) DO UPDATE SET
                                        Status=excluded.Status, Note=excluded.Note, RecordedBy=excluded.RecordedBy, UpdatedAt=excluded.UpdatedAt;", masterConn, transaction);
                                upAtt.Parameters.AddWithValue("@sc", ar["SubjectCode"]?.ToString() ?? "");
                                upAtt.Parameters.AddWithValue("@lv", ar["ClassLevel"]?.ToString() ?? "");
                                upAtt.Parameters.AddWithValue("@rm", ar["Room"]?.ToString() ?? "");
                                upAtt.Parameters.AddWithValue("@dt", ar["AttendDate"]?.ToString() ?? "");
                                upAtt.Parameters.AddWithValue("@p", Convert.ToInt32(ar["PeriodNo"]));
                                upAtt.Parameters.AddWithValue("@sid", ar["StudentId"]?.ToString() ?? "");
                                upAtt.Parameters.AddWithValue("@st", ar["Status"]?.ToString() ?? "present");
                                upAtt.Parameters.AddWithValue("@nt", ar["Note"]?.ToString() ?? "");
                                upAtt.Parameters.AddWithValue("@by", ar["RecordedBy"]?.ToString() ?? "");
                                upAtt.Parameters.AddWithValue("@up", ar["UpdatedAt"]?.ToString() ?? "");
                                upAtt.ExecuteNonQuery();
                                attImported++;
                            }
                        }

                        // 3. นำเข้าโครงสร้างและคะแนนเก็บ/เกรด ปพ.5 (GradeStructures & GradeRecords)
                        var structMap = new Dictionary<int, int>();
                        using (var gsCmd = new SqliteCommand("SELECT * FROM GradeStructures", teacherConn))
                        using (var gsr = gsCmd.ExecuteReader())
                        {
                            while (gsr.Read())
                            {
                                int srcId = Convert.ToInt32(gsr["Id"]);
                                string sSem = gsr["Semester"]?.ToString() ?? "1";
                                string sYr = gsr["AcademicYear"]?.ToString() ?? "";
                                string sCode = gsr["SubjectCode"]?.ToString() ?? "";
                                string sLvl = gsr["ClassLevel"]?.ToString() ?? "";

                                using (var upGs = new SqliteCommand(@"
                                    INSERT INTO GradeStructures (Semester, AcademicYear, SubjectCode, SubjectName, ClassLevel, TeacherCode, TeacherName, Credits, WCollect1, WMidterm, WCollect2, WFinal, LabelC1, LabelMid, LabelC2, LabelFin, IsPublished, UpdatedAt)
                                    VALUES (@s,@y,@sc,@sn,@lv,@tc,@tn,@cr,@w1,@wm,@w2,@wf,@l1,@lm,@l2,@lf,0,@up)
                                    ON CONFLICT(Semester, AcademicYear, SubjectCode, ClassLevel) DO UPDATE SET
                                        SubjectName=excluded.SubjectName, TeacherCode=excluded.TeacherCode, TeacherName=excluded.TeacherName,
                                        Credits=excluded.Credits, WCollect1=excluded.WCollect1, WMidterm=excluded.WMidterm,
                                        WCollect2=excluded.WCollect2, WFinal=excluded.WFinal, UpdatedAt=excluded.UpdatedAt;", masterConn, transaction))
                                {
                                    upGs.Parameters.AddWithValue("@s", sSem);
                                    upGs.Parameters.AddWithValue("@y", sYr);
                                    upGs.Parameters.AddWithValue("@sc", sCode);
                                    upGs.Parameters.AddWithValue("@sn", gsr["SubjectName"]?.ToString() ?? "");
                                    upGs.Parameters.AddWithValue("@lv", sLvl);
                                    upGs.Parameters.AddWithValue("@tc", gsr["TeacherCode"]?.ToString() ?? "");
                                    upGs.Parameters.AddWithValue("@tn", gsr["TeacherName"]?.ToString() ?? "");
                                    upGs.Parameters.AddWithValue("@cr", Convert.ToDouble(gsr["Credits"]));
                                    upGs.Parameters.AddWithValue("@w1", Convert.ToDouble(gsr["WCollect1"]));
                                    upGs.Parameters.AddWithValue("@wm", Convert.ToDouble(gsr["WMidterm"]));
                                    upGs.Parameters.AddWithValue("@w2", Convert.ToDouble(gsr["WCollect2"]));
                                    upGs.Parameters.AddWithValue("@wf", Convert.ToDouble(gsr["WFinal"]));
                                    upGs.Parameters.AddWithValue("@l1", gsr["LabelC1"]?.ToString() ?? "เก็บก่อนกลางภาค");
                                    upGs.Parameters.AddWithValue("@lm", gsr["LabelMid"]?.ToString() ?? "สอบกลางภาค");
                                    upGs.Parameters.AddWithValue("@l2", gsr["LabelC2"]?.ToString() ?? "เก็บหลังกลางภาค");
                                    upGs.Parameters.AddWithValue("@lf", gsr["LabelFin"]?.ToString() ?? "สอบปลายภาค");
                                    upGs.Parameters.AddWithValue("@up", gsr["UpdatedAt"]?.ToString() ?? "");
                                    upGs.ExecuteNonQuery();
                                }

                                using var findGs = new SqliteCommand("SELECT Id FROM GradeStructures WHERE Semester=@s AND AcademicYear=@y AND SubjectCode=@sc AND ClassLevel=@lv LIMIT 1", masterConn, transaction);
                                findGs.Parameters.AddWithValue("@s", sSem);
                                findGs.Parameters.AddWithValue("@y", sYr);
                                findGs.Parameters.AddWithValue("@sc", sCode);
                                findGs.Parameters.AddWithValue("@lv", sLvl);
                                structMap[srcId] = Convert.ToInt32(findGs.ExecuteScalar());
                            }
                        }

                        if (structMap.Count > 0)
                        {
                            using var grCmd = new SqliteCommand("SELECT * FROM GradeRecords", teacherConn);
                            using var grr = grCmd.ExecuteReader();
                            while (grr.Read())
                            {
                                int srcSid = Convert.ToInt32(grr["StructureId"]);
                                if (!structMap.TryGetValue(srcSid, out int dstSid)) continue;

                                using var upGr = new SqliteCommand(@"
                                    INSERT INTO GradeRecords (StructureId, StudentId, SCollect1, SMidterm, SCollect2, SFinal, TotalScore, GradeCode, SpecialStatus, Note, UpdatedAt)
                                    VALUES (@stid,@sid,@c1,@m,@c2,@f,@tot,@g,@sp,@nt,@up)
                                    ON CONFLICT(StructureId, StudentId) DO UPDATE SET
                                        SCollect1=excluded.SCollect1, SMidterm=excluded.SMidterm, SCollect2=excluded.SCollect2, SFinal=excluded.SFinal,
                                        TotalScore=excluded.TotalScore, GradeCode=excluded.GradeCode, SpecialStatus=excluded.SpecialStatus, Note=excluded.Note, UpdatedAt=excluded.UpdatedAt;", masterConn, transaction);
                                upGr.Parameters.AddWithValue("@stid", dstSid);
                                upGr.Parameters.AddWithValue("@sid", grr["StudentId"]?.ToString() ?? "");
                                upGr.Parameters.AddWithValue("@c1", Convert.ToDouble(grr["SCollect1"]));
                                upGr.Parameters.AddWithValue("@m", Convert.ToDouble(grr["SMidterm"]));
                                upGr.Parameters.AddWithValue("@c2", Convert.ToDouble(grr["SCollect2"]));
                                upGr.Parameters.AddWithValue("@f", Convert.ToDouble(grr["SFinal"]));
                                upGr.Parameters.AddWithValue("@tot", Convert.ToDouble(grr["TotalScore"]));
                                upGr.Parameters.AddWithValue("@g", grr["GradeCode"]?.ToString() ?? "0");
                                upGr.Parameters.AddWithValue("@sp", grr["SpecialStatus"]?.ToString() ?? "");
                                upGr.Parameters.AddWithValue("@nt", grr["Note"]?.ToString() ?? "");
                                upGr.Parameters.AddWithValue("@up", grr["UpdatedAt"]?.ToString() ?? "");
                                upGr.ExecuteNonQuery();
                                gradeImported++;
                            }
                        }

                        filesProcessed++;
                    }

                    transaction.Commit();
                }

                LoadSubjectStatus(selectedProject.ProjectId);
                MessageBox.Show($"นำเข้าข้อมูลจากไฟล์ครูเรียบร้อยแล้ว!\n- ไฟล์ที่นำเข้า: {filesProcessed} ไฟล์\n- คะแนนสอบ (ExamResults): {totalImported} รายการ\n- บันทึกเวลาเรียน (Attendance): {attImported} รายการ\n- คะแนนเก็บ/เกรด ปพ.5 (Grades): {gradeImported} รายการ",
                                "นำเข้าสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการนำเข้าผลสอบ: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnExportExcel_Click(object sender, RoutedEventArgs e)
        {
            if (CmbProjects.SelectedItem is not SummaryProjectItem selectedProject)
            {
                MessageBox.Show("กรุณาเลือกโครงการสอบก่อนส่งออกไฟล์ Excel ครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (DgSubjectStatus.ItemsSource is not List<SubjectStatusModel> subjects || subjects.Count == 0)
            {
                MessageBox.Show("ไม่พบรายวิชาในโครงการสอบนี้", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                Title = "บันทึกไฟล์สรุปผลสอบ (Excel)",
                Filter = "Excel Files (*.xlsx)|*.xlsx",
                FileName = SchoolDatabaseService.SanitizeFileName($"ผลสอบ_{selectedProject.ProjectName}_{selectedProject.Semester}_{selectedProject.AcademicYear}") + ".xlsx"
            };

            if (saveFileDialog.ShowDialog() != true)
            {
                return;
            }

            try
            {
                using var workbook = new XLWorkbook();

                // ชีทที่ 1: สรุปภาพรวมทุกวิชา
                var summarySheet = workbook.Worksheets.Add("สรุปภาพรวม");
                summarySheet.Cell(1, 1).Value = "รหัสวิชา";
                summarySheet.Cell(1, 2).Value = "ชื่อวิชา";
                summarySheet.Cell(1, 3).Value = "ระดับชั้น";
                summarySheet.Cell(1, 4).Value = "ครูผู้สอน";
                summarySheet.Cell(1, 5).Value = "จำนวนข้อ";
                summarySheet.Cell(1, 6).Value = "ตรวจแล้ว (คน)";
                summarySheet.Cell(1, 7).Value = "นักเรียนทั้งหมด (คน)";
                summarySheet.Cell(1, 8).Value = "สถานะ";

                var summaryHeader = summarySheet.Range("A1:H1");
                summaryHeader.Style.Font.Bold = true;
                summaryHeader.Style.Fill.BackgroundColor = XLColor.LightGray;

                using var connection = new SqliteConnection($"Data Source={_dbPath}");
                connection.Open();

                int summaryRow = 2;
                var usedSheetNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "สรุปภาพรวม" };

                foreach (var subj in subjects)
                {
                    summarySheet.Cell(summaryRow, 1).Value = subj.SubjectCode;
                    summarySheet.Cell(summaryRow, 2).Value = subj.SubjectName;
                    summarySheet.Cell(summaryRow, 3).Value = subj.ClassLevel;
                    summarySheet.Cell(summaryRow, 4).Value = subj.TeacherName;
                    summarySheet.Cell(summaryRow, 5).Value = subj.TotalQuestions;
                    summarySheet.Cell(summaryRow, 6).Value = subj.GradedCount;
                    summarySheet.Cell(summaryRow, 7).Value = subj.TotalStudents;
                    summarySheet.Cell(summaryRow, 8).Value = subj.Status;
                    summaryRow++;

                    // สร้างชื่อชีทที่ถูกต้องตามกฎ Excel (ไม่เกิน 31 ตัวอักษรและไม่มีอักขระต้องห้าม)
                    string rawSheetName = $"{subj.SubjectCode}_{subj.ClassLevel}";
                    foreach (char invalid in new[] { '\\', '/', '*', '?', ':', '[', ']' })
                    {
                        rawSheetName = rawSheetName.Replace(invalid, '_');
                    }
                    if (rawSheetName.Length > 31) rawSheetName = rawSheetName.Substring(0, 31);
                    string sheetName = rawSheetName;
                    int suffix = 1;
                    while (!usedSheetNames.Add(sheetName))
                    {
                        string sfx = $"_{suffix++}";
                        sheetName = rawSheetName.Substring(0, Math.Min(rawSheetName.Length, 31 - sfx.Length)) + sfx;
                    }

                    var detailSheet = workbook.Worksheets.Add(sheetName);
                    detailSheet.Cell(1, 1).Value = "รหัสนักเรียน";
                    detailSheet.Cell(1, 2).Value = "ชื่อ-นามสกุล";
                    detailSheet.Cell(1, 3).Value = "ระดับชั้น";
                    detailSheet.Cell(1, 4).Value = "ห้อง";
                    detailSheet.Cell(1, 5).Value = "คะแนนที่ได้";
                    detailSheet.Cell(1, 6).Value = "คะแนนเต็ม";
                    detailSheet.Cell(1, 7).Value = "หมายเหตุ";

                    var detailHeader = detailSheet.Range("A1:G1");
                    detailHeader.Style.Font.Bold = true;
                    detailHeader.Style.Fill.BackgroundColor = XLColor.LightGray;

                    string scoreQuery = @"
                        SELECT s.StudentId, s.StudentName, s.Level, s.Room, er.Score
                        FROM Students s
                        LEFT JOIN ExamResults er
                            ON er.StudentId = s.StudentId
                           AND er.SubjectCode = @code
                           AND (er.ProjectId = @projectId OR er.ProjectId = 0)
                        WHERE s.Level = @level
                        ORDER BY s.Room, s.StudentId";

                    using var cmd = new SqliteCommand(scoreQuery, connection);
                    cmd.Parameters.AddWithValue("@code", subj.SubjectCode);
                    cmd.Parameters.AddWithValue("@projectId", selectedProject.ProjectId);
                    cmd.Parameters.AddWithValue("@level", subj.ClassLevel);

                    int rowIdx = 2;
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {
                        detailSheet.Cell(rowIdx, 1).Value = reader["StudentId"]?.ToString() ?? string.Empty;
                        detailSheet.Cell(rowIdx, 2).Value = reader["StudentName"]?.ToString() ?? string.Empty;
                        detailSheet.Cell(rowIdx, 3).Value = reader["Level"]?.ToString() ?? string.Empty;
                        detailSheet.Cell(rowIdx, 4).Value = reader["Room"]?.ToString() ?? string.Empty;

                        if (reader["Score"] != DBNull.Value)
                        {
                            detailSheet.Cell(rowIdx, 5).Value = Convert.ToDouble(reader["Score"]);
                            detailSheet.Cell(rowIdx, 7).Value = "เข้าสอบ";
                        }
                        else
                        {
                            detailSheet.Cell(rowIdx, 5).Value = "-";
                            detailSheet.Cell(rowIdx, 7).Value = "ขาดสอบ / ยังไม่ตรวจ";
                        }
                        detailSheet.Cell(rowIdx, 6).Value = subj.TotalQuestions;
                        rowIdx++;
                    }

                    detailSheet.Columns().AdjustToContents();
                }

                summarySheet.Columns().AdjustToContents();
                workbook.SaveAs(saveFileDialog.FileName);

                MessageBox.Show($"ส่งออกไฟล์ Excel สำเร็จเรียบร้อยแล้ว!\n\nตำแหน่งไฟล์: {saveFileDialog.FileName}",
                                "ส่งออกสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการส่งออก Excel: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
