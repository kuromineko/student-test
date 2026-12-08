using System;
using System.Collections.Generic;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Data.Sqlite;
using StudentTest.Services;

namespace StudentTest.Views
{
    public class StudentInfoModel
    {
        public string StudentId { get; set; } = string.Empty;
        public string StudentName { get; set; } = string.Empty;
        public string Level { get; set; } = string.Empty;
        public string Room { get; set; } = string.Empty;
        public string RollNo { get; set; } = string.Empty;
    }

    public class SheetRequest
    {
        public StudentInfoModel? Student { get; set; }
        public int SpareIndex { get; set; }
        public bool IsBlankTemplate { get; set; }
    }

    public partial class AnswerSheetGeneratorWindow : Window
    {
        private readonly string _dbPath;
        private readonly TeacherSubjectModel _subject;
        private readonly string _schoolName;
        private readonly string _teacherName;
        private readonly int _subjectTotalQuestions;
        private int _effectiveTotalQuestions;

        private SolidColorBrush _themeBrush = new SolidColorBrush(Color.FromRgb(32, 56, 100));

        public AnswerSheetGeneratorWindow(string dbPath, TeacherSubjectModel subject, string schoolName = "โรงเรียนทดสอบระบบ", string teacherName = "ไม่ระบุ")
        {
            InitializeComponent();
            _dbPath = dbPath;
            _subject = subject;
            _schoolName = schoolName;
            _teacherName = teacherName;

            if (_subject.TotalQuestions > 100)
            {
                MessageBox.Show($"วิชานี้ระบุจำนวนข้อสอบ {_subject.TotalQuestions} ข้อ แต่กระดาษคำตอบ OMR รองรับสูงสุด 100 ข้อ (4 คอลัมน์)\nระบบจะจำกัดแสดงผลที่ 100 ข้อ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                _subjectTotalQuestions = 100;
            }
            else
            {
                _subjectTotalQuestions = _subject.TotalQuestions > 0 ? _subject.TotalQuestions : 50;
            }
            _effectiveTotalQuestions = _subjectTotalQuestions;

            int autoCols = Math.Max(1, (int)Math.Ceiling(_subjectTotalQuestions / 25.0));
            if (CbiSheetAuto != null)
            {
                CbiSheetAuto.Content = $"ตามจำนวนข้อสอบจริงของวิชา ({_subjectTotalQuestions} ข้อ · {autoCols} คอลัมน์)";
            }
            if (TxtCustomSheetQuestions != null)
            {
                TxtCustomSheetQuestions.Text = _subjectTotalQuestions.ToString();
            }

            TxtSubjectName.Text = $"{_subject.SubjectCode} - {_subject.SubjectName}\n(ข้อสอบจริง {_subjectTotalQuestions} ข้อ)";
            DpExamDate.SelectedDate = DateTime.Now;

            LoadDefaultTermYear();
            GeneratePreview();
        }

        private void LoadDefaultTermYear()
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
                    TxtTermYear.Text = $"{semester}/{year}";
                }
            }
            catch { }
        }

        private void UpdateThemeColor()
        {
            if (CmbThemeColor?.SelectedItem is ComboBoxItem selectedItem && selectedItem.Tag != null)
            {
                try
                {
                    _themeBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(selectedItem.Tag.ToString()!));
                }
                catch { _themeBrush = new SolidColorBrush(Color.FromRgb(32, 56, 100)); }
            }
        }

        private void UpdateSelectedSheetQuestions()
        {
            _effectiveTotalQuestions = _subjectTotalQuestions;
            if (CmbSheetQuestions?.SelectedItem is ComboBoxItem selected && selected.Tag != null)
            {
                string tag = selected.Tag.ToString() ?? "auto";
                if (string.Equals(tag, "custom", StringComparison.OrdinalIgnoreCase))
                {
                    if (TxtCustomSheetQuestions != null && int.TryParse(TxtCustomSheetQuestions.Text.Trim(), out int customQ))
                    {
                        _effectiveTotalQuestions = Math.Clamp(customQ, 1, 100);
                    }
                    else
                    {
                        _effectiveTotalQuestions = _subjectTotalQuestions;
                    }
                }
                else if (!string.Equals(tag, "auto", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(tag, out int presetQ) && presetQ >= 1 && presetQ <= 100)
                {
                    _effectiveTotalQuestions = presetQ;
                }
            }
        }

        private void CmbSheetQuestions_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            bool isCustom = (CmbSheetQuestions?.SelectedItem is ComboBoxItem sel &&
                             string.Equals(sel.Tag?.ToString(), "custom", StringComparison.OrdinalIgnoreCase));
            if (PnlCustomSheetQuestions != null)
            {
                PnlCustomSheetQuestions.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
            }
            if (isCustom && TxtCustomSheetQuestions != null)
            {
                UpdateCustomSheetHint();
            }
            if (IsLoaded) GeneratePreview();
        }

        private void UpdateCustomSheetHint()
        {
            if (TxtCustomSheetQuestions == null || TxtCustomSheetHint == null) return;
            int val = int.TryParse(TxtCustomSheetQuestions.Text.Trim(), out int n) ? Math.Clamp(n, 1, 100) : _subjectTotalQuestions;
            int cols = Math.Max(1, (int)Math.Ceiling(val / 25.0));
            TxtCustomSheetHint.Text = $"ข้อ ({cols} คอลัมน์ · สูงสุด 100)";
        }

        private void TxtCustomSheetQuestions_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateCustomSheetHint();
        }

        private void TxtCustomSheetQuestions_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter && IsLoaded)
            {
                if (int.TryParse(TxtCustomSheetQuestions.Text.Trim(), out int n))
                {
                    TxtCustomSheetQuestions.Text = Math.Clamp(n, 1, 100).ToString();
                }
                GeneratePreview();
            }
        }

        private void CmbThemeColor_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded) GeneratePreview();
        }

        private void BtnGenerate_Click(object sender, RoutedEventArgs e)
        {
            GeneratePreview();
        }

        private void BtnGenerateBlank_Click(object sender, RoutedEventArgs e)
        {
            UpdateThemeColor();
            UpdateSelectedSheetQuestions();

            FixedDocument document = new FixedDocument();
            SheetRequest req = new SheetRequest { IsBlankTemplate = true };

            if (RbSizeA4.IsChecked == true)
            {
                document.DocumentPaginator.PageSize = new Size(794, 1123);
                document.Pages.Add(CreateSinglePage(req));
            }
            else
            {
                document.DocumentPaginator.PageSize = new Size(1123, 794);
                document.Pages.Add(CreateDoublePage(req, req));
            }

            DocViewer.Document = document;
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            if (DocViewer.Document != null)
            {
                PrintDialog printDialog = new PrintDialog();
                try
                {
                    printDialog.PrintTicket.PageOrientation = (RbSizeA4.IsChecked == true)
                        ? PageOrientation.Portrait
                        : PageOrientation.Landscape;
                }
                catch { }

                if (printDialog.ShowDialog() == true)
                {
                    printDialog.PrintDocument(DocViewer.Document.DocumentPaginator, $"กระดาษคำตอบ_{_subject.SubjectCode}");
                }
            }
        }

        private void GeneratePreview()
        {
            UpdateThemeColor();
            UpdateSelectedSheetQuestions();

            FixedDocument document = new FixedDocument();
            bool isA4 = (RbSizeA4?.IsChecked == true);

            if (isA4)
                document.DocumentPaginator.PageSize = new Size(794, 1123);
            else
                document.DocumentPaginator.PageSize = new Size(1123, 794);

            List<StudentInfoModel> students = new List<StudentInfoModel>();

            try
            {
                using var connection = new SqliteConnection($"Data Source={_dbPath}");
                connection.Open();
                string query = "SELECT StudentId, StudentName, Level, COALESCE(Room, '') AS Room FROM Students WHERE Level = @level ORDER BY Room, StudentId";
                using var command = new SqliteCommand(query, connection);
                command.Parameters.AddWithValue("@level", _subject.ClassLevel);
                using var reader = command.ExecuteReader();

                var roomRollCounter = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                while (reader.Read())
                {
                    string room = reader["Room"]?.ToString() ?? string.Empty;
                    int nextRoll = roomRollCounter.TryGetValue(room, out int cur) ? cur + 1 : 1;
                    roomRollCounter[room] = nextRoll;

                    students.Add(new StudentInfoModel
                    {
                        StudentId = reader["StudentId"]?.ToString() ?? string.Empty,
                        StudentName = reader["StudentName"]?.ToString() ?? "ไม่ระบุชื่อ",
                        Level = reader["Level"]?.ToString() ?? string.Empty,
                        Room = room,
                        RollNo = nextRoll.ToString()
                    });
                }
            }
            catch { }

            List<SheetRequest> allRequests = new List<SheetRequest>();

            if (students.Count == 0)
            {
                allRequests.Add(new SheetRequest { IsBlankTemplate = false, SpareIndex = 0 });
            }
            else
            {
                foreach (var student in students)
                {
                    allRequests.Add(new SheetRequest { Student = student, IsBlankTemplate = false, SpareIndex = 0 });
                }
            }

            int spareCount = 0;
            if (int.TryParse(TxtSpareCount?.Text.Trim(), out int parsedSpare))
            {
                spareCount = Math.Max(0, parsedSpare);
            }

            for (int i = 1; i <= spareCount; i++)
            {
                allRequests.Add(new SheetRequest { IsBlankTemplate = false, SpareIndex = i });
            }

            if (isA4)
            {
                for (int i = 0; i < allRequests.Count; i++)
                {
                    document.Pages.Add(CreateSinglePage(allRequests[i]));
                }
            }
            else
            {
                for (int i = 0; i < allRequests.Count; i += 2)
                {
                    SheetRequest req1 = allRequests[i];
                    SheetRequest? req2 = (i + 1 < allRequests.Count) ? allRequests[i + 1] : null;
                    document.Pages.Add(CreateDoublePage(req1, req2));
                }
            }

            DocViewer.Document = document;
        }

        private PageContent CreateSinglePage(SheetRequest req)
        {
            FixedPage page = new FixedPage { Width = 794, Height = 1123, Background = Brushes.White };
            UIElement sheet = CreateSingleSheetUI(req.Student, req.SpareIndex, req.IsBlankTemplate);
            page.Children.Add(sheet);

            PageContent pageContent = new PageContent();
            ((System.Windows.Markup.IAddChild)pageContent).AddChild(page);
            return pageContent;
        }

        private PageContent CreateDoublePage(SheetRequest? req1, SheetRequest? req2)
        {
            FixedPage page = new FixedPage { Width = 1123, Height = 794, Background = Brushes.White };

            Grid mainGrid = new Grid { Width = 1123, Height = 794 };
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Line cutLine = new Line
            {
                X1 = 0,
                Y1 = 20,
                X2 = 0,
                Y2 = 774,
                Stroke = Brushes.LightGray,
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 5, 5 },
                HorizontalAlignment = HorizontalAlignment.Right
            };
            Grid.SetColumn(cutLine, 0);
            mainGrid.Children.Add(cutLine);

            if (req1 != null)
            {
                UIElement sheet1 = CreateSingleSheetUI(req1.Student, req1.SpareIndex, req1.IsBlankTemplate);
                Viewbox vb1 = new Viewbox { Stretch = Stretch.Uniform, Margin = new Thickness(15), Child = sheet1 };
                Grid.SetColumn(vb1, 0);
                mainGrid.Children.Add(vb1);
            }

            if (req2 != null)
            {
                UIElement sheet2 = CreateSingleSheetUI(req2.Student, req2.SpareIndex, req2.IsBlankTemplate);
                Viewbox vb2 = new Viewbox { Stretch = Stretch.Uniform, Margin = new Thickness(15), Child = sheet2 };
                Grid.SetColumn(vb2, 1);
                mainGrid.Children.Add(vb2);
            }

            page.Children.Add(mainGrid);
            PageContent pageContent = new PageContent();
            ((System.Windows.Markup.IAddChild)pageContent).AddChild(page);
            return pageContent;
        }

        private UIElement CreateSingleSheetUI(StudentInfoModel? student, int spareIndex, bool isBlankTemplate)
        {
            Grid pageGrid = new Grid { Width = 794, Height = 1123, Background = Brushes.White };
            pageGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(45) });
            pageGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            DrawTimingMarks(pageGrid);

            DockPanel mainContent = new DockPanel { Margin = new Thickness(10, 20, 35, 20), LastChildFill = false };

            string barcodeData;
            if (isBlankTemplate) barcodeData = $"TEMPLATE-{_subject.SubjectCode}";
            else if (spareIndex > 0) barcodeData = $"SPARE{spareIndex:D2}-{_subject.SubjectCode}";
            else barcodeData = $"{(student != null ? student.StudentId : "00000")}-{_subject.SubjectCode}";

            StackPanel footerSection = CreateFooterSection(barcodeData, spareIndex, isBlankTemplate);
            DockPanel.SetDock(footerSection, Dock.Bottom);
            mainContent.Children.Add(footerSection);

            StackPanel topContent = new StackPanel();
            topContent.Children.Add(CreateHeaderSection(student, spareIndex, isBlankTemplate));
            topContent.Children.Add(CreateWarningSection());
            topContent.Children.Add(new Rectangle { Height = 18 });
            topContent.Children.Add(CreateInstructionSection());
            topContent.Children.Add(new Rectangle { Height = 17 });
            topContent.Children.Add(CreateQuestionSection());

            DockPanel.SetDock(topContent, Dock.Top);
            mainContent.Children.Add(topContent);

            Grid.SetColumn(mainContent, 1);
            pageGrid.Children.Add(mainContent);

            return pageGrid;
        }

        private void DrawTimingMarks(Grid parentGrid)
        {
            StackPanel marksPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, 21, 0, 0) };
            for (int i = 0; i < 55; i++)
            {
                marksPanel.Children.Add(new Rectangle { Width = 20, Height = 6, Fill = Brushes.Black, Margin = new Thickness(0, 7, 0, 7) });
            }
            Grid.SetColumn(marksPanel, 0);
            parentGrid.Children.Add(marksPanel);
        }

        private Border CreateHeaderSection(StudentInfoModel? student, int spareIndex, bool isBlankTemplate)
        {
            Border outerBorder = new Border { BorderBrush = _themeBrush, BorderThickness = new Thickness(1), Height = 242 };
            Grid headerGrid = new Grid();

            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4.6, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.3, GridUnitType.Star) });

            headerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(40) });
            headerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(200) });

            Border schoolBorder = new Border { BorderBrush = _themeBrush, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(10, 0, 10, 0) };
            schoolBorder.Child = new TextBlock { Text = _schoolName, FontSize = 20, FontWeight = FontWeights.Bold, Foreground = _themeBrush, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(schoolBorder, 0); Grid.SetColumn(schoolBorder, 0); Grid.SetColumnSpan(schoolBorder, 2);
            headerGrid.Children.Add(schoolBorder);

            Grid leftColGrid = new Grid();
            leftColGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            leftColGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            leftColGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border b0 = new Border { BorderBrush = _themeBrush, BorderThickness = new Thickness(0, 0, 1, 1), Padding = new Thickness(5) };
            b0.Child = new TextBlock { Text = "กรรมการคุมสอบระบาย", FontSize = 11, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center, Foreground = _themeBrush };
            Grid.SetRow(b0, 0); leftColGrid.Children.Add(b0);

            Border b1 = new Border { BorderBrush = _themeBrush, BorderThickness = new Thickness(0, 0, 1, 1) };
            StackPanel p1 = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            p1.Children.Add(new TextBlock { Text = "กรณีขาดสอบ", FontSize = 11, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center, Foreground = _themeBrush, Margin = new Thickness(0, 0, 0, 5) });
            p1.Children.Add(CreateBubble("ข", false));
            b1.Child = p1; Grid.SetRow(b1, 1); leftColGrid.Children.Add(b1);

            Border b1_2 = new Border { BorderBrush = _themeBrush, BorderThickness = new Thickness(0, 0, 1, 0) };
            StackPanel p1_2 = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            p1_2.Children.Add(new TextBlock { Text = "กรณียกเลิกกระดาษแผ่นนี้", FontSize = 11, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center, Foreground = _themeBrush, Margin = new Thickness(0, 0, 0, 5) });
            p1_2.Children.Add(CreateBubble("ย", false));
            b1_2.Child = p1_2; Grid.SetRow(b1_2, 2); leftColGrid.Children.Add(b1_2);

            Grid.SetRow(leftColGrid, 1); Grid.SetColumn(leftColGrid, 0); headerGrid.Children.Add(leftColGrid);

            Grid middleGrid = new Grid { Margin = new Thickness(15, 8, 15, 8) };
            middleGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            middleGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel infoPanel = new StackPanel();
            infoPanel.Children.Add(new TextBlock { Text = $"วิชา: {_subject.SubjectName} ({_subject.SubjectCode})", FontSize = 14.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) });
            string termYear = string.IsNullOrWhiteSpace(TxtTermYear.Text) ? "-" : TxtTermYear.Text.Trim();
            infoPanel.Children.Add(new TextBlock { Text = $"ภาคเรียน: {termYear}   วันที่สอบ: {DpExamDate.SelectedDate?.ToString("dd/MM/yyyy")}   เวลา: {TxtTimeLimit.Text} นาที", FontSize = 12, Margin = new Thickness(0, 0, 0, 12) });

            string studentIdToShade = string.Empty;

            if (isBlankTemplate)
            {
                infoPanel.Children.Add(new TextBlock { Text = "ชื่อ-สกุล  ..................................................................................", FontSize = 14.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) });
                infoPanel.Children.Add(new TextBlock { Text = "ชั้น  ..............................      เลขที่  ..............................", FontSize = 14.5, FontWeight = FontWeights.Bold });
            }
            else
            {
                string classDisplay = student != null
                    ? (string.IsNullOrWhiteSpace(student.Room) ? student.Level : $"{student.Level}/{student.Room}")
                    : "....................";
                infoPanel.Children.Add(new TextBlock { Text = $"ชื่อ-สกุล  {(student != null ? student.StudentName : ".....................................................................")}", FontSize = 14.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) });
                infoPanel.Children.Add(new TextBlock { Text = $"ชั้น  {classDisplay}      เลขที่  {(student != null ? student.RollNo : "....................")}", FontSize = 14.5, FontWeight = FontWeights.Bold });
                if (spareIndex == 0 && student != null) studentIdToShade = student.StudentId;
            }

            Grid.SetRow(infoPanel, 0); middleGrid.Children.Add(infoPanel);

            Grid sigGrid = new Grid { Margin = new Thickness(0, 8, 0, 0), VerticalAlignment = VerticalAlignment.Bottom };
            sigGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sigGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border sigBorder1 = new Border { BorderBrush = _themeBrush, BorderThickness = new Thickness(1), Padding = new Thickness(10, 14, 10, 8), Margin = new Thickness(0, 0, 5, 0) };
            StackPanel sig1 = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sig1.Children.Add(new TextBlock { Text = "(ลงชื่อ)...........................................", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center });
            sig1.Children.Add(new TextBlock { Text = "ลายมือชื่อผู้เข้าสอบ", FontSize = 10, Foreground = Brushes.Gray, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
            sigBorder1.Child = sig1; Grid.SetColumn(sigBorder1, 0); sigGrid.Children.Add(sigBorder1);

            Border sigBorder2 = new Border { BorderBrush = _themeBrush, BorderThickness = new Thickness(1), Padding = new Thickness(10, 14, 10, 8), Margin = new Thickness(5, 0, 0, 0) };
            StackPanel sig2 = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sig2.Children.Add(new TextBlock { Text = "(ลงชื่อ)...........................................", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center });
            sig2.Children.Add(new TextBlock { Text = "ลายมือชื่อกรรมการคุมสอบ", FontSize = 10, Foreground = Brushes.Gray, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
            sigBorder2.Child = sig2; Grid.SetColumn(sigBorder2, 1); sigGrid.Children.Add(sigBorder2);

            Grid.SetRow(sigGrid, 1); middleGrid.Children.Add(sigGrid);
            Grid.SetRow(middleGrid, 1); Grid.SetColumn(middleGrid, 1); headerGrid.Children.Add(middleGrid);

            headerGrid.Children.Add(CreateIdGridWithBoxes(5, studentIdToShade));

            outerBorder.Child = headerGrid;
            return outerBorder;
        }

        private Border CreateIdGridWithBoxes(int digits, string studentId)
        {
            Border mainGridBorder = new Border { BorderBrush = _themeBrush, BorderThickness = new Thickness(1, 0, 0, 0) };

            Grid idGrid = new Grid();
            for (int i = 0; i < 12; i++) idGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(20) });
            for (int i = 0; i < digits; i++) idGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border titleBorder = new Border { Background = _themeBrush };
            titleBorder.Child = new TextBlock { Text = "รหัสประจำตัวนักเรียน", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(titleBorder, 0); Grid.SetColumnSpan(titleBorder, digits);
            idGrid.Children.Add(titleBorder);

            string safeId = (studentId ?? string.Empty).PadLeft(digits, '0');
            if (safeId.Length > digits) safeId = safeId.Substring(safeId.Length - digits);

            for (int c = 0; c < digits; c++)
            {
                char currentDigitChar = !string.IsNullOrWhiteSpace(studentId) ? safeId[c] : ' ';
                string currentDigit = currentDigitChar.ToString().Trim();

                Border writeBox = new Border { BorderBrush = _themeBrush, BorderThickness = new Thickness(0, 1, (c == digits - 1 ? 0 : 1), 1), Background = new SolidColorBrush(Color.FromRgb(240, 245, 250)) };
                writeBox.Child = new TextBlock { Text = currentDigit, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.Bold, Foreground = _themeBrush, FontSize = 12 };
                Grid.SetRow(writeBox, 1); Grid.SetColumn(writeBox, c);
                idGrid.Children.Add(writeBox);

                for (int r = 0; r <= 9; r++)
                {
                    bool isShaded = !string.IsNullOrWhiteSpace(studentId) && currentDigit == r.ToString();
                    Grid bubble = CreateBubble(r.ToString(), isShaded);

                    Border cellBorder = new Border { BorderBrush = _themeBrush, BorderThickness = new Thickness(0, 0, (c == digits - 1 ? 0 : 1), 0), Child = bubble };
                    Grid.SetRow(cellBorder, r + 2);
                    Grid.SetColumn(cellBorder, c);
                    idGrid.Children.Add(cellBorder);
                }
            }

            Grid.SetRow(mainGridBorder, 0);
            Grid.SetRowSpan(mainGridBorder, 2);
            Grid.SetColumn(mainGridBorder, 2);
            mainGridBorder.Child = idGrid;

            return mainGridBorder;
        }

        private Grid CreateWarningSection()
        {
            Grid g = new Grid { Height = 40 };
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(38) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2) });

            Grid warningGrid = new Grid { Margin = new Thickness(5, 0, 5, 2) };
            warningGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            warningGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock txtWarningLeft = new TextBlock { Text = $"กระดาษคำตอบแผ่นนี้มี 1 หน้า\nเป็นกระดาษคำตอบวิชา{_subject.SubjectName}", Foreground = _themeBrush, FontWeight = FontWeights.Bold, FontSize = 12, VerticalAlignment = VerticalAlignment.Bottom };
            Grid.SetColumn(txtWarningLeft, 0); warningGrid.Children.Add(txtWarningLeft);

            TextBlock txtWarningRight = new TextBlock { Text = "ห้ามขีดเขียนบนบาร์โค้ดและแถบดำ", Foreground = _themeBrush, FontWeight = FontWeights.Bold, FontSize = 12, TextDecorations = TextDecorations.Underline, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
            Grid.SetColumn(txtWarningRight, 1); warningGrid.Children.Add(txtWarningRight);

            Grid.SetRow(warningGrid, 0); g.Children.Add(warningGrid);

            Rectangle line = new Rectangle { Height = 2, Fill = Brushes.Black, VerticalAlignment = VerticalAlignment.Bottom };
            Grid.SetRow(line, 1); g.Children.Add(line);

            return g;
        }

        private Border CreateInstructionSection()
        {
            Border border = new Border { BorderBrush = _themeBrush, BorderThickness = new Thickness(1), Height = 142 };
            Grid mainGrid = new Grid();
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(120) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(20) });

            Grid topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6.5, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3.5, GridUnitType.Star) });

            StackPanel textPanel = new StackPanel { Margin = new Thickness(0, 5, 0, 0) };
            textPanel.Children.Add(new TextBlock { Text = "คำแนะนำ", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = _themeBrush, HorizontalAlignment = HorizontalAlignment.Center, TextDecorations = TextDecorations.Underline, Margin = new Thickness(0, 0, 0, 2) });
            textPanel.Children.Add(CreateBulletText("ผู้เข้าสอบและกรรมการคุมสอบ ลงลายมือชื่อด้วยปากกา"));
            textPanel.Children.Add(CreateBulletText("ใช้ดินสอดำ 2B เท่านั้น ระบายวงกลมทุกวงที่ต้องการให้ดำเต็มวง"));
            textPanel.Children.Add(CreateBulletText("ถ้าต้องการแก้ไข ให้ใช้ยางลบลบให้สะอาดก่อน จึงระบายวงใหม่"));
            textPanel.Children.Add(CreateBulletText("ห้ามขีดเขียนสิ่งอื่นใดนอกเหนือจากที่ระบุไว้"));
            textPanel.Children.Add(CreateBulletText("แบบทดสอบมีหลายชุด ให้ใช้ดินสอดำ 2B ระบายรหัสชุดข้อสอบให้ตรงกับที่ได้รับ"));
            Grid.SetColumn(textPanel, 0); topGrid.Children.Add(textPanel);

            StackPanel exPanel = new StackPanel { Margin = new Thickness(0, 5, 0, 0) };
            exPanel.Children.Add(new TextBlock { Text = "ตัวอย่าง", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = _themeBrush, HorizontalAlignment = HorizontalAlignment.Center, TextDecorations = TextDecorations.Underline, Margin = new Thickness(0, 0, 0, 2) });
            exPanel.Children.Add(CreateExampleRow(1));
            exPanel.Children.Add(CreateExampleRow(2));
            exPanel.Children.Add(CreateExampleRow(3));
            exPanel.Children.Add(CreateExampleRow(4));
            Grid.SetColumn(exPanel, 1); topGrid.Children.Add(exPanel);

            Border topBorder = new Border { BorderBrush = _themeBrush, BorderThickness = new Thickness(0, 0, 0, 1), Child = topGrid };
            Grid.SetRow(topBorder, 0); mainGrid.Children.Add(topBorder);

            StackPanel testSetSp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            testSetSp.Children.Add(new TextBlock { Text = "รหัสชุดข้อสอบ :", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = _themeBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 15, 0) });
            for (int i = 1; i <= 6; i++)
            {
                StackPanel setSp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 10, 0) };
                setSp.Children.Add(new TextBlock { Text = $"ชุดที่ {i}", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = _themeBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 3, 0) });
                setSp.Children.Add(CreateBubble(i.ToString(), false));
                testSetSp.Children.Add(setSp);
            }
            Grid.SetRow(testSetSp, 1); mainGrid.Children.Add(testSetSp);

            border.Child = mainGrid;
            return border;
        }

        private StackPanel CreateBulletText(string text)
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 0, 0, 4) };
            Ellipse bullet = new Ellipse { Width = 5, Height = 5, Fill = _themeBrush, Margin = new Thickness(0, 5, 5, 0), VerticalAlignment = VerticalAlignment.Top };
            TextBlock tb = new TextBlock { Text = text, FontSize = 11, Foreground = _themeBrush, TextWrapping = TextWrapping.Wrap, Width = 370 };
            sp.Children.Add(bullet); sp.Children.Add(tb);
            return sp;
        }

        private StackPanel CreateExampleRow(int type)
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3) };
            sp.Children.Add(CreateExampleBubble("1", type == 3 ? "cross" : "empty"));
            sp.Children.Add(CreateExampleBubble("2", "empty"));
            sp.Children.Add(CreateExampleBubble("3", type == 1 ? "full" : (type == 2 ? "half" : (type == 3 ? "full" : (type == 4 ? "check" : "empty")))));
            sp.Children.Add(CreateExampleBubble("4", "empty"));
            sp.Children.Add(new TextBlock { Text = "  ←  ", FontSize = 11, Foreground = _themeBrush, VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = type == 1 ? "ถูกวิธี" : "ผิดวิธี", FontSize = 11, Foreground = _themeBrush, VerticalAlignment = VerticalAlignment.Center });
            return sp;
        }

        private Grid CreateExampleBubble(string text, string style)
        {
            Grid g = new Grid { Width = 22, Height = 20 };
            bool hasDarkBg = (style == "full" || style == "half" || style == "cross");
            g.Children.Add(new Ellipse { Width = 16, Height = 16, Stroke = _themeBrush, StrokeThickness = 1, Fill = hasDarkBg ? _themeBrush : Brushes.Transparent });
            g.Children.Add(new TextBlock { Text = text, FontSize = 10, Foreground = hasDarkBg ? Brushes.White : _themeBrush, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });

            if (style == "half")
            {
                g.Children.Add(new Rectangle { Width = 8, Height = 16, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right });
                g.Children.Add(new Ellipse { Width = 16, Height = 16, Stroke = _themeBrush, StrokeThickness = 1, Fill = Brushes.Transparent });
                g.Children.Add(new TextBlock { Text = text, FontSize = 10, Foreground = _themeBrush, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            }
            else if (style == "cross") g.Children.Add(new Path { Stroke = _themeBrush, StrokeThickness = 1.5, Data = Geometry.Parse("M 5 5 L 17 17 M 17 5 L 5 17") });
            else if (style == "check") g.Children.Add(new Path { Stroke = _themeBrush, StrokeThickness = 1.5, Data = Geometry.Parse("M 6 11 L 9.5 14.5 L 16 6") });
            return g;
        }

        private Border CreateQuestionSection()
        {
            Border border = new Border { BorderBrush = _themeBrush, BorderThickness = new Thickness(2), Padding = new Thickness(10, 0, 10, 0) };
            StackPanel sp = new StackPanel();

            sp.Children.Add(new TextBlock
            {
                Text = "ส่วนที่ 1: แบบปรนัย (ระบาย 1 คำตอบ ที่ถูกต้องที่สุด)",
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Height = 20,
                VerticalAlignment = VerticalAlignment.Center,
                Padding = new Thickness(0, 2, 0, 0)
            });

            int itemsPerCol = 25;
            int totalCols = Math.Max(1, (int)Math.Ceiling((double)_effectiveTotalQuestions / itemsPerCol));

            Grid qGrid = new Grid { MinHeight = itemsPerCol * 20 };
            for (int i = 0; i < totalCols; i++) qGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            int currentQ = 1;
            for (int c = 0; c < totalCols; c++)
            {
                StackPanel colPanel = new StackPanel { Margin = new Thickness(5, 0, 5, 0) };
                for (int i = 0; i < itemsPerCol && currentQ <= _effectiveTotalQuestions; i++)
                {
                    colPanel.Children.Add(CreateQuestionRow(currentQ));
                    currentQ++;
                }
                Grid.SetColumn(colPanel, c);
                qGrid.Children.Add(colPanel);
            }
            sp.Children.Add(qGrid);
            border.Child = sp;
            return border;
        }

        private StackPanel CreateQuestionRow(int qNum)
        {
            StackPanel panel = new StackPanel { Orientation = Orientation.Horizontal, Height = 20, VerticalAlignment = VerticalAlignment.Center };
            panel.Children.Add(new TextBlock { Text = $"{qNum}.", Width = 26, FontSize = 12, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right, Margin = new Thickness(0, 0, 5, 0) });

            string[] choices = { "1", "2", "3", "4" };
            foreach (var choice in choices) panel.Children.Add(CreateBubble(choice, false));
            return panel;
        }

        private Grid CreateBubble(string text, bool isShaded)
        {
            Grid g = new Grid { Width = 28, Height = 20 };

            g.Children.Add(new Ellipse
            {
                Width = 16,
                Height = 16,
                Stroke = isShaded ? Brushes.Black : _themeBrush,
                StrokeThickness = 1,
                Fill = isShaded ? Brushes.Black : Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });

            g.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = 10,
                Foreground = isShaded ? Brushes.White : _themeBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });

            return g;
        }

        private StackPanel CreateFooterSection(string barcodeData, int spareIndex, bool isBlankTemplate)
        {
            StackPanel wrapper = new StackPanel { Margin = new Thickness(0, 15, 0, 0) };

            if (isBlankTemplate)
            {
                wrapper.Children.Add(new TextBlock { Text = "*** (กระดาษคำตอบ Template เปล่า) ***", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Brushes.Gray, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) });
            }
            else if (spareIndex > 0)
            {
                wrapper.Children.Add(new TextBlock { Text = $"*** (กระดาษคำตอบสำรอง แผ่นที่ {spareIndex:D2}) ***", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) });
            }

            Grid mainGrid = new Grid();
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Border blueBox = new Border { Background = _themeBrush, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 10, 5), VerticalAlignment = VerticalAlignment.Center };
            blueBox.Child = new TextBlock { Text = "เครื่องจะตรวจข้อมูลตามที่ท่านระบาย", Foreground = Brushes.White, FontSize = 11, FontWeight = FontWeights.Bold };
            Grid.SetRow(blueBox, 0); Grid.SetColumn(blueBox, 0); mainGrid.Children.Add(blueBox);

            StackPanel circles = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 5) };
            for (int i = 0; i < 16; i++) circles.Children.Add(new Ellipse { Width = 11, Height = 11, Stroke = _themeBrush, StrokeThickness = 1, Margin = new Thickness(2, 0, 2, 0) });
            Grid.SetRow(circles, 0); Grid.SetColumn(circles, 1); mainGrid.Children.Add(circles);

            StackPanel barcodePanel = BarcodeHelper.CreateCode39Visual(barcodeData, barHeight: 26, narrowWidth: 0.9, wideWidth: 2.0, fontSize: 8.5);
            Grid.SetRow(barcodePanel, 0); Grid.SetRowSpan(barcodePanel, 2); Grid.SetColumn(barcodePanel, 2);
            mainGrid.Children.Add(barcodePanel);

            Grid textGrid = new Grid { Margin = new Thickness(0, 2, 10, 0) };
            textGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            textGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            TextBlock leftText = new TextBlock { Text = $"โรงเรียน: {_schoolName}", FontSize = 11, Foreground = Brushes.Gray, FontWeight = FontWeights.Bold };
            Grid.SetColumn(leftText, 0); textGrid.Children.Add(leftText);
            TextBlock rightText = new TextBlock { Text = $"วิชา: {_subject.SubjectName} | ครูผู้สอน: {_teacherName}", FontSize = 11, Foreground = Brushes.Gray, HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetColumn(rightText, 1); textGrid.Children.Add(rightText);
            Grid.SetRow(textGrid, 1); Grid.SetColumn(textGrid, 0); Grid.SetColumnSpan(textGrid, 2); mainGrid.Children.Add(textGrid);

            wrapper.Children.Add(mainGrid);
            return wrapper;
        }
    }
}