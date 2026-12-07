using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Data.Sqlite;

namespace StudentTest.Views
{
    public class QuestionModel
    {
        public int QuestionNo { get; set; }
        public string QuestionText { get; set; }
        public string Choice1 { get; set; }
        public string Choice2 { get; set; }
        public string Choice3 { get; set; }
        public string Choice4 { get; set; }
        public string ImagePath { get; set; }
        public int CorrectAnswer { get; set; }
    }

    public partial class QuestionPaperGeneratorWindow : Window
    {
        private string _dbPath;
        private TeacherSubjectModel _subject;
        private string _schoolName;
        private string _teacherName;
        private List<QuestionModel> _allQuestions;
        private Random _rng = new Random();
        private ImageSource _schoolLogo;

        // ตัวแปรเช็คว่าเปิดหน้าต่างมาครั้งแรกหรือเปล่า
        private bool _isInitialLoad = true;

        public QuestionPaperGeneratorWindow(string dbPath, TeacherSubjectModel subject, string schoolName = "โรงเรียนทดสอบระบบ", ImageSource schoolLogo = null, string teacherName = "ไม่ระบุ")
        {
            InitializeComponent();
            _dbPath = dbPath;
            _subject = subject;
            _schoolName = schoolName;
            _schoolLogo = schoolLogo;
            _teacherName = teacherName;

            TxtSubjectName.Text = $"{_subject.SubjectCode} - {_subject.SubjectName}\n(จำนวน {_subject.TotalQuestions} ข้อ)";

            LoadQuestionsFromDatabase();

            // ตอนโหลดครั้งแรกให้ Preview แค่โชว์หน้าตา แต่ยังไม่บันทึกเฉลยลง Database 
            // ป้องกันการเผลอไปลบเฉลยเดิมโดยที่ครูยังไม่ได้ตั้งใจกดสุ่ม
            GeneratePreview(saveToDatabase: false);
            _isInitialLoad = false;
        }

