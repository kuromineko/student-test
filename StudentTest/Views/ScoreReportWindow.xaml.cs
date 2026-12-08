using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Data.Sqlite;
using StudentTest.Services;

namespace StudentTest.Views
{
    public partial class ScoreReportWindow : Window
    {
        private readonly List<StudentScoreModel> _students;
        private readonly TeacherSubjectModel _subject;
        private readonly string _dbPath;
        private ImageSource? _schoolLogo;

        public ScoreReportWindow(
            List<StudentScoreModel> students,
            TeacherSubjectModel subject,
            string dbPath,
            string? schoolName = null,
            ImageSource? schoolLogo = null,
            string? teacherName = null)
        {
            InitializeComponent();
            _students = students;
            _subject = subject;
            _dbPath = dbPath;
            _schoolLogo = schoolLogo;

            if (!string.IsNullOrWhiteSpace(schoolName))
            {
                TxtSchoolName.Text = schoolName;
            }
            if (!string.IsNullOrWhiteSpace(teacherName))
            {
                TxtTeacherName.Text = teacherName;
            }

            LoadSchoolData();
            GeneratePreview();
        }

        private void LoadSchoolData()
        {
            try
            {
                using var connection = new SqliteConnection($"Data Source={_dbPath}");
                connection.Open();

                // โหลดข้อมูลโรงเรียนและโลโก้จากตาราง MasterSchoolInfo
                using (var cmd = new SqliteCommand("SELECT SchoolName, SchoolLogo FROM MasterSchoolInfo LIMIT 1", connection))
                using (var reader = cmd.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        if (string.IsNullOrWhiteSpace(TxtSchoolName.Text) && reader["SchoolName"] != DBNull.Value)
                        {
                            TxtSchoolName.Text = reader["SchoolName"]?.ToString() ?? string.Empty;
                        }

                        if (_schoolLogo == null && reader["SchoolLogo"] != DBNull.Value)
                        {
                            byte[] imageBytes = (byte[])reader["SchoolLogo"];
                            if (imageBytes.Length > 0)
                            {
                                using var ms = new MemoryStream(imageBytes);
                                var bitmap = new BitmapImage();
                                bitmap.BeginInit();
                                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                                bitmap.StreamSource = ms;
                                bitmap.EndInit();
                                bitmap.Freeze();
                                _schoolLogo = bitmap;
                            }
                        }
                    }
                }

                // โหลดชื่อโครงการสอบและภาคเรียนจาก ExamProjects
                string projectQuery = _subject.ProjectId > 0
                    ? "SELECT ProjectName, Semester, AcademicYear FROM ExamProjects WHERE ProjectId = @pid LIMIT 1"
                    : "SELECT ProjectName, Semester, AcademicYear FROM ExamProjects ORDER BY ProjectId DESC LIMIT 1";
                using (var projCmd = new SqliteCommand(projectQuery, connection))
                {
                    if (_subject.ProjectId > 0) projCmd.Parameters.AddWithValue("@pid", _subject.ProjectId);
                    using var projReader = projCmd.ExecuteReader();
                    if (projReader.Read())
                    {
                        string projName = projReader["ProjectName"]?.ToString() ?? string.Empty;
                        string semester = projReader["Semester"]?.ToString() ?? string.Empty;
                        string year = projReader["AcademicYear"]?.ToString() ?? string.Empty;
                        if (!string.IsNullOrWhiteSpace(projName))
                        {
                            TxtExamName.Text = $"รายงานสรุปผลคะแนน {projName} ภาคเรียนที่ {semester}/{year}";
                        }
                    }
                }

                // ถ้ายังไม่มีชื่อครู ให้ดึงจาก ExamSubjects ของวิชานี้
                if (string.IsNullOrWhiteSpace(TxtTeacherName.Text))
                {
                    using var teacherCmd = new SqliteCommand("SELECT TeacherName FROM ExamSubjects WHERE SubjectCode = @code LIMIT 1", connection);
                    teacherCmd.Parameters.AddWithValue("@code", _subject.SubjectCode);
                    object? teacherObj = teacherCmd.ExecuteScalar();
                    if (teacherObj != null && teacherObj != DBNull.Value)
                    {
                        TxtTeacherName.Text = teacherObj.ToString() ?? string.Empty;
                    }
                }
            }
            catch { }
        }

        private void BtnUpdatePreview_Click(object sender, RoutedEventArgs e)
        {
            GeneratePreview();
        }

