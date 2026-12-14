using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Microsoft.Data.Sqlite;

namespace StudentTest.Services
{
    public static class AcademicPrintService
    {
        private static readonly Brush NavyBrush = new SolidColorBrush(Color.FromRgb(0x1B, 0x3B, 0x6F));
        private static readonly Brush GoldBrush = new SolidColorBrush(Color.FromRgb(0xC9, 0xA2, 0x27));
        private static readonly Brush HeaderBgBrush = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7));
        private static readonly Brush SoftBgBrush = new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9));
        private static readonly Brush LunchBgBrush = new SolidColorBrush(Color.FromRgb(0xFE, 0xFC, 0xE8));
        private static readonly Brush BorderDarkBrush = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55));
        private static readonly Brush MutedTextBrush = new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69));

        private static FontFamily GetOfficialFont()
        {
            return new FontFamily("TH SarabunPSK, TH Sarabun New, Sarabun, Tahoma");
        }

        private static FlowDocument CreateBaseDoc(bool landscape)
        {
            return new FlowDocument
            {
                PageWidth = landscape ? 1123 : 794,
                PageHeight = landscape ? 794 : 1123,
                ColumnWidth = landscape ? 1123 : 794,
                PagePadding = landscape ? new Thickness(34, 28, 34, 30) : new Thickness(44, 34, 44, 38),
                FontFamily = GetOfficialFont(),
                FontSize = 18,
                Foreground = Brushes.Black,
                Background = Brushes.White
            };
        }

        private static void AddOfficialHeader(FlowDocument doc, SchoolHeaderInfo school, string title, string subtitle = "", bool compact = false)
        {
            // แถบเวลาพิมพ์ด้านขวาบน (สะอาด ไม่มีรหัสสถานศึกษาและไม่มีข้อความโรงเรียนรัฐบาล)
            doc.Blocks.Add(new Paragraph(new Run($"พิมพ์เมื่อ: {AcademicHelper.FormatThaiNowFull()}"))
            {
                FontSize = 14,
                Foreground = MutedTextBrush,
                TextAlignment = TextAlignment.Right,
                Margin = new Thickness(0, 0, 0, compact ? 2 : 4)
            });

            if (school.SchoolLogo != null)
            {
                double sz = compact ? 52 : 64;
                var img = new Image { Source = school.SchoolLogo, Width = sz, Height = sz, Stretch = Stretch.Uniform };
                doc.Blocks.Add(new Paragraph(new InlineUIContainer(img))
                {
                    TextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 2)
                });
            }

            var headerPara = new Paragraph
            {
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, compact ? 6 : 10),
                BorderBrush = NavyBrush,
                BorderThickness = new Thickness(0, 0, 0, 2.5),
                Padding = new Thickness(0, 0, 0, 6)
            };
            headerPara.Inlines.Add(new Run(school.SchoolName + "\n")
            {
                FontSize = compact ? 24 : 26,
                FontWeight = FontWeights.Bold,
                Foreground = NavyBrush
            });
            headerPara.Inlines.Add(new Run(title)
            {
                FontSize = compact ? 20 : 21,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.Black
            });
            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                headerPara.Inlines.Add(new Run("\n" + subtitle)
                {
                    FontSize = compact ? 17 : 18,
                    Foreground = MutedTextBrush
                });
            }
            doc.Blocks.Add(headerPara);
        }

        private static TableCell MakeCell(
            string text,
            bool bold = false,
            TextAlignment align = TextAlignment.Left,
            Brush? bg = null,
            double fontSize = 16.5,
            Brush? fg = null,
            Thickness? padding = null)
        {
            var p = new Paragraph(new Run(text ?? string.Empty))
            {
                TextAlignment = align,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                FontSize = fontSize,
                Foreground = fg ?? Brushes.Black,
                Margin = new Thickness(0),
                LineHeight = fontSize * 1.15
            };
            var cell = new TableCell(p)
            {
                BorderBrush = BorderDarkBrush,
                BorderThickness = new Thickness(0, 0, 1, 1),
                Padding = padding ?? new Thickness(5, 4, 5, 4),
                TextAlignment = align
            };
            if (bg != null) cell.Background = bg;
            return cell;
        }

        private static Table CreateStyledTable(params double[] colWidths)
        {
            var t = new Table
            {
                CellSpacing = 0,
                BorderBrush = BorderDarkBrush,
                BorderThickness = new Thickness(1, 1, 0, 0),
                Margin = new Thickness(0, 4, 0, 10)
            };
            foreach (double w in colWidths)
            {
                t.Columns.Add(w <= 0
                    ? new TableColumn { Width = new GridLength(1, GridUnitType.Star) }
                    : new TableColumn { Width = new GridLength(w) });
            }
            return t;
        }

        private static void AddSignatures(FlowDocument doc, SchoolHeaderInfo school, string? teacherName = null)
        {
            var sigTable = new Table { Margin = new Thickness(0, 22, 0, 0) };
            bool threeTier = !string.IsNullOrWhiteSpace(teacherName);
            int cols = threeTier ? 3 : 2;
            for (int i = 0; i < cols; i++)
                sigTable.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });

            var rg = new TableRowGroup();
            var row = new TableRow();

            if (threeTier)
            {
                row.Cells.Add(MakeSigCell(teacherName!, "ครูผู้สอน / ผู้รายงานผล"));
            }
            row.Cells.Add(MakeSigCell(school.SignerName, school.SignerTitle));
            row.Cells.Add(MakeSigCell(school.DirectorName, school.DirectorTitle));

            rg.Rows.Add(row);
            sigTable.RowGroups.Add(rg);
            doc.Blocks.Add(sigTable);
        }

        private static TableCell MakeSigCell(string name, string title)
        {
            string displayName = string.IsNullOrWhiteSpace(name)
                ? "...................................................."
                : name.Trim();
            var p = new Paragraph
            {
                TextAlignment = TextAlignment.Center,
                FontSize = 16.5,
                LineHeight = 24,
                Margin = new Thickness(6, 12, 6, 0)
            };
            p.Inlines.Add(new Run("ลงชื่อ ......................................................\n"));
            p.Inlines.Add(new Run($"( {displayName} )\n") { FontWeight = FontWeights.Bold });
            p.Inlines.Add(new Run(title));
            return new TableCell(p);
        }

        // =====================================================================
        // 1. ตารางเรียน / ตารางสอน (A4 แนวนอน) — รองรับเวลาคาบที่ตั้งค่าเอง
        // =====================================================================
        public static FlowDocument BuildTimetableDocument(
            string dbPath,
            bool isTeacherMode,
            string semester,
            string academicYear,
            string levelOrTeacherCode,
            string roomOrTeacherName)
        {
            var school = AcademicHelper.GetSchoolHeaderInfo(dbPath);
            var cfg = AcademicHelper.GetTimetableConfig(dbPath);
            var periods = cfg.GetOrderedPeriods();

            string subTitle = isTeacherMode
                ? $"ตารางสอนครูผู้สอน : {roomOrTeacherName} ({levelOrTeacherCode}) · ภาคเรียนที่ {semester}/{academicYear}"
                : $"ตารางเรียนชั้น {levelOrTeacherCode}{(string.IsNullOrWhiteSpace(roomOrTeacherName) ? "" : " ห้อง " + roomOrTeacherName)} · ภาคเรียนที่ {semester}/{academicYear}";

            var grid = new Dictionary<(int Dow, int Period), (string Code, string Name, string SubLine, string Room)>();
            using (var conn = new SqliteConnection($"Data Source={dbPath}"))
            {
                conn.Open();
                string sql = isTeacherMode
                    ? "SELECT DayOfWeek, PeriodNo, SubjectCode, SubjectName, ClassLevel, Room, Classroom FROM ClassTimetables WHERE Semester=@s AND AcademicYear=@y AND TeacherCode=@k"
                    : "SELECT DayOfWeek, PeriodNo, SubjectCode, SubjectName, TeacherName, Classroom FROM ClassTimetables WHERE Semester=@s AND AcademicYear=@y AND ClassLevel=@k AND Room=@r";
                using var cmd = new SqliteCommand(sql, conn);
                cmd.Parameters.AddWithValue("@s", semester);
                cmd.Parameters.AddWithValue("@y", academicYear);
                cmd.Parameters.AddWithValue("@k", levelOrTeacherCode);
                if (!isTeacherMode) cmd.Parameters.AddWithValue("@r", roomOrTeacherName);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    int dow = Convert.ToInt32(r["DayOfWeek"]);
                    int pno = Convert.ToInt32(r["PeriodNo"]);
                    string sc = r["SubjectCode"]?.ToString() ?? string.Empty;
                    string sn = r["SubjectName"]?.ToString() ?? string.Empty;
                    string sub = isTeacherMode
                        ? $"ชั้น {r["ClassLevel"]}/{r["Room"]}"
                        : (r["TeacherName"]?.ToString() ?? string.Empty);
                    string cr = r["Classroom"]?.ToString() ?? string.Empty;
                    grid[(dow, pno)] = (sc, sn, sub, cr);
                }
            }

            var doc = CreateBaseDoc(landscape: true);
            AddOfficialHeader(doc, school, isTeacherMode ? "ตารางสอนประจำสัปดาห์" : "ตารางเรียนประจำสัปดาห์", subTitle, compact: true);

            bool hasLunch = cfg.LunchAfter > 0 && cfg.LunchAfter < periods.Count;
            var widths = new List<double> { 88 };
            foreach (var p in periods)
            {
                widths.Add(0); // Star width
                if (hasLunch && p.No == cfg.LunchAfter) widths.Add(46);
            }

            var table = CreateStyledTable(widths.ToArray());
            var hg = new TableRowGroup();
            var hRow = new TableRow();
            hRow.Cells.Add(MakeCell("วัน / คาบ", true, TextAlignment.Center, HeaderBgBrush, 16, NavyBrush));
            foreach (var p in periods)
            {
                hRow.Cells.Add(MakeCell($"คาบ {p.No}\n{p.Start}–{p.End}", true, TextAlignment.Center, HeaderBgBrush, 14.5, NavyBrush));
                if (hasLunch && p.No == cfg.LunchAfter)
                    hRow.Cells.Add(MakeCell("พัก", true, TextAlignment.Center, LunchBgBrush, 14.5, new SolidColorBrush(Color.FromRgb(0x85, 0x4D, 0x0E))));
            }
            hg.Rows.Add(hRow);
            table.RowGroups.Add(hg);

            var bg = new TableRowGroup();
            for (int d = 1; d <= 5; d++)
            {
                var row = new TableRow();
                row.Cells.Add(MakeCell("วัน" + AcademicHelper.ThaiWeekdayName(d), true, TextAlignment.Center, SoftBgBrush, 16, NavyBrush, new Thickness(4, 14, 4, 14)));
                foreach (var p in periods)
                {
                    if (grid.TryGetValue((d, p.No), out var slot))
                    {
                        var lines = new List<string>();
                        if (!string.IsNullOrWhiteSpace(slot.Code)) lines.Add(slot.Code);
                        lines.Add(slot.Name);
                        if (!string.IsNullOrWhiteSpace(slot.SubLine)) lines.Add(slot.SubLine);
                        if (!string.IsNullOrWhiteSpace(slot.Room)) lines.Add("ห้อง " + slot.Room);
                        row.Cells.Add(MakeCell(string.Join("\n", lines), false, TextAlignment.Center, Brushes.White, 14, Brushes.Black, new Thickness(3, 6, 3, 6)));
                    }
                    else
                    {
                        row.Cells.Add(MakeCell("", false, TextAlignment.Center, Brushes.White, 14));
                    }

                    if (hasLunch && p.No == cfg.LunchAfter)
                    {
                        if (d == 1)
                        {
                            var lunchCell = MakeCell($"{cfg.LunchLabel}\n{cfg.LunchStart}\n–\n{cfg.LunchEnd}", true, TextAlignment.Center, LunchBgBrush, 13.5, new SolidColorBrush(Color.FromRgb(0x85, 0x4D, 0x0E)));
                            lunchCell.RowSpan = 5;
                            row.Cells.Add(lunchCell);
                        }
                    }
                }
                bg.Rows.Add(row);
            }
            table.RowGroups.Add(bg);
            doc.Blocks.Add(table);

            AddSignatures(doc, school);
            return doc;
        }

        // =====================================================================
        // 2. ประกาศตารางสอบประจำภาคเรียน (A4 แนวตั้ง)
        // =====================================================================
        public static FlowDocument BuildExamScheduleDocument(string dbPath, int projectId, string levelFilter = "")
        {
            var school = AcademicHelper.GetSchoolHeaderInfo(dbPath);
            string projTitle = "ตารางกำหนดการสอบ";
            var rows = new List<(string Date, string Start, string End, string Level, string Code, string Name, string Room, string Proctor, string Note)>();

            using (var conn = new SqliteConnection($"Data Source={dbPath}"))
            {
                conn.Open();
                if (projectId > 0)
                {
                    using var pc = new SqliteCommand("SELECT ProjectName, Semester, AcademicYear FROM ExamProjects WHERE ProjectId=@pid LIMIT 1", conn);
                    pc.Parameters.AddWithValue("@pid", projectId);
                    using var pr = pc.ExecuteReader();
                    if (pr.Read())
                        projTitle = $"{pr["ProjectName"]} ภาคเรียนที่ {pr["Semester"]}/{pr["AcademicYear"]}";
                }

                string sql = "SELECT ExamDate, StartTime, EndTime, ClassLevel, SubjectCode, SubjectName, ExamRoom, ProctorName, Note FROM ExamSchedules WHERE (@pid=0 OR ProjectId=@pid) AND (@lv='' OR ClassLevel='' OR ClassLevel=@lv) ORDER BY ExamDate, StartTime, ClassLevel";
                using var cmd = new SqliteCommand(sql, conn);
                cmd.Parameters.AddWithValue("@pid", projectId);
                cmd.Parameters.AddWithValue("@lv", levelFilter ?? string.Empty);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    rows.Add((
                        r["ExamDate"]?.ToString() ?? string.Empty,
                        r["StartTime"]?.ToString() ?? string.Empty,
                        r["EndTime"]?.ToString() ?? string.Empty,
                        r["ClassLevel"]?.ToString() ?? string.Empty,
                        r["SubjectCode"]?.ToString() ?? string.Empty,
                        r["SubjectName"]?.ToString() ?? string.Empty,
                        r["ExamRoom"]?.ToString() ?? string.Empty,
                        r["ProctorName"]?.ToString() ?? string.Empty,
                        r["Note"]?.ToString() ?? string.Empty
                    ));
                }
            }

            string sub = projTitle + (string.IsNullOrWhiteSpace(levelFilter) ? " (ทุกระดับชั้น)" : $" · ระดับชั้น {levelFilter}");
            var doc = CreateBaseDoc(landscape: false);
            AddOfficialHeader(doc, school, "ประกาศตารางกำหนดการสอบ", sub);

            var table = CreateStyledTable(100, 62, 82, 0, 96, 115);
            var hg = new TableRowGroup();
            var hRow = new TableRow();
            hRow.Cells.Add(MakeCell("เวลาสอบ", true, TextAlignment.Center, HeaderBgBrush, 16, NavyBrush));
            hRow.Cells.Add(MakeCell("ระดับชั้น", true, TextAlignment.Center, HeaderBgBrush, 16, NavyBrush));
            hRow.Cells.Add(MakeCell("รหัสวิชา", true, TextAlignment.Center, HeaderBgBrush, 16, NavyBrush));
            hRow.Cells.Add(MakeCell("ชื่อรายวิชา", true, TextAlignment.Left, HeaderBgBrush, 16, NavyBrush));
            hRow.Cells.Add(MakeCell("ห้องสอบ", true, TextAlignment.Center, HeaderBgBrush, 16, NavyBrush));
            hRow.Cells.Add(MakeCell("กรรมการคุมสอบ", true, TextAlignment.Left, HeaderBgBrush, 16, NavyBrush));
            hg.Rows.Add(hRow);
            table.RowGroups.Add(hg);

            var bg = new TableRowGroup();
            if (rows.Count == 0)
            {
                var emptyRow = new TableRow();
                var ec = MakeCell("ยังไม่มีรายการกำหนดการสอบ", false, TextAlignment.Center, Brushes.White, 16, MutedTextBrush);
                ec.ColumnSpan = 6;
                emptyRow.Cells.Add(ec);
                bg.Rows.Add(emptyRow);
            }
            else
            {
                foreach (var grp in rows.GroupBy(x => x.Date))
                {
                    var dRow = new TableRow();
                    var dc = MakeCell(AcademicHelper.FormatThaiDateWeekday(grp.Key), true, TextAlignment.Left, SoftBgBrush, 16.5, NavyBrush);
                    dc.ColumnSpan = 6;
                    dRow.Cells.Add(dc);
                    bg.Rows.Add(dRow);

                    foreach (var it in grp)
                    {
                        var r = new TableRow();
                        r.Cells.Add(MakeCell($"{it.Start}–{it.End} น.", true, TextAlignment.Center, null, 15.5));
                        r.Cells.Add(MakeCell(string.IsNullOrWhiteSpace(it.Level) ? "ทุกชั้น" : it.Level, false, TextAlignment.Center, null, 15.5));
                        r.Cells.Add(MakeCell(string.IsNullOrWhiteSpace(it.Code) ? "-" : it.Code, true, TextAlignment.Center, null, 15.5));
                        r.Cells.Add(MakeCell(it.Name + (string.IsNullOrWhiteSpace(it.Note) ? "" : $" ({it.Note})"), false, TextAlignment.Left, null, 15.5));
                        r.Cells.Add(MakeCell(string.IsNullOrWhiteSpace(it.Room) ? "-" : it.Room, false, TextAlignment.Center, null, 15.5));
                        r.Cells.Add(MakeCell(string.IsNullOrWhiteSpace(it.Proctor) ? "-" : it.Proctor, false, TextAlignment.Left, null, 15.5));
                        bg.Rows.Add(r);
                    }
                }
            }
            table.RowGroups.Add(bg);
            doc.Blocks.Add(table);

            AddSignatures(doc, school);
            return doc;
        }

        // =====================================================================
        // 3. แบบรายงานผลการเรียน ปพ.5 (A4 แนวตั้ง)
        // =====================================================================
        public static FlowDocument BuildGradebookPp5Document(string dbPath, int structureId, string roomFilter = "")
        {
            var school = AcademicHelper.GetSchoolHeaderInfo(dbPath);
            string sem = "1", yr = "", sCode = "", sName = "", level = "", tName = "";
            double credits = 1.0, w1 = 20, wm = 20, w2 = 30, wf = 30;
            string l1 = "เก็บ 1", lm = "กลางภาค", l2 = "เก็บ 2", lf = "ปลายภาค";

            var stuRows = new List<(string Id, string Name, string Room, double C1, double Mid, double C2, double Fin, double Tot, string Grade)>();

            using (var conn = new SqliteConnection($"Data Source={dbPath}"))
            {
                conn.Open();
                using (var sc = new SqliteCommand("SELECT * FROM GradeStructures WHERE Id=@id LIMIT 1", conn))
                {
                    sc.Parameters.AddWithValue("@id", structureId);
                    using var sr = sc.ExecuteReader();
                    if (sr.Read())
                    {
                        sem = sr["Semester"]?.ToString() ?? "1";
                        yr = sr["AcademicYear"]?.ToString() ?? "";
                        sCode = sr["SubjectCode"]?.ToString() ?? "";
                        sName = sr["SubjectName"]?.ToString() ?? "";
                        level = sr["ClassLevel"]?.ToString() ?? "";
                        tName = sr["TeacherName"]?.ToString() ?? "";
                        credits = Convert.ToDouble(sr["Credits"]);
                        w1 = Convert.ToDouble(sr["WCollect1"]);
                        wm = Convert.ToDouble(sr["WMidterm"]);
                        w2 = Convert.ToDouble(sr["WCollect2"]);
                        wf = Convert.ToDouble(sr["WFinal"]);
                        l1 = sr["LabelC1"]?.ToString() ?? l1;
                        lm = sr["LabelMid"]?.ToString() ?? lm;
                        l2 = sr["LabelC2"]?.ToString() ?? l2;
                        lf = sr["LabelFin"]?.ToString() ?? lf;
                    }
                }

                string sql = @"
                    SELECT s.StudentId, s.StudentName, s.Room,
                           COALESCE(g.SCollect1, 0) AS C1, COALESCE(g.SMidterm, 0) AS Mid,
                           COALESCE(g.SCollect2, 0) AS C2, COALESCE(g.SFinal, 0) AS Fin,
                           COALESCE(g.TotalScore, 0) AS Tot, COALESCE(g.GradeCode, '0') AS GradeCode
                    FROM Students s
                    LEFT JOIN GradeRecords g ON g.StructureId = @sid AND g.StudentId = s.StudentId
                    WHERE (@lv='' OR s.Level=@lv) AND (@rm='' OR s.Room=@rm)
                    ORDER BY CAST(s.Room AS INTEGER), s.Room, s.StudentId";
                using var cmd = new SqliteCommand(sql, conn);
                cmd.Parameters.AddWithValue("@sid", structureId);
                cmd.Parameters.AddWithValue("@lv", level);
                cmd.Parameters.AddWithValue("@rm", roomFilter ?? string.Empty);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    stuRows.Add((
                        r["StudentId"]?.ToString() ?? "",
                        r["StudentName"]?.ToString() ?? "",
                        r["Room"]?.ToString() ?? "",
                        Convert.ToDouble(r["C1"]),
                        Convert.ToDouble(r["Mid"]),
                        Convert.ToDouble(r["C2"]),
                        Convert.ToDouble(r["Fin"]),
                        Convert.ToDouble(r["Tot"]),
                        r["GradeCode"]?.ToString() ?? "0"
                    ));
                }
            }

            var doc = CreateBaseDoc(landscape: false);
            AddOfficialHeader(
                doc,
                school,
                "แบบบันทึกผลการพัฒนาคุณภาพผู้เรียนประจำรายวิชา (ปพ.5)",
                $"รายวิชา {sCode} {sName} ({credits:0.#} หน่วยกิต) · ชั้น {level}{(string.IsNullOrWhiteSpace(roomFilter) ? " (ทุกห้อง)" : "/" + roomFilter)} · ภาคเรียนที่ {sem}/{yr}");

            // ตารางสรุปการกระจายเกรด 10 ระดับ
            string[] allGrades = { "4", "3.5", "3", "2.5", "2", "1.5", "1", "0", "ร", "มส." };
            var distTable = CreateStyledTable(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 62);
            var dhg = new TableRowGroup();
            var dhr = new TableRow();
            foreach (string g in allGrades) dhr.Cells.Add(MakeCell("เกรด " + g, true, TextAlignment.Center, HeaderBgBrush, 14, NavyBrush));
            dhr.Cells.Add(MakeCell("รวม", true, TextAlignment.Center, HeaderBgBrush, 14, NavyBrush));
            dhg.Rows.Add(dhr);
            var dvr = new TableRow();
            foreach (string g in allGrades)
            {
                int cnt = stuRows.Count(x => x.Grade == g);
                dvr.Cells.Add(MakeCell(cnt.ToString(), cnt > 0, TextAlignment.Center, Brushes.White, 15));
            }
            dvr.Cells.Add(MakeCell(stuRows.Count.ToString(), true, TextAlignment.Center, SoftBgBrush, 15));
            dhg.Rows.Add(dvr);
            distTable.RowGroups.Add(dhg);
            doc.Blocks.Add(distTable);

            // ตารางคะแนนรายบุคคล
            var table = CreateStyledTable(36, 74, 0, 44, 52, 52, 52, 52, 56, 52);
            var hg = new TableRowGroup();
            var hRow = new TableRow();
            hRow.Cells.Add(MakeCell("ที่", true, TextAlignment.Center, HeaderBgBrush, 14.5, NavyBrush));
            hRow.Cells.Add(MakeCell("รหัส", true, TextAlignment.Center, HeaderBgBrush, 14.5, NavyBrush));
            hRow.Cells.Add(MakeCell("ชื่อ - นามสกุล", true, TextAlignment.Left, HeaderBgBrush, 14.5, NavyBrush));
            hRow.Cells.Add(MakeCell("ห้อง", true, TextAlignment.Center, HeaderBgBrush, 14.5, NavyBrush));
            hRow.Cells.Add(MakeCell($"{l1}\n({w1:0.#})", true, TextAlignment.Center, HeaderBgBrush, 13, NavyBrush));
            hRow.Cells.Add(MakeCell($"{lm}\n({wm:0.#})", true, TextAlignment.Center, HeaderBgBrush, 13, NavyBrush));
            hRow.Cells.Add(MakeCell($"{l2}\n({w2:0.#})", true, TextAlignment.Center, HeaderBgBrush, 13, NavyBrush));
            hRow.Cells.Add(MakeCell($"{lf}\n({wf:0.#})", true, TextAlignment.Center, HeaderBgBrush, 13, NavyBrush));
            hRow.Cells.Add(MakeCell("รวม\n(100)", true, TextAlignment.Center, HeaderBgBrush, 14, NavyBrush));
            hRow.Cells.Add(MakeCell("เกรด", true, TextAlignment.Center, HeaderBgBrush, 14.5, NavyBrush));
            hg.Rows.Add(hRow);
            table.RowGroups.Add(hg);

            var bg = new TableRowGroup();
            int idx = 1;
            foreach (var st in stuRows)
            {
                var r = new TableRow();
                bool warn = st.Grade == "0" || st.Grade == "ร" || st.Grade == "มส.";
                r.Cells.Add(MakeCell((idx++).ToString(), false, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell(st.Id, false, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell(st.Name, false, TextAlignment.Left, null, 15));
                r.Cells.Add(MakeCell(st.Room, false, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell($"{st.C1:0.#}", false, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell($"{st.Mid:0.#}", false, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell($"{st.C2:0.#}", false, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell($"{st.Fin:0.#}", false, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell($"{st.Tot:0.#}", true, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell(st.Grade, true, TextAlignment.Center, null, 15.5, warn ? Brushes.DarkRed : NavyBrush));
                bg.Rows.Add(r);
            }
            table.RowGroups.Add(bg);
            doc.Blocks.Add(table);

            AddSignatures(doc, school, string.IsNullOrWhiteSpace(tName) ? "ครูผู้สอน" : tName);
            return doc;
        }

        // =====================================================================
        // 4. รายงานสรุปเวลาเรียนและสิทธิ์เข้าสอบ (A4 แนวตั้ง)
        // =====================================================================
        public static FlowDocument BuildAttendanceReportDocument(string dbPath, string subjectCode, string subjectName, string classLevel, string teacherName, string roomFilter = "")
        {
            var school = AcademicHelper.GetSchoolHeaderInfo(dbPath);
            var rows = new List<(string Id, string Name, string Room, int Tot, int Pr, int Lt, int Lv, int Ab)>();

            using (var conn = new SqliteConnection($"Data Source={dbPath}"))
            {
                conn.Open();
                string sql = @"
                    SELECT s.StudentId, s.StudentName, s.Room,
                           COUNT(a.Id) AS Tot,
                           SUM(CASE WHEN a.Status='present' THEN 1 ELSE 0 END) AS Pr,
                           SUM(CASE WHEN a.Status='late' THEN 1 ELSE 0 END) AS Lt,
                           SUM(CASE WHEN a.Status='leave' THEN 1 ELSE 0 END) AS Lv,
                           SUM(CASE WHEN a.Status='absent' THEN 1 ELSE 0 END) AS Ab
                    FROM Students s
                    LEFT JOIN AttendanceRecords a ON a.StudentId = s.StudentId AND a.SubjectCode = @sc
                    WHERE (@lv='' OR s.Level=@lv) AND (@rm='' OR s.Room=@rm)
                    GROUP BY s.StudentId
                    ORDER BY CAST(s.Room AS INTEGER), s.Room, s.StudentId";
                using var cmd = new SqliteCommand(sql, conn);
                cmd.Parameters.AddWithValue("@sc", subjectCode);
                cmd.Parameters.AddWithValue("@lv", classLevel);
                cmd.Parameters.AddWithValue("@rm", roomFilter ?? string.Empty);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    rows.Add((
                        r["StudentId"]?.ToString() ?? "",
                        r["StudentName"]?.ToString() ?? "",
                        r["Room"]?.ToString() ?? "",
                        Convert.ToInt32(r["Tot"]),
                        r["Pr"] == DBNull.Value ? 0 : Convert.ToInt32(r["Pr"]),
                        r["Lt"] == DBNull.Value ? 0 : Convert.ToInt32(r["Lt"]),
                        r["Lv"] == DBNull.Value ? 0 : Convert.ToInt32(r["Lv"]),
                        r["Ab"] == DBNull.Value ? 0 : Convert.ToInt32(r["Ab"])
                    ));
                }
            }

            var doc = CreateBaseDoc(landscape: false);
            AddOfficialHeader(
                doc,
                school,
                "แบบรายงานสรุปเวลาเรียนและสิทธิ์เข้าสอบ (เกณฑ์ไม่น้อยกว่าร้อยละ 80)",
                $"รายวิชา {subjectCode} {subjectName} · ชั้น {classLevel}{(string.IsNullOrWhiteSpace(roomFilter) ? " (ทุกห้อง)" : "/" + roomFilter)}");

            var table = CreateStyledTable(36, 74, 0, 48, 52, 42, 42, 42, 42, 66, 92);
            var hg = new TableRowGroup();
            var hr = new TableRow();
            string[] hdrs = { "ที่", "รหัส", "ชื่อ - นามสกุล", "ห้อง", "รวมคาบ", "มา", "สาย", "ลา", "ขาด", "ร้อยละ", "สิทธิ์สอบ" };
            for (int i = 0; i < hdrs.Length; i++)
                hr.Cells.Add(MakeCell(hdrs[i], true, i == 2 ? TextAlignment.Left : TextAlignment.Center, HeaderBgBrush, 14.5, NavyBrush));
            hg.Rows.Add(hr);
            table.RowGroups.Add(hg);

            var bg = new TableRowGroup();
            int idx = 1;
            foreach (var st in rows)
            {
                double pct = st.Tot > 0 ? Math.Round(((st.Pr + st.Lt) / (double)st.Tot) * 100.0, 1) : 100.0;
                bool risk = st.Tot > 0 && pct < 80.0;
                var r = new TableRow();
                r.Cells.Add(MakeCell((idx++).ToString(), false, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell(st.Id, false, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell(st.Name, false, TextAlignment.Left, null, 15));
                r.Cells.Add(MakeCell(st.Room, false, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell(st.Tot.ToString(), true, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell(st.Pr.ToString(), false, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell(st.Lt.ToString(), false, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell(st.Lv.ToString(), false, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell(st.Ab.ToString(), false, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell(st.Tot > 0 ? $"{pct:0.0}%" : "-", true, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell(risk ? "เสี่ยง มส. (<80%)" : "มีสิทธิ์สอบ", true, TextAlignment.Center, null, 14.5, risk ? Brushes.DarkRed : Brushes.DarkGreen));
                bg.Rows.Add(r);
            }
            table.RowGroups.Add(bg);
            doc.Blocks.Add(table);

            AddSignatures(doc, school, teacherName);
            return doc;
        }

        // =====================================================================
        // 5. รายชื่อนักเรียนอเนกประสงค์ (กรอกคะแนน 5/10 ช่อง · เช็คชื่อ 15 ช่อง · เซ็นชื่อสอบ)
        // =====================================================================
        public static FlowDocument BuildStudentRosterDocument(
            string dbPath,
            string formatKey,
            string levelFilter,
            string roomFilter,
            string subjectHeader = "",
            string teacherName = "")
        {
            var school = AcademicHelper.GetSchoolHeaderInfo(dbPath);
            var students = new List<(string Id, string Name, string Level, string Room)>();

            using (var conn = new SqliteConnection($"Data Source={dbPath}"))
            {
                conn.Open();
                string sql = "SELECT StudentId, StudentName, Level, Room FROM Students WHERE (@lv='' OR Level=@lv) AND (@rm='' OR Room=@rm) ORDER BY Level, CAST(Room AS INTEGER), Room, StudentId";
                using var cmd = new SqliteCommand(sql, conn);
                cmd.Parameters.AddWithValue("@lv", levelFilter ?? "");
                cmd.Parameters.AddWithValue("@rm", roomFilter ?? "");
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    students.Add((r["StudentId"]?.ToString() ?? "", r["StudentName"]?.ToString() ?? "", r["Level"]?.ToString() ?? "", r["Room"]?.ToString() ?? ""));
                }
            }

            string docTitle = formatKey switch
            {
                "score5" => "ใบรายชื่อนักเรียนและตารางบันทึกคะแนนเก็บ (5 ช่อง)",
                "score10" => "ใบรายชื่อนักเรียนและตารางบันทึกคะแนนเก็บ (10 ช่อง)",
                "attend15" => "แบบเช็คชื่อเวลาเรียนนักเรียนประจำรายวิชา (15 ช่อง)",
                "examsign" => "ใบเซ็นชื่อผู้เข้าสอบและบันทึกเลขที่นั่งสอบ",
                _ => "บัญชีรายชื่อนักเรียน"
            };

            string classTxt = string.IsNullOrWhiteSpace(levelFilter) ? "ทุกระดับชั้น" : $"ชั้น {levelFilter}{(string.IsNullOrWhiteSpace(roomFilter) ? "" : "/" + roomFilter)}";
            string sub = string.IsNullOrWhiteSpace(subjectHeader) ? classTxt : $"{subjectHeader} · {classTxt}";

            bool landscape = formatKey == "attend15" || formatKey == "score10";
            var doc = CreateBaseDoc(landscape: landscape);
            AddOfficialHeader(doc, school, docTitle, sub, compact: landscape);

            int extraCols = formatKey switch
            {
                "score5" => 6,    // 5 ช่อง + รวม
                "score10" => 11,  // 10 ช่อง + รวม
                "attend15" => 16, // 15 ช่อง + รวม
                "examsign" => 3,  // เลขที่นั่ง + ลายมือชื่อ + หมายเหตุ
                _ => 2
            };

            var widths = new List<double> { 36, 76, 0, 48 };
            if (formatKey == "examsign")
            {
                widths.AddRange(new double[] { 70, 140, 100 });
            }
            else if (formatKey == "score5")
            {
                for (int c = 0; c < 5; c++) widths.Add(48);
                widths.Add(56);
            }
            else if (formatKey == "score10")
            {
                for (int c = 0; c < 10; c++) widths.Add(44);
                widths.Add(54);
            }
            else if (formatKey == "attend15")
            {
                for (int c = 0; c < 15; c++) widths.Add(34);
                widths.Add(52);
            }
            else
            {
                widths.AddRange(new double[] { 120, 120 });
            }

            var table = CreateStyledTable(widths.ToArray());
            var hg = new TableRowGroup();
            var hr = new TableRow();
            hr.Cells.Add(MakeCell("ที่", true, TextAlignment.Center, HeaderBgBrush, 14.5, NavyBrush));
            hr.Cells.Add(MakeCell("รหัส", true, TextAlignment.Center, HeaderBgBrush, 14.5, NavyBrush));
            hr.Cells.Add(MakeCell("ชื่อ - นามสกุล", true, TextAlignment.Left, HeaderBgBrush, 14.5, NavyBrush));
            hr.Cells.Add(MakeCell("ห้อง", true, TextAlignment.Center, HeaderBgBrush, 14.5, NavyBrush));

            if (formatKey == "examsign")
            {
                hr.Cells.Add(MakeCell("เลขที่นั่ง", true, TextAlignment.Center, HeaderBgBrush, 14.5, NavyBrush));
                hr.Cells.Add(MakeCell("ลายมือชื่อผู้เข้าสอบ", true, TextAlignment.Center, HeaderBgBrush, 14.5, NavyBrush));
                hr.Cells.Add(MakeCell("หมายเหตุ", true, TextAlignment.Center, HeaderBgBrush, 14.5, NavyBrush));
            }
            else if (formatKey == "score5" || formatKey == "score10" || formatKey == "attend15")
            {
                int n = extraCols - 1;
                for (int c = 1; c <= n; c++)
                    hr.Cells.Add(MakeCell(c.ToString(), true, TextAlignment.Center, HeaderBgBrush, 13.5, NavyBrush));
                hr.Cells.Add(MakeCell("รวม", true, TextAlignment.Center, HeaderBgBrush, 14, NavyBrush));
            }
            else
            {
                hr.Cells.Add(MakeCell("ลายมือชื่อ", true, TextAlignment.Center, HeaderBgBrush, 14.5, NavyBrush));
                hr.Cells.Add(MakeCell("หมายเหตุ", true, TextAlignment.Center, HeaderBgBrush, 14.5, NavyBrush));
            }
            hg.Rows.Add(hr);
            table.RowGroups.Add(hg);

            var bg = new TableRowGroup();
            int seq = 1;
            foreach (var st in students)
            {
                var r = new TableRow();
                r.Cells.Add(MakeCell((seq++).ToString(), false, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell(st.Id, false, TextAlignment.Center, null, 15));
                r.Cells.Add(MakeCell(st.Name, false, TextAlignment.Left, null, 15));
                r.Cells.Add(MakeCell(string.IsNullOrWhiteSpace(st.Room) ? st.Level : $"{st.Level}/{st.Room}", false, TextAlignment.Center, null, 14.5));
                for (int c = 0; c < extraCols; c++)
                    r.Cells.Add(MakeCell("", false, TextAlignment.Center, null, 15));
                bg.Rows.Add(r);
            }
            table.RowGroups.Add(bg);
            doc.Blocks.Add(table);

            AddSignatures(doc, school, teacherName);
            return doc;
        }

        // =====================================================================
        // 6. บัญชีรายชื่อครูผู้สอน / ใบเซ็นรับ-ส่งข้อสอบ (A4 แนวตั้ง)
        // =====================================================================
        public static FlowDocument BuildTeacherRosterDocument(string dbPath, bool isExamHandover = false)
        {
            var school = AcademicHelper.GetSchoolHeaderInfo(dbPath);
            var list = new List<(string Code, string FullName)>();

            using (var conn = new SqliteConnection($"Data Source={dbPath}"))
            {
                conn.Open();
                using var cmd = new SqliteCommand("SELECT TeacherCode, COALESCE(Prefix,'') || COALESCE(FirstName,'') || ' ' || COALESCE(LastName,'') AS FullName FROM Teachers ORDER BY TeacherCode", conn);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    list.Add((r["TeacherCode"]?.ToString() ?? "", (r["FullName"]?.ToString() ?? "").Trim()));
                }
            }

            string title = isExamHandover ? "แบบบันทึกการรับ–ส่งซองข้อสอบและกระดาษคำตอบ" : "บัญชีรายชื่อครูผู้สอนในสถานศึกษา";
            var doc = CreateBaseDoc(landscape: false);
            AddOfficialHeader(doc, school, title, $"จำนวนครูผู้สอนทั้งหมด {list.Count} ท่าน");

            var table = CreateStyledTable(42, 86, 0, 125, 125, 110);
            var hg = new TableRowGroup();
            var hr = new TableRow();
            hr.Cells.Add(MakeCell("ที่", true, TextAlignment.Center, HeaderBgBrush, 15, NavyBrush));
            hr.Cells.Add(MakeCell("รหัสครู", true, TextAlignment.Center, HeaderBgBrush, 15, NavyBrush));
            hr.Cells.Add(MakeCell("ชื่อ - นามสกุล", true, TextAlignment.Left, HeaderBgBrush, 15, NavyBrush));
            hr.Cells.Add(MakeCell(isExamHandover ? "ลายมือชื่อรับข้อสอบ" : "ลงลายมือชื่อ", true, TextAlignment.Center, HeaderBgBrush, 15, NavyBrush));
            hr.Cells.Add(MakeCell(isExamHandover ? "ลายมือชื่อส่งคืน" : "เวลาเข้า / ออก", true, TextAlignment.Center, HeaderBgBrush, 15, NavyBrush));
            hr.Cells.Add(MakeCell("หมายเหตุ", true, TextAlignment.Center, HeaderBgBrush, 15, NavyBrush));
            hg.Rows.Add(hr);
            table.RowGroups.Add(hg);

            var bg = new TableRowGroup();
            int idx = 1;
            foreach (var t in list)
            {
                var r = new TableRow();
                r.Cells.Add(MakeCell((idx++).ToString(), false, TextAlignment.Center, null, 15.5));
                r.Cells.Add(MakeCell(t.Code, true, TextAlignment.Center, null, 15.5));
                r.Cells.Add(MakeCell(t.FullName, false, TextAlignment.Left, null, 15.5));
                r.Cells.Add(MakeCell("", false, TextAlignment.Center, null, 15.5));
                r.Cells.Add(MakeCell("", false, TextAlignment.Center, null, 15.5));
                r.Cells.Add(MakeCell("", false, TextAlignment.Center, null, 15.5));
                bg.Rows.Add(r);
            }
            table.RowGroups.Add(bg);
            doc.Blocks.Add(table);

            AddSignatures(doc, school);
            return doc;
        }

        // =====================================================================
        // 7. รายงานสรุปภาพรวมโครงการสอบฝ่ายวิชาการ (A4 แนวตั้ง)
        // =====================================================================
        public static FlowDocument BuildProjectOverviewDocument(string dbPath, int projectId)
        {
            var school = AcademicHelper.GetSchoolHeaderInfo(dbPath);
            string projSub = "รายงานสรุปผลสัมฤทธิ์โครงการสอบ";
            var rows = new List<(string Code, string Name, string Level, string Teacher, int Full, int TotalStu, int Graded, double Avg, double Max, double Min, int Pass)>();

            using (var conn = new SqliteConnection($"Data Source={dbPath}"))
            {
                conn.Open();
                using (var pc = new SqliteCommand("SELECT ProjectName, Semester, AcademicYear FROM ExamProjects WHERE ProjectId=@pid LIMIT 1", conn))
                {
                    pc.Parameters.AddWithValue("@pid", projectId);
                    using var pr = pc.ExecuteReader();
                    if (pr.Read()) projSub = $"{pr["ProjectName"]} ภาคเรียนที่ {pr["Semester"]}/{pr["AcademicYear"]}";
                }

                using var cmd = new SqliteCommand("SELECT SubjectCode, SubjectName, ClassLevel, COALESCE(TeacherName,'') AS TeacherName, COALESCE(TotalQuestions,0) AS TotalQuestions FROM ExamSubjects WHERE ProjectId=@pid ORDER BY ClassLevel, SubjectCode", conn);
                cmd.Parameters.AddWithValue("@pid", projectId);
                using var r = cmd.ExecuteReader();
                var subList = new List<(string Code, string Name, string Level, string Teacher, int Full)>();
                while (r.Read())
                    subList.Add((r["SubjectCode"]?.ToString() ?? "", r["SubjectName"]?.ToString() ?? "", r["ClassLevel"]?.ToString() ?? "", r["TeacherName"]?.ToString() ?? "", Convert.ToInt32(r["TotalQuestions"])));

                foreach (var s in subList)
                {
                    int totStu = 0;
                    using (var sc = new SqliteCommand("SELECT COUNT(*) FROM Students WHERE Level=@lv", conn))
                    {
                        sc.Parameters.AddWithValue("@lv", s.Level);
                        totStu = Convert.ToInt32(sc.ExecuteScalar() ?? 0);
                    }

                    var scores = new List<double>();
                    using (var rc = new SqliteCommand("SELECT Score FROM ExamResults WHERE (ProjectId=@pid OR ProjectId=0) AND SubjectCode=@sc", conn))
                    {
                        rc.Parameters.AddWithValue("@pid", projectId);
                        rc.Parameters.AddWithValue("@sc", s.Code);
                        using var rr = rc.ExecuteReader();
                        while (rr.Read()) scores.Add(Convert.ToDouble(rr["Score"]));
                    }

                    double avg = scores.Count > 0 ? scores.Average() : 0;
                    double max = scores.Count > 0 ? scores.Max() : 0;
                    double min = scores.Count > 0 ? scores.Min() : 0;
                    int pass = s.Full > 0 ? scores.Count(x => (x / s.Full) >= 0.5) : 0;
                    rows.Add((s.Code, s.Name, s.Level, s.Teacher, s.Full, totStu, scores.Count, avg, max, min, pass));
                }
            }

            var doc = CreateBaseDoc(landscape: false);
            AddOfficialHeader(doc, school, "รายงานสรุปผลสัมฤทธิ์การสอบภาพรวมโครงการ", projSub);

            var table = CreateStyledTable(72, 0, 52, 110, 48, 66, 62, 62, 74);
            var hg = new TableRowGroup();
            var hr = new TableRow();
            string[] hdrs = { "รหัสวิชา", "ชื่อรายวิชา", "ชั้น", "ครูผู้สอน", "เต็ม", "เข้าสอบ", "เฉลี่ย", "สูง/ต่ำ", "ผ่าน ≥50%" };
            for (int i = 0; i < hdrs.Length; i++)
                hr.Cells.Add(MakeCell(hdrs[i], true, (i == 1 || i == 3) ? TextAlignment.Left : TextAlignment.Center, HeaderBgBrush, 14.5, NavyBrush));
            hg.Rows.Add(hr);
            table.RowGroups.Add(hg);

            var bg = new TableRowGroup();
            foreach (var it in rows)
            {
                double passPct = it.Graded > 0 ? Math.Round((it.Pass / (double)it.Graded) * 100.0, 1) : 0;
                var r = new TableRow();
                r.Cells.Add(MakeCell(it.Code, true, TextAlignment.Center, null, 14.5));
                r.Cells.Add(MakeCell(it.Name, false, TextAlignment.Left, null, 14.5));
                r.Cells.Add(MakeCell(it.Level, false, TextAlignment.Center, null, 14.5));
                r.Cells.Add(MakeCell(string.IsNullOrWhiteSpace(it.Teacher) ? "-" : it.Teacher, false, TextAlignment.Left, null, 14.5));
                r.Cells.Add(MakeCell(it.Full.ToString(), false, TextAlignment.Center, null, 14.5));
                r.Cells.Add(MakeCell($"{it.Graded}/{it.TotalStu}", false, TextAlignment.Center, null, 14.5));
                r.Cells.Add(MakeCell(it.Graded > 0 ? $"{it.Avg:0.00}" : "-", true, TextAlignment.Center, null, 14.5));
                r.Cells.Add(MakeCell(it.Graded > 0 ? $"{it.Max:0.#}/{it.Min:0.#}" : "-", false, TextAlignment.Center, null, 14.5));
                r.Cells.Add(MakeCell(it.Graded > 0 ? $"{passPct:0.0}%" : "-", true, TextAlignment.Center, null, 14.5));
                bg.Rows.Add(r);
            }
            table.RowGroups.Add(bg);
            doc.Blocks.Add(table);

            AddSignatures(doc, school);
            return doc;
        }

        // =====================================================================
        // 8. ป้ายติดหน้าห้องสอบ (Exam Room Door Sign A4)
        // =====================================================================
        public static FlowDocument BuildExamDoorSignDocument(string dbPath, string examTitle, string roomName, string classInfo, string seatRange, string extraNote = "")
        {
            var school = AcademicHelper.GetSchoolHeaderInfo(dbPath);
            var doc = CreateBaseDoc(landscape: false);
            doc.PagePadding = new Thickness(48, 48, 48, 48);

            var frame = new Section
            {
                BorderBrush = NavyBrush,
                BorderThickness = new Thickness(4),
                Padding = new Thickness(32, 36, 32, 36)
            };

            if (school.SchoolLogo != null)
            {
                var img = new Image { Source = school.SchoolLogo, Width = 100, Height = 100, Stretch = Stretch.Uniform };
                frame.Blocks.Add(new Paragraph(new InlineUIContainer(img)) { TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 12) });
            }

            frame.Blocks.Add(new Paragraph(new Run(school.SchoolName))
            {
                FontSize = 34,
                FontWeight = FontWeights.Bold,
                Foreground = NavyBrush,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 8)
            });

            frame.Blocks.Add(new Paragraph(new Run(string.IsNullOrWhiteSpace(examTitle) ? "การสอบวัดผลสัมฤทธิ์ทางการเรียน" : examTitle))
            {
                FontSize = 26,
                FontWeight = FontWeights.Bold,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 26)
            });

            var roomBox = new Paragraph(new Run(string.IsNullOrWhiteSpace(roomName) ? "ห้องสอบที่ 1" : roomName))
            {
                FontSize = 64,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Background = NavyBrush,
                TextAlignment = TextAlignment.Center,
                Padding = new Thickness(16, 20, 16, 20),
                Margin = new Thickness(0, 0, 0, 26)
            };
            frame.Blocks.Add(roomBox);

            frame.Blocks.Add(new Paragraph(new Run($"ระดับชั้น : {(string.IsNullOrWhiteSpace(classInfo) ? "-" : classInfo)}"))
            {
                FontSize = 28,
                FontWeight = FontWeights.Bold,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10)
            });

            frame.Blocks.Add(new Paragraph(new Run($"รหัสนักเรียน / เลขที่นั่งสอบ : {(string.IsNullOrWhiteSpace(seatRange) ? "-" : seatRange)}"))
            {
                FontSize = 24,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 28)
            });

            if (!string.IsNullOrWhiteSpace(extraNote))
            {
                frame.Blocks.Add(new Paragraph(new Run(extraNote))
                {
                    FontSize = 20,
                    Foreground = MutedTextBrush,
                    TextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 24)
                });
            }

            var rulePara = new Paragraph
            {
                Background = SoftBgBrush,
                BorderBrush = GoldBrush,
                BorderThickness = new Thickness(2),
                Padding = new Thickness(18, 14, 18, 14),
                FontSize = 20,
                LineHeight = 30
            };
            rulePara.Inlines.Add(new Run("ข้อปฏิบัติในการเข้าห้องสอบ\n") { FontWeight = FontWeights.Bold, Foreground = NavyBrush });
            rulePara.Inlines.Add(new Run("1. เตรียมดินสอ 2B ยางลบ ปากกา และบัตรประจำตัวนักเรียนให้พร้อม\n"));
            rulePara.Inlines.Add(new Run("2. ห้ามนำโทรศัพท์มือถือ เครื่องมือสื่อสาร และเอกสารทุกชนิดเข้าห้องสอบ\n"));
            rulePara.Inlines.Add(new Run("3. เข้าห้องสอบให้ตรงเวลาและปฏิบัติตามคำแนะนำของกรรมการคุมสอบอย่างเคร่งครัด"));
            frame.Blocks.Add(rulePara);

            doc.Blocks.Add(frame);
            return doc;
        }

        // =========================================================================
        // 8. ใบลงทะเบียนรายวิชาเรียนประจำห้อง (แยกตามกลุ่มสาระการเรียนรู้)
        // =========================================================================
        public static FlowDocument BuildCourseRegistrationDocument(
            string dbPath,
            string semester,
            string academicYear,
            string classLevel,
            string room)
        {
            var school = AcademicHelper.GetSchoolHeaderInfo(dbPath);
            var doc = CreateBaseDoc(landscape: false);
            string roomLabel = string.IsNullOrWhiteSpace(room) ? classLevel : $"{classLevel}/{room}";
            AddOfficialHeader(
                doc,
                school,
                $"แบบแสดงรายการลงทะเบียนเรียนรายวิชา — ชั้น {roomLabel}",
                $"ภาคเรียนที่ {semester} ปีการศึกษา {academicYear}");

            var items = new List<(string GroupName, int SortOrder, string Code, string Name, string Type, double Credits, string Teacher, string Classroom)>();
            int studentCount = 0;

            using (var conn = new SqliteConnection($"Data Source={dbPath}"))
            {
                conn.Open();
                SchoolDatabaseService.EnsureSchema(conn);

                using (var sc = new SqliteCommand("SELECT COUNT(*) FROM Students WHERE Level=@lv AND (@rm='' OR Room=@rm)", conn))
                {
                    sc.Parameters.AddWithValue("@lv", classLevel);
                    sc.Parameters.AddWithValue("@rm", room);
                    studentCount = Convert.ToInt32(sc.ExecuteScalar() ?? 0);
                }

                string sql = @"
                    SELECT COALESCE(NULLIF(r.GroupName,''), g.GroupName, 'ไม่ระบุกลุ่มสาระฯ') AS GName,
                           COALESCE(g.SortOrder, 999) AS GOrder,
                           r.SubjectCode, r.SubjectName, r.SubjectType, r.Credits, r.TeacherName, r.Classroom
                    FROM CourseRegistrations r
                    LEFT JOIN SubjectGroups g ON g.Id = r.GroupId
                    WHERE r.Semester = @s AND r.AcademicYear = @y AND r.ClassLevel = @lv AND r.Room = @rm
                    ORDER BY GOrder ASC, r.SubjectCode ASC";
                using var cmd = new SqliteCommand(sql, conn);
                cmd.Parameters.AddWithValue("@s", semester);
                cmd.Parameters.AddWithValue("@y", academicYear);
                cmd.Parameters.AddWithValue("@lv", classLevel);
                cmd.Parameters.AddWithValue("@rm", room);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    items.Add((
                        r["GName"]?.ToString() ?? "ไม่ระบุกลุ่มสาระฯ",
                        Convert.ToInt32(r["GOrder"]),
                        r["SubjectCode"]?.ToString() ?? string.Empty,
                        r["SubjectName"]?.ToString() ?? string.Empty,
                        r["SubjectType"]?.ToString() ?? "พื้นฐาน",
                        Convert.ToDouble(r["Credits"]),
                        r["TeacherName"]?.ToString() ?? string.Empty,
                        r["Classroom"]?.ToString() ?? string.Empty
                    ));
                }
            }

            double totalCredits = items.Sum(x => x.Credits);
            doc.Blocks.Add(new Paragraph(new Run($"ชั้นเรียน : {roomLabel}    ·    จำนวนนักเรียน : {studentCount} คน    ·    จำนวนวิชา : {items.Count} รายวิชา    ·    หน่วยกิตรวม : {totalCredits:0.0} หน่วยกิต"))
            {
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                Foreground = NavyBrush,
                Margin = new Thickness(0, 0, 0, 8)
            });

            var table = CreateStyledTable(42, 82, 0, 74, 56, 145, 76);
            var rg = new TableRowGroup();

            var hdr = new TableRow();
            hdr.Cells.Add(MakeCell("ที่", true, TextAlignment.Center, HeaderBgBrush, 16, NavyBrush));
            hdr.Cells.Add(MakeCell("รหัสวิชา", true, TextAlignment.Center, HeaderBgBrush, 16, NavyBrush));
            hdr.Cells.Add(MakeCell("ชื่อรายวิชา", true, TextAlignment.Left, HeaderBgBrush, 16, NavyBrush));
            hdr.Cells.Add(MakeCell("ประเภท", true, TextAlignment.Center, HeaderBgBrush, 16, NavyBrush));
            hdr.Cells.Add(MakeCell("หน่วยกิต", true, TextAlignment.Center, HeaderBgBrush, 16, NavyBrush));
            hdr.Cells.Add(MakeCell("ครูผู้สอน", true, TextAlignment.Left, HeaderBgBrush, 16, NavyBrush));
            hdr.Cells.Add(MakeCell("ห้องเรียน", true, TextAlignment.Center, HeaderBgBrush, 16, NavyBrush));
            rg.Rows.Add(hdr);

            if (items.Count == 0)
            {
                var emptyRow = new TableRow();
                var emptyCell = MakeCell("ยังไม่มีรายการลงทะเบียนเรียนสำหรับห้องเรียนนี้", false, TextAlignment.Center, null, 16, MutedTextBrush);
                emptyCell.ColumnSpan = 7;
                emptyRow.Cells.Add(emptyCell);
                rg.Rows.Add(emptyRow);
            }
            else
            {
                int seq = 0;
                foreach (var grp in items.GroupBy(x => x.GroupName))
                {
                    var grpRow = new TableRow();
                    var grpCell = MakeCell($"กลุ่มสาระการเรียนรู้ : {grp.Key} ({grp.Count()} วิชา · {grp.Sum(x => x.Credits):0.0} หน่วยกิต)", true, TextAlignment.Left, SoftBgBrush, 16, NavyBrush);
                    grpCell.ColumnSpan = 7;
                    grpRow.Cells.Add(grpCell);
                    rg.Rows.Add(grpRow);

                    foreach (var it in grp)
                    {
                        seq++;
                        var tr = new TableRow();
                        tr.Cells.Add(MakeCell(seq.ToString(), false, TextAlignment.Center, null, 16));
                        tr.Cells.Add(MakeCell(it.Code, true, TextAlignment.Center, null, 16));
                        tr.Cells.Add(MakeCell(it.Name, false, TextAlignment.Left, null, 16));
                        tr.Cells.Add(MakeCell(it.Type, false, TextAlignment.Center, null, 15.5));
                        tr.Cells.Add(MakeCell($"{it.Credits:0.0}", false, TextAlignment.Center, null, 16));
                        tr.Cells.Add(MakeCell(string.IsNullOrWhiteSpace(it.Teacher) ? "-" : it.Teacher, false, TextAlignment.Left, null, 15.5));
                        tr.Cells.Add(MakeCell(string.IsNullOrWhiteSpace(it.Classroom) ? "-" : it.Classroom, false, TextAlignment.Center, null, 15.5));
                        rg.Rows.Add(tr);
                    }
                }

                var sumRow = new TableRow();
                var sumLbl = MakeCell($"รวมทั้งสิ้น {items.Count} รายวิชา", true, TextAlignment.Right, HeaderBgBrush, 16, NavyBrush);
                sumLbl.ColumnSpan = 4;
                sumRow.Cells.Add(sumLbl);
                sumRow.Cells.Add(MakeCell($"{totalCredits:0.0}", true, TextAlignment.Center, HeaderBgBrush, 16, NavyBrush));
                var sumTail = MakeCell(string.Empty, false, TextAlignment.Left, HeaderBgBrush, 16);
                sumTail.ColumnSpan = 2;
                sumRow.Cells.Add(sumTail);
                rg.Rows.Add(sumRow);
            }

            table.RowGroups.Add(rg);
            doc.Blocks.Add(table);
            AddSignatures(doc, school);
            return doc;
        }
    }
}

