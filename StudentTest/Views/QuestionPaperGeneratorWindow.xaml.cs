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
    public class QuestionModel
    {
        public int QuestionNo { get; set; }
        public string QuestionText { get; set; } = string.Empty;
        public string Choice1 { get; set; } = string.Empty;
        public string Choice2 { get; set; } = string.Empty;
        public string Choice3 { get; set; } = string.Empty;
        public string Choice4 { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public byte[]? ImageData { get; set; }
        public int CorrectAnswer { get; set; }
    }

    public partial class QuestionPaperGeneratorWindow : Window
    {
        private readonly string _dbPath;
        private readonly TeacherSubjectModel _subject;
        private readonly string _schoolName;
        private readonly string _teacherName;
        private readonly ImageSource? _schoolLogo;
        private readonly Random _rng = new();

        private List<QuestionModel> _allQuestions = new();
        private Dictionary<int, List<QuestionModel>> _generatedSets = new();
        private bool _hasRealQuestions = false;
        private string _termYearDisplay = $"1/{DateTime.Now.Year + 543}";

        public QuestionPaperGeneratorWindow(string dbPath, TeacherSubjectModel subject, string schoolName = "โรงเรียนทดสอบระบบ", ImageSource? schoolLogo = null, string teacherName = "ไม่ระบุ")
        {
            InitializeComponent();
            _dbPath = dbPath;
            _subject = subject;
            _schoolName = schoolName;
            _schoolLogo = schoolLogo;
            _teacherName = teacherName;

            TxtSubjectName.Text = $"{_subject.SubjectCode} - {_subject.SubjectName}\n(ระดับชั้น {_subject.ClassLevel} | จำนวน {_subject.TotalQuestions} ข้อ)";

            SchoolDatabaseService.EnsureSchema(_dbPath);
            LoadProjectTermInfo();
            LoadQuestionsFromDatabase();

            // พรีวิวรอบแรกโดยไม่บันทึกเฉลยทับฐานข้อมูล
            GeneratePreview(reshuffle: true, saveToDatabase: false);
        }

        private void LoadProjectTermInfo()
        {
            try
            {
                using var connection = new SqliteConnection($"Data Source={_dbPath}");
                connection.Open();
                string query = _subject.ProjectId > 0
                    ? "SELECT Semester, AcademicYear FROM ExamProjects WHERE ProjectId = @pid LIMIT 1"
                    : "SELECT Semester, AcademicYear FROM ExamProjects ORDER BY ProjectId DESC LIMIT 1";

                using var command = new SqliteCommand(query, connection);
                if (_subject.ProjectId > 0)
                {
                    command.Parameters.AddWithValue("@pid", _subject.ProjectId);
                }

                using var reader = command.ExecuteReader();
                if (reader.Read())
                {
                    string semester = reader["Semester"]?.ToString() ?? "1";
                    string year = reader["AcademicYear"]?.ToString() ?? (DateTime.Now.Year + 543).ToString();
                    _termYearDisplay = $"{semester}/{year}";
                }
            }
            catch { }
        }

        private void LoadQuestionsFromDatabase()
        {
            _allQuestions = new List<QuestionModel>();
            _hasRealQuestions = false;

            try
            {
                using var connection = new SqliteConnection($"Data Source={_dbPath}");
                connection.Open();
                string query = "SELECT QuestionNo, QuestionText, Choice1, Choice2, Choice3, Choice4, CorrectAnswer, ImagePath, ImageData FROM Questions WHERE SubjectCode = @code ORDER BY QuestionNo, Id";
                using var command = new SqliteCommand(query, connection);
                command.Parameters.AddWithValue("@code", _subject.SubjectCode);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    string imgPath = reader["ImagePath"] != DBNull.Value ? reader["ImagePath"]?.ToString() ?? string.Empty : string.Empty;
                    byte[]? imgBytes = reader["ImageData"] != DBNull.Value ? (byte[])reader["ImageData"] : null;
                    int correctAns = reader["CorrectAnswer"] != DBNull.Value ? Convert.ToInt32(reader["CorrectAnswer"]) : 0;

                    _allQuestions.Add(new QuestionModel
                    {
                        QuestionNo = reader["QuestionNo"] != DBNull.Value ? Convert.ToInt32(reader["QuestionNo"]) : 0,
                        QuestionText = reader["QuestionText"]?.ToString() ?? string.Empty,
                        Choice1 = reader["Choice1"]?.ToString() ?? string.Empty,
                        Choice2 = reader["Choice2"]?.ToString() ?? string.Empty,
                        Choice3 = reader["Choice3"]?.ToString() ?? string.Empty,
                        Choice4 = reader["Choice4"]?.ToString() ?? string.Empty,
                        ImagePath = imgPath,
                        ImageData = imgBytes,
                        CorrectAnswer = correctAns
                    });
                }
            }
            catch { }

            if (_allQuestions.Count > 0)
            {
                _hasRealQuestions = true;
            }
            else
            {
                int sampleCount = Math.Clamp(_subject.TotalQuestions > 0 ? _subject.TotalQuestions : 10, 1, 100);
                for (int i = 1; i <= sampleCount; i++)
                {
                    _allQuestions.Add(new QuestionModel
                    {
                        QuestionNo = i,
                        QuestionText = $"พิจารณาข้อมูลต่อไปนี้ แล้วตอบคำถามข้อที่ {i} (ตัวอย่าง - ยังไม่มีข้อสอบในคลัง)",
                        Choice1 = "คำตอบที่ 1",
                        Choice2 = "คำตอบที่ 2",
                        Choice3 = "คำตอบที่ 3",
                        Choice4 = "คำตอบที่ 4",
                        CorrectAnswer = (i % 4) + 1
                    });
                }
            }
        }

        private bool TryGetValidSetCount(out int setCount)
        {
            if (!int.TryParse(TxtSetCount.Text.Trim(), out setCount) || setCount < 1 || setCount > 6)
            {
                MessageBox.Show("จำนวนชุดข้อสอบต้องเป็นตัวเลขระหว่าง 1 ถึง 6 ชุด (ตามช่องรหัสชุดข้อสอบในกระดาษคำตอบ OMR)", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            return true;
        }

        private void BtnUpdatePreview_Click(object sender, RoutedEventArgs e)
        {
            if (!TryGetValidSetCount(out _)) return;
            GeneratePreview(reshuffle: false, saveToDatabase: false);
        }

        private void BtnGenerate_Click(object sender, RoutedEventArgs e)
        {
            if (!TryGetValidSetCount(out _)) return;

            if (!_hasRealQuestions)
            {
                MessageBox.Show("ยังไม่มีข้อสอบจริงในคลังข้อสอบของวิชานี้!\nกรุณาเพิ่มข้อสอบในเมนู 'จัดการข้อสอบ' ก่อนสุ่มชุดและบันทึกเฉลย", "ไม่พบข้อสอบ", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            int invalidAnswerCount = _allQuestions.Count(q => q.CorrectAnswer < 1 || q.CorrectAnswer > 4);
            if (invalidAnswerCount > 0)
            {
                var confirm = MessageBox.Show(
                    $"พบข้อสอบจำนวน {invalidAnswerCount} ข้อ ที่ยังไม่ได้กำหนดเฉลย (1-4)\nต้องการดำเนินการสุ่มและบันทึกเฉลยต่อหรือไม่?",
                    "คำเตือนเฉลยไม่ครบ", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (confirm != MessageBoxResult.Yes) return;
            }

            ClearOldAnswerKeys();
            GeneratePreview(reshuffle: true, saveToDatabase: true);

            MessageBox.Show("สุ่มชุดข้อสอบและบันทึกเฉลยลงระบบเรียบร้อยแล้ว!\nสามารถนำไปพิมพ์และใช้ตรวจได้ทันที", "สร้างชุดข้อสอบสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnClearSets_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("คุณต้องการล้างชุดข้อสอบที่สุ่มไว้ทั้งหมดใช่หรือไม่?\n\n(ระบบจะกลับไปเริ่มต้นที่ 1 ชุด และลบเฉลยที่บันทึกไว้ออกทั้งหมด)", "ยืนยันการรีเซ็ต", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            {
                ClearOldAnswerKeys();
                _generatedSets.Clear();
                TxtSetCount.Text = "1";
                GeneratePreview(reshuffle: true, saveToDatabase: false);
                MessageBox.Show("ล้างข้อมูลชุดข้อสอบเรียบร้อยแล้ว", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void ClearOldAnswerKeys()
        {
            try
            {
                using var connection = new SqliteConnection($"Data Source={_dbPath}");
                connection.Open();
                SchoolDatabaseService.EnsureSchema(connection);

                string query = "DELETE FROM AnswerKeys WHERE SubjectCode = @code";
                using var command = new SqliteCommand(query, connection);
                command.Parameters.AddWithValue("@code", _subject.SubjectCode);
                command.ExecuteNonQuery();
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
                using var connection = new SqliteConnection($"Data Source={_dbPath}");
                connection.Open();
                string query = @"
                    INSERT INTO AnswerKeys (SubjectCode, TestSet, Answers)
                    VALUES (@code, @set, @answers)
                    ON CONFLICT(SubjectCode, TestSet)
                    DO UPDATE SET Answers = @answers;";

                using var command = new SqliteCommand(query, connection);
                command.Parameters.AddWithValue("@code", subjectCode);
                command.Parameters.AddWithValue("@set", testSetNumber);
                command.Parameters.AddWithValue("@answers", answerString);
                command.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                MessageBox.Show("ไม่สามารถบันทึกเฉลยลงฐานข้อมูลได้: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private FrameworkElement CreateCoverPageElement(int setIndex)
        {
            StackPanel coverPanel = new StackPanel { Width = 714, Margin = new Thickness(40, 40, 40, 80) };

            if (_schoolLogo != null)
            {
                Image logoImg = new Image { Source = _schoolLogo, Width = 110, Height = 110, Margin = new Thickness(0, 0, 0, 10), HorizontalAlignment = HorizontalAlignment.Center };
                coverPanel.Children.Add(logoImg);
            }
            else
            {
                System.Windows.Shapes.Path fallbackLogo = new System.Windows.Shapes.Path
                {
                    Data = (Geometry)FindResource("IconSchool"),
                    Fill = Brushes.DarkBlue,
                    Width = 54,
                    Height = 54,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 10, 0, 14)
                };
                coverPanel.Children.Add(fallbackLogo);
            }

            coverPanel.Children.Add(new TextBlock { Text = _schoolName, FontSize = 24, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 20) });

            Border box1 = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(1), Padding = new Thickness(20), Margin = new Thickness(0, 0, 0, 8) };
            Grid grid1 = new Grid();
            grid1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid1.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid1.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            TextBlock t1 = new TextBlock { Text = "ชื่อ-สกุล ......................................................................", Margin = new Thickness(0, 0, 0, 15), FontSize = 14, FontWeight = FontWeights.Bold };
            Grid.SetRow(t1, 0); Grid.SetColumn(t1, 0); grid1.Children.Add(t1);
            TextBlock t2 = new TextBlock { Text = "เลขที่นั่งสอบ .........................................................", Margin = new Thickness(0, 0, 0, 15), FontSize = 14, FontWeight = FontWeights.Bold };
            Grid.SetRow(t2, 0); Grid.SetColumn(t2, 1); grid1.Children.Add(t2);
            TextBlock t3 = new TextBlock { Text = "สถานที่สอบ ...................................................................", FontSize = 14, FontWeight = FontWeights.Bold };
            Grid.SetRow(t3, 1); Grid.SetColumn(t3, 0); grid1.Children.Add(t3);
            TextBlock t4 = new TextBlock { Text = "ห้องสอบ ................................................................", FontSize = 14, FontWeight = FontWeights.Bold };
            Grid.SetRow(t4, 1); Grid.SetColumn(t4, 1); grid1.Children.Add(t4);

            box1.Child = grid1;
            coverPanel.Children.Add(box1);

            Border box2 = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(1), Padding = new Thickness(20, 25, 20, 25), Margin = new Thickness(0, 0, 0, 8) };
            StackPanel sp2 = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sp2.Children.Add(new TextBlock { Text = $"รหัสวิชา {_subject.SubjectCode}   วิชา {_subject.SubjectName}", FontSize = 18, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) });
            sp2.Children.Add(new TextBlock { Text = $"ระดับชั้น {_subject.ClassLevel}   ภาคเรียนที่ {_termYearDisplay}", FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) });
            sp2.Children.Add(new TextBlock { Text = $"แบบทดสอบมีทั้งหมด {_allQuestions.Count} ข้อ", FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 5) });
            sp2.Children.Add(new TextBlock { Text = "( ให้นักเรียนตรวจสอบความครบถ้วนก่อนเริ่มทำข้อสอบ )", FontSize = 14, Foreground = Brushes.Gray, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 15) });
            sp2.Children.Add(new TextBlock { Text = $"รหัสชุดข้อสอบ: ชุดที่ {setIndex}", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Center });
            box2.Child = sp2;
            coverPanel.Children.Add(box2);

            Border box3 = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(1), Padding = new Thickness(20), Margin = new Thickness(0, 0, 0, 8) };
            StackPanel sp3 = new StackPanel();
            sp3.Children.Add(new TextBlock { Text = "คำชี้แจง", FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) });

            string[] rules =
            {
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

            return coverPanel;
        }

        private FrameworkElement CreateExamHeaderElement(string examType, string examTime, int setIndex, int pageNo, int totalPages)
        {
            StackPanel headerPanel = new StackPanel { Width = 714 };

            Border mainBox = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(1) };
            Grid headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border logoBorder = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(6) };
            if (_schoolLogo != null)
            {
                logoBorder.Child = new Image { Source = _schoolLogo, Width = 64, Height = 64, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            }
            else
            {
                logoBorder.Child = new TextBlock { Text = "LOGO", FontSize = 16, Foreground = Brushes.Gray, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            }
            Grid.SetColumn(logoBorder, 0);
            headerGrid.Children.Add(logoBorder);

            StackPanel infoPanel = new StackPanel { Margin = new Thickness(12, 6, 12, 6) };

            Grid r1 = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            r1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            r1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock typeTxt = new TextBlock { Text = $"{_schoolName} — แบบทดสอบวัดผล{examType}", FontWeight = FontWeights.Bold, FontSize = 13 };
            TextBlock termTxt = new TextBlock { Text = $"ภาคเรียนที่ {_termYearDisplay} | หน้า {pageNo}/{totalPages}", FontSize = 12 };
            Grid.SetColumn(typeTxt, 0); Grid.SetColumn(termTxt, 1);
            r1.Children.Add(typeTxt); r1.Children.Add(termTxt);
            infoPanel.Children.Add(r1);

            Grid r2 = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            r2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            r2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock subjTxt = new TextBlock { Text = $"รายวิชา {_subject.SubjectName} ({_subject.SubjectCode})", FontSize = 12 };
            TextBlock classTxt = new TextBlock { Text = $"ระดับชั้น {_subject.ClassLevel}", FontSize = 12 };
            Grid.SetColumn(subjTxt, 0); Grid.SetColumn(classTxt, 1);
            r2.Children.Add(subjTxt); r2.Children.Add(classTxt);
            infoPanel.Children.Add(r2);

            Grid r3 = new Grid();
            r3.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            r3.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock qtyTxt = new TextBlock { Text = $"จำนวน {_allQuestions.Count} ข้อ | เวลา {examTime} นาที | ผู้ออกข้อสอบ {_teacherName}", FontSize = 12 };
            TextBlock setTxt = new TextBlock { Text = $"ชุดที่ {setIndex}", FontWeight = FontWeights.Bold, Foreground = Brushes.Red, FontSize = 13 };
            Grid.SetColumn(qtyTxt, 0); Grid.SetColumn(setTxt, 1);
            r3.Children.Add(qtyTxt); r3.Children.Add(setTxt);
            infoPanel.Children.Add(r3);

            Grid.SetColumn(infoPanel, 1);
            headerGrid.Children.Add(infoPanel);
            mainBox.Child = headerGrid;
            headerPanel.Children.Add(mainBox);

            if (pageNo == 1)
            {
                Border instBox = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(1, 0, 1, 1), Padding = new Thickness(10, 4, 10, 4) };
                instBox.Child = new TextBlock
                {
                    Text = $"คำชี้แจง: {TxtInstruction.Text.Trim()}",
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap
                };
                headerPanel.Children.Add(instBox);
            }

            return headerPanel;
        }

        private void GeneratePreview(bool reshuffle = true, bool saveToDatabase = true)
        {
            int setCount = 1;
            if (int.TryParse(TxtSetCount.Text.Trim(), out int parsed))
            {
                setCount = Math.Clamp(parsed, 1, 6);
            }

            string examType = "กลางภาค";
            if (RbExamUnit.IsChecked == true) examType = "ท้ายหน่วย";
            else if (RbExamFinal.IsChecked == true) examType = "ปลายภาค";

            string examTime = int.TryParse(TxtExamTime.Text.Trim(), out int mins) && mins > 0 ? mins.ToString() : "60";

            FixedDocument masterFixedDoc = new FixedDocument();
            masterFixedDoc.DocumentPaginator.PageSize = new Size(794, 1123);

            for (int setIndex = 1; setIndex <= setCount; setIndex++)
            {
                List<QuestionModel> currentSetQuestions;
                if (!reshuffle && _generatedSets.TryGetValue(setIndex, out var cachedSet))
                {
                    currentSetQuestions = cachedSet;
                }
                else
                {
                    currentSetQuestions = setIndex == 1
                        ? _allQuestions.ToList()
                        : _allQuestions.OrderBy(_ => _rng.Next()).ToList();
                    _generatedSets[setIndex] = currentSetQuestions;
                }

                if (saveToDatabase && _hasRealQuestions)
                {
                    List<int> correctAnswers = currentSetQuestions.Select(q => q.CorrectAnswer).ToList();
                    SaveAnswerKeyToDatabase(_subject.SubjectCode, setIndex, correctAnswers);
                }

                string barcodeData = $"SET{setIndex}-{_subject.SubjectCode}";

                // 1) หน้าปก (FixedPage แยก 1 หน้า)
                FixedPage coverFixedPage = new FixedPage { Width = 794, Height = 1123, Background = Brushes.White };
                FrameworkElement coverEl = CreateCoverPageElement(setIndex);
                FixedPage.SetLeft(coverEl, 0);
                FixedPage.SetTop(coverEl, 0);
                coverFixedPage.Children.Add(coverEl);

                StackPanel coverBarcode = BarcodeHelper.CreateCode39Visual(barcodeData, barHeight: 24, narrowWidth: 1.0, wideWidth: 2.2, fontSize: 9);
                FixedPage.SetRight(coverBarcode, 40);
                FixedPage.SetBottom(coverBarcode, 25);
                coverFixedPage.Children.Add(coverBarcode);

                PageContent coverPageContent = new PageContent();
                ((System.Windows.Markup.IAddChild)coverPageContent).AddChild(coverFixedPage);
                masterFixedDoc.Pages.Add(coverPageContent);

                // 2) หน้าข้อสอบ (FlowDocument 2 คอลัมน์เรียงตามหน้าจริง ไม่สลับข้อข้ามหน้า)
                FlowDocument questionDoc = new FlowDocument
                {
                    PagePadding = new Thickness(40, 165, 40, 80),
                    PageWidth = 794,
                    PageHeight = 1123,
                    ColumnWidth = 345,
                    ColumnGap = 24,
                    IsColumnWidthFlexible = false,
                    FontFamily = new FontFamily("Tahoma"),
                    FontSize = 13,
                    Background = Brushes.White,
                    TextAlignment = TextAlignment.Left
                };

                for (int i = 0; i < currentSetQuestions.Count; i++)
                {
                    questionDoc.Blocks.Add(CreateQuestionParagraph(currentSetQuestions[i], i + 1));
                }

                IDocumentPaginatorSource idpSource = questionDoc;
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

                    // หัวข้อสอบเต็มความกว้างด้านบนทุกหน้า
                    FrameworkElement headerEl = CreateExamHeaderElement(examType, examTime, setIndex, pageIdx + 1, paginator.PageCount);
                    FixedPage.SetLeft(headerEl, 40);
                    FixedPage.SetTop(headerEl, 25);
                    fixedPage.Children.Add(headerEl);

                    // บาร์โค้ด Code 39 มาตรฐานด้านล่างขวา
                    StackPanel barcodePanel = BarcodeHelper.CreateCode39Visual(barcodeData, barHeight: 24, narrowWidth: 1.0, wideWidth: 2.2, fontSize: 9);
                    FixedPage.SetRight(barcodePanel, 40);
                    FixedPage.SetBottom(barcodePanel, 25);
                    fixedPage.Children.Add(barcodePanel);

                    PageContent fixedPageContent = new PageContent();
                    ((System.Windows.Markup.IAddChild)fixedPageContent).AddChild(fixedPage);
                    masterFixedDoc.Pages.Add(fixedPageContent);
                }
            }

            DocViewer.Document = masterFixedDoc;
        }

        private Paragraph CreateQuestionParagraph(QuestionModel q, int displayNum)
        {
            Paragraph p = new Paragraph
            {
                KeepTogether = true,
                Margin = new Thickness(0, 0, 0, 14),
                LineHeight = 19
            };

            p.Inlines.Add(new Run($"{displayNum}. {q.QuestionText}\n") { FontWeight = FontWeights.Bold });

            BitmapImage? bmp = LoadQuestionBitmap(q);
            if (bmp != null)
            {
                Image img = new Image
                {
                    Source = bmp,
                    MaxHeight = 140,
                    MaxWidth = 280,
                    Stretch = Stretch.Uniform,
                    Margin = new Thickness(0, 4, 0, 4)
                };
                p.Inlines.Add(new InlineUIContainer(img));
                p.Inlines.Add(new LineBreak());
            }

            p.Inlines.Add(new Run($"   ก. {q.Choice1}\n"));
            p.Inlines.Add(new Run($"   ข. {q.Choice2}\n"));
            p.Inlines.Add(new Run($"   ค. {q.Choice3}\n"));
            p.Inlines.Add(new Run($"   ง. {q.Choice4}"));

            return p;
        }

        private static BitmapImage? LoadQuestionBitmap(QuestionModel q)
        {
            try
            {
                if (q.ImageData != null && q.ImageData.Length > 0)
                {
                    using var ms = new MemoryStream(q.ImageData);
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.StreamSource = ms;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }

                if (!string.IsNullOrEmpty(q.ImagePath) && File.Exists(q.ImagePath))
                {
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(q.ImagePath, UriKind.Absolute);
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch { }

            return null;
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