        private void GeneratePreview()
        {
            FixedDocument masterFixedDoc = new FixedDocument();
            masterFixedDoc.DocumentPaginator.PageSize = new Size(794, 1123);

            FlowDocument setDoc = new FlowDocument
            {
                PagePadding = new Thickness(44, 36, 44, 44),
                PageWidth = 794,
                PageHeight = 1123,
                ColumnWidth = 794,
                FontFamily = new FontFamily("TH SarabunPSK, TH Sarabun New, Sarabun, Tahoma"),
                FontSize = 17,
                Background = Brushes.White
            };

            var schoolHeader = AcademicHelper.GetSchoolHeaderInfo(_dbPath);

            // เวลาพิมพ์ด้านขวาบน
            setDoc.Blocks.Add(new Paragraph(new Run($"พิมพ์เมื่อ: {AcademicHelper.FormatThaiNowFull()}"))
            {
                FontSize = 13.5,
                Foreground = Brushes.DimGray,
                TextAlignment = TextAlignment.Right,
                Margin = new Thickness(0, 0, 0, 4)
            });

            // 1. ส่วนหัวกระดาษ (ตราโรงเรียน + ชื่อโรงเรียนเท่านั้น สะอาดเป็นทางการ)
            if (_schoolLogo != null)
            {
                Image logoImg = new Image { Source = _schoolLogo, Width = 64, Height = 64, Stretch = Stretch.Uniform };
                Paragraph logoPara = new Paragraph(new InlineUIContainer(logoImg))
                {
                    TextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 4)
                };
                setDoc.Blocks.Add(logoPara);
            }