        private void LoadQuestionsFromDatabase()
        {
            _allQuestions = new List<QuestionModel>();
            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string query = "SELECT * FROM Questions WHERE SubjectCode = @code ORDER BY QuestionNo";
                    using (var command = new SqliteCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@code", _subject.SubjectCode);
                        using (var reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                string imgPath = "";
                                try { imgPath = reader["ImagePath"] != DBNull.Value ? reader["ImagePath"].ToString() : ""; } catch { }

                                int correctAns = 0;
                                try { correctAns = reader["CorrectAnswer"] != DBNull.Value ? Convert.ToInt32(reader["CorrectAnswer"]) : 0; } catch { }

                                _allQuestions.Add(new QuestionModel
                                {
                                    QuestionNo = Convert.ToInt32(reader["QuestionNo"]),
                                    QuestionText = reader["QuestionText"].ToString(),
                                    Choice1 = reader["Choice1"].ToString(),
                                    Choice2 = reader["Choice2"].ToString(),
                                    Choice3 = reader["Choice3"].ToString(),
                                    Choice4 = reader["Choice4"].ToString(),
                                    ImagePath = imgPath,
                                    CorrectAnswer = correctAns
                                });
                            }
                        }
                    }
                }
            }
            catch { }

            if (_allQuestions.Count == 0)
            {
                for (int i = 1; i <= _subject.TotalQuestions; i++)
                {
                    _allQuestions.Add(new QuestionModel
                    {
                        QuestionNo = i,
                        QuestionText = $"พิจารณาข้อมูลต่อไปนี้ แล้วตอบคำถามข้อที่ {i} (ข้อมูลจำลอง)",
                        Choice1 = "คำตอบที่ 1",
                        Choice2 = "คำตอบที่ 2",
                        Choice3 = "คำตอบที่ 3",
                        Choice4 = "คำตอบที่ 4",
                        ImagePath = "",
                        CorrectAnswer = (i % 4) + 1
                    });
                }
            }
        }

        // ==========================================
        // 🌟 Event กดปุ่มสุ่มชุดข้อสอบ
        // ==========================================
        private void BtnGenerate_Click(object sender, RoutedEventArgs e)
        {
            // 1. ล้างเฉลยของเก่าทิ้งทั้งหมดก่อน เพื่อกันชุดที่เกินมาค้างในระบบ
            ClearOldAnswerKeys();

            // 2. สร้างพรีวิวและบันทึกชุดใหม่ลงไป
            GeneratePreview(saveToDatabase: true);

            MessageBox.Show("สุ่มชุดข้อสอบและบันทึกเฉลยลงระบบเรียบร้อยแล้ว!\nสามารถนำไปปริ้นท์และใช้ตรวจได้ทันที", "สร้างชุดข้อสอบสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // ==========================================
        // 🌟 Event กดปุ่มล้างชุดข้อสอบ (Reset)
        // ==========================================
        private void BtnClearSets_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("คุณต้องการล้างชุดข้อสอบที่สุ่มไว้ทั้งหมดใช่หรือไม่?\n\n(ระบบจะกลับไปเริ่มต้นที่ 1 ชุด และลบเฉลยที่บันทึกไว้ออกทั้งหมด)", "ยืนยันการรีเซ็ต", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            {
                ClearOldAnswerKeys();
                TxtSetCount.Text = "1";
                GeneratePreview(saveToDatabase: false);
                MessageBox.Show("ล้างข้อมูลชุดข้อสอบเรียบร้อยแล้ว", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        // ==========================================
        // 🌟 ฟังก์ชันจัดการฐานข้อมูล AnswerKeys
        // ==========================================
        private void ClearOldAnswerKeys()
        {
            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();

                    // สร้างตารางเผื่อไว้กรณีที่รันครั้งแรกและตารางยังไม่ถูกสร้าง
                    string createTableQuery = @"
                        CREATE TABLE IF NOT EXISTS AnswerKeys (
                            SubjectCode TEXT NOT NULL,
                            TestSet INTEGER NOT NULL,
                            Answers TEXT NOT NULL,
                            PRIMARY KEY(SubjectCode, TestSet)
                        )";
                    using (var createCmd = new SqliteCommand(createTableQuery, connection))
                    {
                        createCmd.ExecuteNonQuery();
                    }

                    // ลบเฉลยเดิมเฉพาะวิชานี้ทิ้ง
                    string query = "DELETE FROM AnswerKeys WHERE SubjectCode = @code";
                    using (var command = new SqliteCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@code", _subject.SubjectCode);
                        command.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("พบข้อผิดพลาดในการล้างข้อมูลเก่า: " + ex.Message, "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void SaveAnswerKeyToDatabase(string subjectCode, int testSetNumber, List<int> shuffledCorrectAnswers)
        {
            string answerString = string.Join(",", shuffledCorrectAnswers);

            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string query = @"
                        INSERT INTO AnswerKeys (SubjectCode, TestSet, Answers) 
                        VALUES (@code, @set, @answers)
                        ON CONFLICT(SubjectCode, TestSet) 
                        DO UPDATE SET Answers = @answers;";

                    using (var command = new SqliteCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@code", subjectCode);
                        command.Parameters.AddWithValue("@set", testSetNumber);
                        command.Parameters.AddWithValue("@answers", answerString);
                        command.ExecuteNonQuery();
                    }
                }
            }
            catch { }
        }

        // ==========================================
        // 🌟 สร้างบาร์โค้ด
        // ==========================================
        private StackPanel CreateBarcodeSection(string barcodeData)
        {
            StackPanel wrapper = new StackPanel { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Right };

            StackPanel bars = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Random rnd = new Random(barcodeData.GetHashCode());

            for (int i = 0; i < 35; i++)
            {
                int barWidth = rnd.Next(1, 3);
                int spaceWidth = rnd.Next(1, 3);
                bars.Children.Add(new Rectangle { Width = barWidth, Height = 25, Fill = Brushes.Black, Margin = new Thickness(0, 0, spaceWidth, 0) });
            }

            TextBlock bcText = new TextBlock
            {
                Text = $"*{barcodeData}*",
                FontSize = 10,
                FontFamily = new FontFamily("Consolas"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            };

            wrapper.Children.Add(bars);
            wrapper.Children.Add(bcText);
            return wrapper;
        }

        // ==========================================
        // 🌟 สร้างเอกสารแบบ Fixed Document
        // ==========================================
        private void GeneratePreview(bool saveToDatabase = true)
        {
            int setCount = 1;
            if (int.TryParse(TxtSetCount.Text, out int parsed)) setCount = parsed > 0 ? parsed : 1;

            string examType = "กลางภาค";
            if (RbExamUnit.IsChecked == true) examType = "ท้ายหน่วย";
            else if (RbExamFinal.IsChecked == true) examType = "ปลายภาค";

            FixedDocument masterFixedDoc = new FixedDocument();
            masterFixedDoc.DocumentPaginator.PageSize = new Size(794, 1123);

            for (int setIndex = 1; setIndex <= setCount; setIndex++)
            {
                FlowDocument setDoc = new FlowDocument();
                setDoc.PagePadding = new Thickness(40, 40, 40, 80);
                setDoc.PageWidth = 794;
                setDoc.PageHeight = 1123;
                setDoc.ColumnWidth = 794;
                setDoc.FontFamily = new FontFamily("Tahoma");
                setDoc.FontSize = 14;
                setDoc.Background = Brushes.White;
                setDoc.TextAlignment = TextAlignment.Left;

                // ================== สร้างหน้าปก ==================
                StackPanel coverPanel = new StackPanel { Margin = new Thickness(10) };

                if (_schoolLogo != null)
                {
                    Image logoImg = new Image { Source = _schoolLogo, Width = 120, Height = 120, Margin = new Thickness(0, 0, 0, 10), HorizontalAlignment = HorizontalAlignment.Center };
                    coverPanel.Children.Add(logoImg);
                }
                else
                {
                    TextBlock fallbackLogo = new TextBlock { Text = "❖ ❖ ❖", FontSize = 30, Foreground = Brushes.DarkBlue, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) };
                    coverPanel.Children.Add(fallbackLogo);
                }

                TextBlock schoolNameTitle = new TextBlock { Text = _schoolName, FontSize = 24, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 20) };
                coverPanel.Children.Add(schoolNameTitle);

                Border box1 = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(1), Padding = new Thickness(20), Margin = new Thickness(0, 0, 0, 5) };
                Grid grid1 = new Grid();
                grid1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid1.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                grid1.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                TextBlock t1 = new TextBlock { Text = "ชื่อ-สกุล ..........................................................................", Margin = new Thickness(0, 0, 0, 15), FontSize = 14, FontWeight = FontWeights.Bold };
                Grid.SetRow(t1, 0); Grid.SetColumn(t1, 0); grid1.Children.Add(t1);

                TextBlock t2 = new TextBlock { Text = "เลขที่นั่งสอบ ..............................................................", Margin = new Thickness(0, 0, 0, 15), FontSize = 14, FontWeight = FontWeights.Bold };
                Grid.SetRow(t2, 0); Grid.SetColumn(t2, 1); grid1.Children.Add(t2);

                TextBlock t3 = new TextBlock { Text = "สถานที่สอบ .......................................................................", FontSize = 14, FontWeight = FontWeights.Bold };
                Grid.SetRow(t3, 1); Grid.SetColumn(t3, 0); grid1.Children.Add(t3);

                TextBlock t4 = new TextBlock { Text = "ห้องสอบ .....................................................................", FontSize = 14, FontWeight = FontWeights.Bold };
                Grid.SetRow(t4, 1); Grid.SetColumn(t4, 1); grid1.Children.Add(t4);

                box1.Child = grid1;
                coverPanel.Children.Add(box1);

                Border box2 = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(1), Padding = new Thickness(20, 30, 20, 30), Margin = new Thickness(0, 0, 0, 5) };
                StackPanel sp2 = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                sp2.Children.Add(new TextBlock { Text = $"รหัสวิชา {_subject.SubjectCode}   วิชา {_subject.SubjectName}", FontSize = 18, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 15) });
                sp2.Children.Add(new TextBlock { Text = $"แบบทดสอบมีทั้งหมด {_allQuestions.Count} ข้อ", FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 5) });
                sp2.Children.Add(new TextBlock { Text = $"( ให้นักเรียนตรวจสอบความครบถ้วนก่อนเริ่มทำข้อสอบ )", FontSize = 14, Foreground = Brushes.Gray, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 15) });
                sp2.Children.Add(new TextBlock { Text = $"รหัสชุดข้อสอบ: ชุดที่ {setIndex}", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Center });
                box2.Child = sp2;
                coverPanel.Children.Add(box2);

                Border box3 = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(1), Padding = new Thickness(20), Margin = new Thickness(0, 0, 0, 5) };
                StackPanel sp3 = new StackPanel();
                sp3.Children.Add(new TextBlock { Text = "คำชี้แจง", FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) });

                string[] rules = {
                    "1. ห้ามเปิดข้อสอบก่อนได้รับอนุญาตจากกรรมการคุมสอบ",
                    "2. ให้เขียนชื่อ-สกุล เลขที่นั่งสอบ สถานที่สอบ และห้องสอบ ลงในกล่องด้านบนของปกข้อสอบ",
                    "3. ตรวจสอบข้อมูลในกระดาษคำตอบว่าถูกต้องตรงกับข้อมูลของตนเองหรือไม่ หากไม่ถูกต้องให้รีบแจ้งกรรมการคุมสอบ",
                    "4. ให้ใช้ดินสอดำ 2B ระบายวงกลมตัวเลือกในกระดาษคำตอบให้เต็มวง และระบายรหัสชุดข้อสอบให้ตรงกับปก",
                    "5. ห้ามนำแบบทดสอบและกระดาษคำตอบออกจากห้องสอบโดยเด็ดขาด",
                    "6. ไม่อนุญาตให้ผู้เข้าสอบออกจากห้องสอบก่อนหมดเวลาสอบ และต้องได้รับอนุญาตจากกรรมการคุมสอบ"
                };

                foreach (var r in rules)
                {
                    sp3.Children.Add(new TextBlock
                    {
                        Text = r,
                        FontSize = 14,
                        Margin = new Thickness(15, 0, 0, 8),
                        TextWrapping = TextWrapping.Wrap,
                        Language = System.Windows.Markup.XmlLanguage.GetLanguage("th-TH")
                    });
                }
                box3.Child = sp3;
                coverPanel.Children.Add(box3);

                Border box4 = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(1), Padding = new Thickness(15) };
                StackPanel sp4 = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                sp4.Children.Add(new TextBlock { Text = $"เอกสารนี้เป็นเอกสารสงวนสิทธิ์ของ {_schoolName}", FontSize = 14, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 5) });
                sp4.Children.Add(new TextBlock { Text = "ห้ามเผยแพร่ อ้างอิง หรือเฉลย ก่อนได้รับอนุญาต", FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center });
                box4.Child = sp4;
                coverPanel.Children.Add(box4);

                setDoc.Blocks.Add(new BlockUIContainer(coverPanel));

                Paragraph startExamBreak = new Paragraph();
                startExamBreak.BreakPageBefore = true;
                setDoc.Blocks.Add(startExamBreak);

                // ================== สร้างหัวกระดาษหน้าข้อสอบ ==================
                StackPanel headerPanel = new StackPanel();
                TextBlock topText = new TextBlock { Text = $"โรงเรียน {_schoolName}", HorizontalAlignment = HorizontalAlignment.Right, FontWeight = FontWeights.Bold, FontSize = 15, Margin = new Thickness(0, 0, 0, 5) };
                headerPanel.Children.Add(topText);

                Border mainBox = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(1) };
                Grid headerGrid = new Grid();
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                Border logoBorder = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(10) };
                if (_schoolLogo != null)
                {
                    logoBorder.Child = new Image { Source = _schoolLogo, Width = 80, Height = 80, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                }
                else
                {
                    logoBorder.Child = new TextBlock { Text = "LOGO", FontSize = 20, Foreground = Brushes.Gray, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                }
                Grid.SetColumn(logoBorder, 0);
                headerGrid.Children.Add(logoBorder);

                StackPanel infoPanel = new StackPanel { Margin = new Thickness(15, 10, 15, 10) };
                Grid r1 = new Grid { Margin = new Thickness(0, 0, 0, 8) };
                r1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                r1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                TextBlock typeTxt = new TextBlock { Text = $"แบบทดสอบวัดผล {examType}", FontWeight = FontWeights.Bold };
                TextBlock termTxt = new TextBlock { Text = "ภาคเรียนที่ 1/2569" };
                Grid.SetColumn(typeTxt, 0); Grid.SetColumn(termTxt, 1);
                r1.Children.Add(typeTxt); r1.Children.Add(termTxt);
                infoPanel.Children.Add(r1);

                Grid r2 = new Grid { Margin = new Thickness(0, 0, 0, 8) };
                r2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                r2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                TextBlock subjTxt = new TextBlock { Text = $"รายวิชา  {_subject.SubjectName}        รหัสวิชา  {_subject.SubjectCode}" };
                TextBlock classTxt = new TextBlock { Text = $"ชั้นมัธยมศึกษาปีที่ 4" };
                Grid.SetColumn(subjTxt, 0); Grid.SetColumn(classTxt, 1);
                r2.Children.Add(subjTxt); r2.Children.Add(classTxt);
                infoPanel.Children.Add(r2);

                TextBlock qtyTxt = new TextBlock { Text = $"แบบทดสอบทั้งหมด  {_allQuestions.Count}  ข้อ        คะแนนเต็ม  {_allQuestions.Count}  คะแนน        เวลา  60  นาที", Margin = new Thickness(0, 0, 0, 8) };
                infoPanel.Children.Add(qtyTxt);

                Grid r4 = new Grid { Margin = new Thickness(0, 0, 0, 0) };
                r4.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                r4.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                r4.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                TextBlock teacherTxt = new TextBlock { Text = $"ผู้ออกข้อสอบ {_teacherName}" };
                TextBlock setTxt = new TextBlock { Text = $"รหัสชุดข้อสอบ: ชุดที่ {setIndex}", FontWeight = FontWeights.Bold, Foreground = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Right };

                Grid.SetColumn(teacherTxt, 0);
                Grid.SetColumn(setTxt, 2);
                r4.Children.Add(teacherTxt);
                r4.Children.Add(setTxt);
                infoPanel.Children.Add(r4);

                Grid.SetColumn(infoPanel, 1);
                headerGrid.Children.Add(infoPanel);
                mainBox.Child = headerGrid;
                headerPanel.Children.Add(mainBox);

                Border instBox = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(1, 0, 1, 1), Padding = new Thickness(15, 10, 15, 10), Margin = new Thickness(0, 0, 0, 10) };
                StackPanel instPanel = new StackPanel();
                instPanel.Children.Add(new TextBlock { Text = "คำชี้แจง", FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 5) });
                instPanel.Children.Add(new TextBlock { Text = $"  1. ข้อสอบแบบปรนัย {_allQuestions.Count} ข้อ" });
                instPanel.Children.Add(new TextBlock { Text = $"  2. {TxtInstruction.Text}" });
                instBox.Child = instPanel;
                headerPanel.Children.Add(instBox);

                setDoc.Blocks.Add(new BlockUIContainer(headerPanel));

                // =======================================================
                // 🚀 สุ่มข้อสอบและดึงเฉลยบันทึกลง Database (ถ้าโหมดบันทึกเปิดอยู่)
                // =======================================================
                List<QuestionModel> currentSetQuestions;

                if (setIndex == 1) currentSetQuestions = _allQuestions.ToList();
                else currentSetQuestions = _allQuestions.OrderBy(q => _rng.Next()).ToList();

                if (saveToDatabase)
                {
                    List<int> correctAnswers = currentSetQuestions.Select(q => q.CorrectAnswer).ToList();
                    SaveAnswerKeyToDatabase(_subject.SubjectCode, setIndex, correctAnswers);
                }
                // =======================================================

                Table qTable = new Table();
                qTable.CellSpacing = 10;
                qTable.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
                qTable.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
                TableRowGroup rg = new TableRowGroup();
                qTable.RowGroups.Add(rg);

                int half = (int)Math.Ceiling(currentSetQuestions.Count / 2.0);

                for (int i = 0; i < half; i++)
                {
                    TableRow row = new TableRow();
                    row.Cells.Add(CreateQuestionCell(currentSetQuestions[i], i + 1));
                    if (i + half < currentSetQuestions.Count)
                    {
                        row.Cells.Add(CreateQuestionCell(currentSetQuestions[i + half], i + half + 1));
                    }
                    else
                    {
                        row.Cells.Add(new TableCell());
                    }
                    rg.Rows.Add(row);
                }
                setDoc.Blocks.Add(qTable);

                // =======================================================
                // 🚀 แปลง FlowDocument เป็น FixedDocument เพื่อประทับ Barcode
                // =======================================================
                string barcodeData = $"SET{setIndex}-{_subject.SubjectCode}";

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

                    StackPanel barcodePanel = CreateBarcodeSection(barcodeData);
                    FixedPage.SetLeft(barcodePanel, 794 - 150);
                    FixedPage.SetTop(barcodePanel, 1123 - 70);
                    fixedPage.Children.Add(barcodePanel);

                    PageContent fixedPageContent = new PageContent();
                    ((System.Windows.Markup.IAddChild)fixedPageContent).AddChild(fixedPage);
                    masterFixedDoc.Pages.Add(fixedPageContent);
                }
            }

            DocViewer.Document = masterFixedDoc;
        }

        // ==========================================
        // 🌟 สร้างข้อสอบ 1 ข้อ (พร้อมรองรับรูปภาพ)
        // ==========================================
        private TableCell CreateQuestionCell(QuestionModel q, int displayNum)
        {
            TableCell cell = new TableCell { Padding = new Thickness(5, 5, 10, 20) };
            Paragraph p = new Paragraph { KeepTogether = true, Margin = new Thickness(0) };

            p.Inlines.Add(new Run($"{displayNum}. {q.QuestionText}\n") { FontWeight = FontWeights.Bold });

            if (!string.IsNullOrEmpty(q.ImagePath) && System.IO.File.Exists(q.ImagePath))
            {
                try
                {
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(q.ImagePath, UriKind.Absolute);
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();

                    Image img = new Image();
                    img.Source = bmp;
                    img.MaxHeight = 150;
                    img.MaxWidth = 250;
                    img.Stretch = Stretch.Uniform;

                    p.Inlines.Add(new LineBreak());
                    p.Inlines.Add(new InlineUIContainer(img));
                    p.Inlines.Add(new LineBreak());
                }
                catch { }
            }

            p.Inlines.Add(new Run($"   ก. {q.Choice1}\n"));
            p.Inlines.Add(new Run($"   ข. {q.Choice2}\n"));
            p.Inlines.Add(new Run($"   ค. {q.Choice3}\n"));
            p.Inlines.Add(new Run($"   ง. {q.Choice4}"));

            cell.Blocks.Add(p);
            return cell;
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            if (DocViewer.Document != null)
            {
                PrintDialog printDialog = new PrintDialog();
                if (printDialog.ShowDialog() == true)
                {
                    printDialog.PrintDocument(((FixedDocument)DocViewer.Document).DocumentPaginator, $"กระดาษคำถาม_{_subject.SubjectCode}");
                }
            }
        }
    }
}