using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using StudentTest.Services;

namespace StudentTest.Views
{
    public class QuestionItem
    {
        public int Id { get; set; }
        public int QuestionNo { get; set; }
        public string QuestionText { get; set; } = string.Empty;
        public string Choice1 { get; set; } = string.Empty;
        public string Choice2 { get; set; } = string.Empty;
        public string Choice3 { get; set; } = string.Empty;
        public string Choice4 { get; set; } = string.Empty;
        public int CorrectAnswer { get; set; }
        public string ImagePath { get; set; } = string.Empty;
        public byte[]? ImageData { get; set; }
    }

    public partial class QuestionManagerWindow : Window
    {
        private readonly string _dbPath;
        private readonly TeacherSubjectModel _subject;
        private List<QuestionItem> _questions = new();
        private int _editingId = 0;
        private byte[]? _currentImageBytes;

        public QuestionManagerWindow(string dbPath, TeacherSubjectModel subject)
        {
            InitializeComponent();
            _dbPath = dbPath;
            _subject = subject;

            TxtSubjectInfo.Text = $"ข้อสอบวิชา: {_subject.SubjectName} ({_subject.SubjectCode})";

            CreateTableIfNotExists();
            LoadQuestions();
        }

        private void CreateTableIfNotExists()
        {
            SchoolDatabaseService.EnsureSchema(_dbPath);
        }