            Paragraph headerPara = new Paragraph
            {
                TextAlignment = TextAlignment.Center,
                LineHeight = 26,
                Margin = new Thickness(0, 0, 0, 14),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x1B, 0x3B, 0x6F)),
                BorderThickness = new Thickness(0, 0, 0, 2.5),
                Padding = new Thickness(0, 0, 0, 8)
            };
            headerPara.Inlines.Add(new Run($"{TxtSchoolName.Text}\n") { FontSize = 25, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(0x1B, 0x3B, 0x6F)) });
            headerPara.Inlines.Add(new Run($"{TxtExamName.Text}\n") { FontSize = 20, FontWeight = FontWeights.Bold });
            headerPara.Inlines.Add(new Run($"รายวิชา: {_subject.SubjectName} ({_subject.SubjectCode})    ระดับชั้น: {_subject.ClassLevel}    คะแนนเต็ม: {_subject.TotalQuestions}") { FontSize = 17 });
            setDoc.Blocks.Add(headerPara);

            // 2. ตารางคะแนน
            Table table = new Table
            {
                CellSpacing = 0,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1, 1, 0, 0)
            };

            table.Columns.Add(new TableColumn { Width = new GridLength(60) });
            table.Columns.Add(new TableColumn { Width = new GridLength(120) });
            table.Columns.Add(new TableColumn { Width = new GridLength(284) });
            table.Columns.Add(new TableColumn { Width = new GridLength(80) });
            table.Columns.Add(new TableColumn { Width = new GridLength(150) });

            TableRowGroup headerGroup = new TableRowGroup();
            TableRow headerRow = new TableRow { Background = Brushes.LightGray };
            headerRow.Cells.Add(CreateCell("ลำดับที่", true, TextAlignment.Center));
            headerRow.Cells.Add(CreateCell("เลขประจำตัว", true, TextAlignment.Center));
            headerRow.Cells.Add(CreateCell("ชื่อ - สกุล", true, TextAlignment.Center));
            headerRow.Cells.Add(CreateCell("คะแนน", true, TextAlignment.Center));
            headerRow.Cells.Add(CreateCell("หมายเหตุ", true, TextAlignment.Center));
            headerGroup.Rows.Add(headerRow);
            table.RowGroups.Add(headerGroup);

            TableRowGroup dataGroup = new TableRowGroup();
            int index = 1;
            foreach (var s in _students)
            {
                TableRow row = new TableRow();
                row.Cells.Add(CreateCell(index.ToString(), false, TextAlignment.Center));
                row.Cells.Add(CreateCell(s.StudentId, false, TextAlignment.Center));
                row.Cells.Add(CreateCell(" " + s.StudentName, false, TextAlignment.Left));

                TableCell scoreCell = CreateCell(s.DisplayScore, false, TextAlignment.Center);
                if (s.IsGraded)
                {
                    scoreCell.Foreground = Brushes.Black;
                    scoreCell.FontWeight = FontWeights.Bold;
                }
                else
                {
                    scoreCell.Foreground = Brushes.Gray;
                }
                row.Cells.Add(scoreCell);
                row.Cells.Add(CreateCell(s.IsGraded ? "" : "ขาดสอบ", false, TextAlignment.Center));

                dataGroup.Rows.Add(row);
                index++;
            }
            table.RowGroups.Add(dataGroup);
            setDoc.Blocks.Add(table);

            // 2.5 สถิติสรุปผลการสอบ (พร้อม S.D. และอัตราผ่านเกณฑ์ 50%)
            var gradedList = _students.Where(s => s.IsGraded).ToList();
            string statsLine;
            if (gradedList.Count > 0)
            {
                double avg = gradedList.Average(s => s.Score);
                double variance = gradedList.Sum(s => Math.Pow(s.Score - avg, 2)) / gradedList.Count;
                double sd = Math.Sqrt(variance);
                int passCnt = _subject.TotalQuestions > 0 ? gradedList.Count(s => (s.Score / _subject.TotalQuestions) >= 0.5) : 0;
                double passPct = Math.Round((passCnt / (double)gradedList.Count) * 100.0, 1);
                statsLine = $"สรุปผล: นักเรียนทั้งหมด {_students.Count} คน | เข้าสอบ {gradedList.Count} คน | ขาดสอบ {_students.Count - gradedList.Count} คน | สูงสุด {gradedList.Max(s => s.Score):0.##} | ต่ำสุด {gradedList.Min(s => s.Score):0.##} | เฉลี่ย {avg:0.00} (S.D. = {sd:0.00}) | ผ่านเกณฑ์ ≥50% : {passCnt} คน ({passPct:0.0}%)";
            }
            else
            {
                statsLine = $"สรุปผล: นักเรียนทั้งหมด {_students.Count} คน | ยังไม่มีผลคะแนนที่บันทึก";
            }

            setDoc.Blocks.Add(new Paragraph(new Run(statsLine))
            {
                FontSize = 15.5,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 12, 0, 0)
            });

            // 3. ส่วนท้ายกระดาษ (ลายเซ็นทางการ 3 ระดับ)
            Table signTable = new Table { Margin = new Thickness(0, 26, 0, 0) };
            signTable.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
            signTable.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
            signTable.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });

            TableRow signRow = new TableRow();
            string tName = string.IsNullOrWhiteSpace(TxtTeacherName.Text) ? "........................................" : TxtTeacherName.Text.Trim();
            string sName = string.IsNullOrWhiteSpace(schoolHeader.SignerName) ? "........................................" : schoolHeader.SignerName.Trim();
            string dName = string.IsNullOrWhiteSpace(schoolHeader.DirectorName) ? "........................................" : schoolHeader.DirectorName.Trim();

            signRow.Cells.Add(CreateSignCell(tName, "ครูผู้สอน / ผู้รายงานผล"));
            signRow.Cells.Add(CreateSignCell(sName, schoolHeader.SignerTitle));
            signRow.Cells.Add(CreateSignCell(dName, schoolHeader.DirectorTitle));

            TableRowGroup signGroup = new TableRowGroup();
            signGroup.Rows.Add(signRow);
            signTable.RowGroups.Add(signGroup);
            setDoc.Blocks.Add(signTable);

            IDocumentPaginatorSource idpSource = setDoc;
            DocumentPaginator paginator = idpSource.DocumentPaginator;
            paginator.PageSize = new Size(794, 1123);
            paginator.ComputePageCount();

            for (int pageIdx = 0; pageIdx < paginator.PageCount; pageIdx++)
            {
                DocumentPage docPage = paginator.GetPage(pageIdx);
                FixedPage fixedPage = new FixedPage { Width = 794, Height = 1123, Background = Brushes.White };

                Rectangle pageContentRect = new Rectangle
                {
                    Width = 794,
                    Height = 1123,
                    Fill = new VisualBrush(docPage.Visual)
                    {
                        Stretch = Stretch.None,
                        AlignmentX = AlignmentX.Left,
                        AlignmentY = AlignmentY.Top
                    }
                };
                fixedPage.Children.Add(pageContentRect);

                PageContent fixedPageContent = new PageContent();
                ((System.Windows.Markup.IAddChild)fixedPageContent).AddChild(fixedPage);
                masterFixedDoc.Pages.Add(fixedPageContent);
            }

            DocViewer.Document = masterFixedDoc;
        }

        private static TableCell CreateSignCell(string personName, string roleTitle)
        {
            var p = new Paragraph { TextAlignment = TextAlignment.Center, FontSize = 15.5, LineHeight = 24, Margin = new Thickness(4, 8, 4, 0) };
            p.Inlines.Add(new Run("ลงชื่อ .............................................\n"));
            p.Inlines.Add(new Run($"( {personName} )\n") { FontWeight = FontWeights.Bold });
            p.Inlines.Add(new Run(roleTitle));
            return new TableCell(p);
        }

        private static TableCell CreateCell(string text, bool isHeader, TextAlignment alignment)
        {
            return new TableCell(new Paragraph(new Run(text))
            {
                FontWeight = isHeader ? FontWeights.Bold : FontWeights.Normal,
                Padding = new Thickness(5, 8, 5, 8),
                TextAlignment = alignment
            })
            {
                BorderThickness = new Thickness(0, 0, 1, 1),
                BorderBrush = Brushes.Black
            };
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            if (DocViewer.Document != null)
            {
                PrintDialog printDialog = new PrintDialog();
                if (printDialog.ShowDialog() == true)
                {
                    printDialog.PrintDocument(((FixedDocument)DocViewer.Document).DocumentPaginator, $"Score_Report_{_subject.SubjectCode}");
                }
            }
        }
    }
}