using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Shapes;
using Microsoft.Data.Sqlite;
using System.Windows.Media.Imaging;
using System.IO;

namespace StudentTest.Views
{
    public partial class ScoreReportWindow : Window
    {
        private List<StudentScoreModel> _students;
        private TeacherSubjectModel _subject;
        private string _dbPath;
        private ImageSource _schoolLogo = null; // เก็บภาพโลโก้

        public ScoreReportWindow(List<StudentScoreModel> students, TeacherSubjectModel subject, string dbPath)
        {
            InitializeComponent();
            _students = students;
            _subject = subject;
            _dbPath = dbPath;

            LoadSchoolData(); // 🌟 วิ่งไปดึงข้อมูลและ Logo จากฐานข้อมูล
            GeneratePreview();
        }

        // ===================================
        // 🌟 ดึงข้อมูลโรงเรียนและ Logo ด้วยโค้ดของคุณครู
        // ===================================
        private void LoadSchoolData()
        {
            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    // 🛑 เปลี่ยนชื่อตารางเป็นชื่อที่คุณเก็บข้อมูลโรงเรียนไว้ (เช่น SchoolProfile, Settings, ฯลฯ)
                    string query = "SELECT * FROM SchoolProfile LIMIT 1";

                    using (var cmd = new SqliteCommand(query, connection))
                    {
                        using (var reader = cmd.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                // 1. โหลดชื่อโรงเรียน
                                try { if (reader["SchoolName"] != DBNull.Value) TxtSchoolName.Text = reader["SchoolName"].ToString(); } catch { }

                                // 2. โหลดชื่อครูผู้สอน
                                try { if (reader["TeacherName"] != DBNull.Value) TxtTeacherName.Text = reader["TeacherName"].ToString(); } catch { }

                                // 3. โหลดโลโก้ (ใช้โค้ดที่คุณครูให้มาเป๊ะๆ)
                                try
                                {
                                    if (reader["SchoolLogo"] != DBNull.Value)
                                    {
                                        byte[] imageBytes = (byte[])reader["SchoolLogo"];
                                        if (imageBytes.Length > 0)
                                        {
                                            using (var ms = new MemoryStream(imageBytes))
                                            {
                                                var bitmap = new BitmapImage();
                                                bitmap.BeginInit();
                                                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                                                bitmap.StreamSource = ms;
                                                bitmap.EndInit();

                                                _schoolLogo = bitmap; // เก็บไว้ใช้แสดงในหน้ากระดาษ
                                            }
                                        }
                                    }
                                }
                                catch { }
                            }
                        }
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

            FlowDocument setDoc = new FlowDocument();
            setDoc.PagePadding = new Thickness(50, 50, 50, 60);
            setDoc.PageWidth = 794;
            setDoc.PageHeight = 1123;
            setDoc.ColumnWidth = 794;
            setDoc.FontFamily = new FontFamily("Tahoma");
            setDoc.FontSize = 14;
            setDoc.Background = Brushes.White;

            // ===================================
            // 1. ส่วนหัวกระดาษ (จัดวางโลโก้และข้อความกึ่งกลาง สะอาดตา)
            // ===================================
            if (_schoolLogo != null)
            {
                Image logoImg = new Image { Source = _schoolLogo, Width = 80, Height = 80, Stretch = Stretch.Uniform };
                Paragraph logoPara = new Paragraph(new InlineUIContainer(logoImg));
                logoPara.TextAlignment = TextAlignment.Center;
                logoPara.Margin = new Thickness(0, 0, 0, 10);
                setDoc.Blocks.Add(logoPara);
            }
            else
            {
                Paragraph logoPara = new Paragraph(new Run("LOGO"))
                {
                    FontSize = 24,
                    Foreground = Brushes.Gray,
                    TextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 10)
                };
                setDoc.Blocks.Add(logoPara);
            }

            Paragraph headerPara = new Paragraph();
            headerPara.TextAlignment = TextAlignment.Center;
            headerPara.LineHeight = 25;
            headerPara.Inlines.Add(new Run($"{TxtSchoolName.Text}\n") { FontSize = 18, FontWeight = FontWeights.Bold });
            headerPara.Inlines.Add(new Run($"{TxtExamName.Text}\n") { FontSize = 16, FontWeight = FontWeights.Bold });
            headerPara.Inlines.Add(new Run($"รายวิชา: {_subject.SubjectName} ({_subject.SubjectCode})    ระดับชั้น: {_subject.ClassLevel}") { FontSize = 14 });
            headerPara.Margin = new Thickness(0, 0, 0, 20);
            setDoc.Blocks.Add(headerPara);

            // ===================================
            // 2. ตารางคะแนน (มาตรฐาน สพฐ.)
            // ===================================
            Table table = new Table();
            table.CellSpacing = 0;
            table.BorderBrush = Brushes.Black;
            table.BorderThickness = new Thickness(1, 1, 0, 0);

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

            // ===================================
            // 3. ส่วนท้ายกระดาษ (ลายเซ็นครูผู้สอน)
            // ===================================
            Table signTable = new Table();
            signTable.Margin = new Thickness(0, 40, 0, 0);
            signTable.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
            signTable.Columns.Add(new TableColumn { Width = new GridLength(300) });

            TableRow signRow = new TableRow();
            signRow.Cells.Add(new TableCell());

            Paragraph signText = new Paragraph();
            signText.TextAlignment = TextAlignment.Center;
            signText.LineHeight = 25;
            signText.Inlines.Add(new Run("ลงชื่อ........................................................................\n"));

            string tName = string.IsNullOrWhiteSpace(TxtTeacherName.Text) ? ".................................................." : TxtTeacherName.Text;
            signText.Inlines.Add(new Run($"( {tName} )\n"));
            signText.Inlines.Add(new Run("ครูผู้สอน / ผู้ประเมิน"));

            signRow.Cells.Add(new TableCell(signText));
            TableRowGroup signGroup = new TableRowGroup();
            signGroup.Rows.Add(signRow);
            signTable.RowGroups.Add(signGroup);

            setDoc.Blocks.Add(signTable);

            // =======================================================
            IDocumentPaginatorSource idpSource = setDoc;
            DocumentPaginator paginator = idpSource.DocumentPaginator;
            paginator.PageSize = new Size(794, 1123);
            paginator.ComputePageCount();

            for (int pageIdx = 0; pageIdx < paginator.PageCount; pageIdx++)
            {
                DocumentPage docPage = paginator.GetPage(pageIdx);
                FixedPage fixedPage = new FixedPage();
                fixedPage.Width = 794;
                fixedPage.Height = 1123;
                fixedPage.Background = Brushes.White;

                Rectangle pageContentRect = new Rectangle();
                pageContentRect.Width = 794;
                pageContentRect.Height = 1123;
                pageContentRect.Fill = new VisualBrush(docPage.Visual)
                {
                    Stretch = Stretch.None,
                    AlignmentX = AlignmentX.Left,
                    AlignmentY = AlignmentY.Top
                };
                fixedPage.Children.Add(pageContentRect);

                PageContent fixedPageContent = new PageContent();
                ((System.Windows.Markup.IAddChild)fixedPageContent).AddChild(fixedPage);
                masterFixedDoc.Pages.Add(fixedPageContent);
            }

            DocViewer.Document = masterFixedDoc;
        }

        private TableCell CreateCell(string text, bool isHeader, TextAlignment alignment)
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