        private void LoadQuestions()
        {
            _questions = new List<QuestionItem>();
            try
            {
                using var connection = new SqliteConnection($"Data Source={_dbPath}");
                connection.Open();
                string query = "SELECT Id, QuestionNo, QuestionText, Choice1, Choice2, Choice3, Choice4, CorrectAnswer, ImagePath, ImageData FROM Questions WHERE SubjectCode = @code ORDER BY QuestionNo, Id";
                using var command = new SqliteCommand(query, connection);
                command.Parameters.AddWithValue("@code", _subject.SubjectCode);
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    byte[]? imgBytes = reader["ImageData"] != DBNull.Value ? (byte[])reader["ImageData"] : null;
                    string imgPath = reader["ImagePath"] != DBNull.Value ? reader["ImagePath"]?.ToString() ?? string.Empty : string.Empty;

                    _questions.Add(new QuestionItem
                    {
                        Id = Convert.ToInt32(reader["Id"]),
                        QuestionNo = reader["QuestionNo"] != DBNull.Value ? Convert.ToInt32(reader["QuestionNo"]) : 0,
                        QuestionText = reader["QuestionText"]?.ToString() ?? string.Empty,
                        Choice1 = reader["Choice1"]?.ToString() ?? string.Empty,
                        Choice2 = reader["Choice2"]?.ToString() ?? string.Empty,
                        Choice3 = reader["Choice3"]?.ToString() ?? string.Empty,
                        Choice4 = reader["Choice4"]?.ToString() ?? string.Empty,
                        CorrectAnswer = reader["CorrectAnswer"] != DBNull.Value ? Convert.ToInt32(reader["CorrectAnswer"]) : 0,
                        ImagePath = imgPath,
                        ImageData = imgBytes
                    });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("ไม่สามารถโหลดรายการข้อสอบได้: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }

            DgQuestions.ItemsSource = _questions;
            ClearForm();
        }

        private void DgQuestions_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (DgQuestions.SelectedItem is QuestionItem selected)
            {
                _editingId = selected.Id;
                TxtQuestionNo.Text = selected.QuestionNo.ToString();
                TxtQuestionText.Text = selected.QuestionText;
                TxtChoice1.Text = selected.Choice1;
                TxtChoice2.Text = selected.Choice2;
                TxtChoice3.Text = selected.Choice3;
                TxtChoice4.Text = selected.Choice4;
                TxtCorrectAnswer.Text = selected.CorrectAnswer > 0 ? selected.CorrectAnswer.ToString() : string.Empty;

                _currentImageBytes = selected.ImageData;
                TxtImagePath.Text = selected.ImagePath;
                ShowImagePreview(selected.ImageData, selected.ImagePath);
            }
        }

        private void BtnBrowseImage_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp"
            };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    _currentImageBytes = File.ReadAllBytes(dlg.FileName);
                    TxtImagePath.Text = Path.GetFileName(dlg.FileName);
                    ShowImagePreview(_currentImageBytes, dlg.FileName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("ไม่สามารถอ่านไฟล์รูปภาพได้: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnClearImage_Click(object sender, RoutedEventArgs e)
        {
            _currentImageBytes = null;
            TxtImagePath.Text = string.Empty;
            ImgPreview.Source = null;
        }

        private void ShowImagePreview(byte[]? imageBytes, string? fallbackPath)
        {
            try
            {
                if (imageBytes != null && imageBytes.Length > 0)
                {
                    using var ms = new MemoryStream(imageBytes);
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.StreamSource = ms;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    ImgPreview.Source = bmp;
                    return;
                }

                if (!string.IsNullOrEmpty(fallbackPath) && File.Exists(fallbackPath))
                {
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(fallbackPath, UriKind.Absolute);
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    ImgPreview.Source = bmp;
                    return;
                }
            }
            catch { }

            ImgPreview.Source = null;
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(TxtQuestionNo.Text.Trim(), out int questionNo) || questionNo <= 0)
            {
                MessageBox.Show("กรุณากรอก 'ข้อที่' เป็นตัวเลขที่มากกว่า 0", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(TxtQuestionText.Text))
            {
                MessageBox.Show("กรุณากรอกโจทย์คำถามให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(TxtChoice1.Text) ||
                string.IsNullOrWhiteSpace(TxtChoice2.Text) ||
                string.IsNullOrWhiteSpace(TxtChoice3.Text) ||
                string.IsNullOrWhiteSpace(TxtChoice4.Text))
            {
                MessageBox.Show("กรุณากรอกตัวเลือกทั้ง 4 ข้อให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!int.TryParse(TxtCorrectAnswer.Text.Trim(), out int correctAnswer) || correctAnswer < 1 || correctAnswer > 4)
            {
                MessageBox.Show("กรุณากรอกเฉลยเป็นตัวเลข 1, 2, 3 หรือ 4 เท่านั้น", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // หากเป็นข้อมูลเก่าที่มีเฉพาะ path บนดิสก์ ให้ฝังข้อมูลรูปลง BLOB ด้วยเพื่อความพกพา
            byte[]? imageDataToSave = _currentImageBytes;
            if ((imageDataToSave == null || imageDataToSave.Length == 0) &&
                !string.IsNullOrWhiteSpace(TxtImagePath.Text) &&
                File.Exists(TxtImagePath.Text))
            {
                try { imageDataToSave = File.ReadAllBytes(TxtImagePath.Text); } catch { }
            }

            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string query = _editingId == 0
                        ? @"INSERT INTO Questions (SubjectCode, QuestionNo, QuestionText, Choice1, Choice2, Choice3, Choice4, CorrectAnswer, ImagePath, ImageData)
                            VALUES (@code, @no, @text, @c1, @c2, @c3, @c4, @ans, @imgPath, @imgData)"
                        : @"UPDATE Questions
                            SET QuestionNo=@no, QuestionText=@text, Choice1=@c1, Choice2=@c2, Choice3=@c3, Choice4=@c4, CorrectAnswer=@ans, ImagePath=@imgPath, ImageData=@imgData
                            WHERE Id=@id";

                    using var command = new SqliteCommand(query, connection);
                    command.Parameters.AddWithValue("@id", _editingId);
                    command.Parameters.AddWithValue("@code", _subject.SubjectCode);
                    command.Parameters.AddWithValue("@no", questionNo);
                    command.Parameters.AddWithValue("@text", TxtQuestionText.Text.Trim());
                    command.Parameters.AddWithValue("@c1", TxtChoice1.Text.Trim());
                    command.Parameters.AddWithValue("@c2", TxtChoice2.Text.Trim());
                    command.Parameters.AddWithValue("@c3", TxtChoice3.Text.Trim());
                    command.Parameters.AddWithValue("@c4", TxtChoice4.Text.Trim());
                    command.Parameters.AddWithValue("@ans", correctAnswer);
                    command.Parameters.AddWithValue("@imgPath", string.IsNullOrWhiteSpace(TxtImagePath.Text) ? string.Empty : Path.GetFileName(TxtImagePath.Text));
                    command.Parameters.AddWithValue("@imgData", imageDataToSave != null && imageDataToSave.Length > 0 ? imageDataToSave : DBNull.Value);

                    command.ExecuteNonQuery();
                }

                MessageBox.Show("บันทึกข้อมูลเรียบร้อยแล้ว", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
                LoadQuestions();
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการบันทึกข้อสอบ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            if (_editingId == 0)
            {
                MessageBox.Show("กรุณาเลือกข้อสอบจากรายการทางซ้ายก่อนลบ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (MessageBox.Show("คุณแน่ใจหรือไม่ที่จะลบข้อสอบข้อนี้?", "ยืนยันการลบ", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                try
                {
                    using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                    {
                        connection.Open();
                        string query = "DELETE FROM Questions WHERE Id = @id";
                        using var command = new SqliteCommand(query, connection);
                        command.Parameters.AddWithValue("@id", _editingId);
                        command.ExecuteNonQuery();
                    }
                    LoadQuestions();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("เกิดข้อผิดพลาดในการลบข้อสอบ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            ClearForm();
        }

        private void ClearForm()
        {
            _editingId = 0;
            _currentImageBytes = null;
            int nextNo = _questions.Count > 0 ? _questions.Max(q => q.QuestionNo) + 1 : 1;
            TxtQuestionNo.Text = nextNo.ToString();
            TxtQuestionText.Clear();
            TxtChoice1.Clear();
            TxtChoice2.Clear();
            TxtChoice3.Clear();
            TxtChoice4.Clear();
            TxtCorrectAnswer.Clear();
            TxtImagePath.Clear();
            ImgPreview.Source = null;
            DgQuestions.SelectedItem = null;
        }
    }
}