using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace StudentTest.Views
{
    public class QuestionItem
    {
        public int Id { get; set; }
        public int QuestionNo { get; set; }
        public string QuestionText { get; set; }
        public string Choice1 { get; set; }
        public string Choice2 { get; set; }
        public string Choice3 { get; set; }
        public string Choice4 { get; set; }
        public int CorrectAnswer { get; set; }
        public string ImagePath { get; set; } // 🌟 เพิ่ม Property เก็บรูปภาพ
    }

    public partial class QuestionManagerWindow : Window
    {
        private string _dbPath;
        private TeacherSubjectModel _subject;
        private int _editingId = 0;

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
            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();

                // 1. สร้างตารางใหม่ (เผื่อรันครั้งแรก)
                string query = @"CREATE TABLE IF NOT EXISTS Questions (
                                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                                    SubjectCode TEXT,
                                    QuestionNo INTEGER,
                                    QuestionText TEXT,
                                    Choice1 TEXT,
                                    Choice2 TEXT,
                                    Choice3 TEXT,
                                    Choice4 TEXT,
                                    CorrectAnswer INTEGER,
                                    ImagePath TEXT
                                )";
                using (var command = new SqliteCommand(query, connection))
                {
                    command.ExecuteNonQuery();
                }

                // 🌟 2. อัปเดตตารางเก่าแบบเนียนๆ (ถ้ามีฐานข้อมูลเดิมอยู่แล้ว ให้เพิ่มคอลัมน์ ImagePath)
                try
                {
                    using (var alterCmd = new SqliteCommand("ALTER TABLE Questions ADD COLUMN ImagePath TEXT", connection))
                    {
                        alterCmd.ExecuteNonQuery();
                    }
                }
                catch { /* ถ้ามีคอลัมน์นี้อยู่แล้วจะเกิด Error ให้ปล่อยผ่านไปได้เลย */ }
            }
        }

        private void LoadQuestions()
        {
            List<QuestionItem> questions = new List<QuestionItem>();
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
                            // ป้องกัน Error กรณีที่ดึงรูปภาพแต่ข้อมูลเป็น Null
                            string imgPath = "";
                            try { imgPath = reader["ImagePath"] != DBNull.Value ? reader["ImagePath"].ToString() : ""; } catch { }

                            questions.Add(new QuestionItem
                            {
                                Id = Convert.ToInt32(reader["Id"]),
                                QuestionNo = Convert.ToInt32(reader["QuestionNo"]),
                                QuestionText = reader["QuestionText"].ToString(),
                                Choice1 = reader["Choice1"].ToString(),
                                Choice2 = reader["Choice2"].ToString(),
                                Choice3 = reader["Choice3"].ToString(),
                                Choice4 = reader["Choice4"].ToString(),
                                CorrectAnswer = Convert.ToInt32(reader["CorrectAnswer"]),
                                ImagePath = imgPath
                            });
                        }
                    }
                }
            }
            DgQuestions.ItemsSource = questions;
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
                TxtCorrectAnswer.Text = selected.CorrectAnswer.ToString();

                // โหลดรูปภาพขึ้นมาโชว์
                TxtImagePath.Text = selected.ImagePath;
                ShowImagePreview(selected.ImagePath);
            }
        }

        // ==========================================
        // 🌟 ระบบจัดการรูปภาพ
        // ==========================================
        private void BtnBrowseImage_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp";
            if (dlg.ShowDialog() == true)
            {
                TxtImagePath.Text = dlg.FileName;
                ShowImagePreview(dlg.FileName);
            }
        }

        private void BtnClearImage_Click(object sender, RoutedEventArgs e)
        {
            TxtImagePath.Text = "";
            ImgPreview.Source = null;
        }

        private void ShowImagePreview(string path)
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                try
                {
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(path, UriKind.Absolute);
                    bmp.CacheOption = BitmapCacheOption.OnLoad; // ป้องกันการล็อกไฟล์ใน Windows
                    bmp.EndInit();
                    ImgPreview.Source = bmp;
                }
                catch { ImgPreview.Source = null; }
            }
            else
            {
                ImgPreview.Source = null;
            }
        }

        // ==========================================

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtQuestionText.Text) || string.IsNullOrWhiteSpace(TxtQuestionNo.Text))
            {
                MessageBox.Show("กรุณากรอกข้อที่ และโจทย์คำถามให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                string query;
                if (_editingId == 0) // เพิ่มใหม่
                {
                    query = @"INSERT INTO Questions (SubjectCode, QuestionNo, QuestionText, Choice1, Choice2, Choice3, Choice4, CorrectAnswer, ImagePath) 
                              VALUES (@code, @no, @text, @c1, @c2, @c3, @c4, @ans, @img)";
                }
                else // อัปเดตของเดิม
                {
                    query = @"UPDATE Questions SET QuestionNo=@no, QuestionText=@text, Choice1=@c1, Choice2=@c2, Choice3=@c3, Choice4=@c4, CorrectAnswer=@ans, ImagePath=@img 
                              WHERE Id=@id";
                }

                using (var command = new SqliteCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@id", _editingId);
                    command.Parameters.AddWithValue("@code", _subject.SubjectCode);
                    command.Parameters.AddWithValue("@no", TxtQuestionNo.Text);
                    command.Parameters.AddWithValue("@text", TxtQuestionText.Text);
                    command.Parameters.AddWithValue("@c1", TxtChoice1.Text);
                    command.Parameters.AddWithValue("@c2", TxtChoice2.Text);
                    command.Parameters.AddWithValue("@c3", TxtChoice3.Text);
                    command.Parameters.AddWithValue("@c4", TxtChoice4.Text);
                    command.Parameters.AddWithValue("@ans", string.IsNullOrWhiteSpace(TxtCorrectAnswer.Text) ? 0 : int.Parse(TxtCorrectAnswer.Text));
                    command.Parameters.AddWithValue("@img", TxtImagePath.Text); // บันทึก Path รูป

                    command.ExecuteNonQuery();
                }
            }
            MessageBox.Show("บันทึกข้อมูลเรียบร้อยแล้ว", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            LoadQuestions();
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            if (_editingId == 0) return;

            if (MessageBox.Show("คุณแน่ใจหรือไม่ที่จะลบข้อสอบข้อนี้?", "ยืนยันการลบ", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    string query = "DELETE FROM Questions WHERE Id = @id";
                    using (var command = new SqliteCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@id", _editingId);
                        command.ExecuteNonQuery();
                    }
                }
                LoadQuestions();
            }
        }

        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            ClearForm();
        }

        private void ClearForm()
        {
            _editingId = 0;
            TxtQuestionNo.Text = (DgQuestions.Items.Count + 1).ToString();
            TxtQuestionText.Clear();
            TxtChoice1.Clear();
            TxtChoice2.Clear();
            TxtChoice3.Clear();
            TxtChoice4.Clear();
            TxtCorrectAnswer.Clear();

            // เคลียร์รูปภาพ
            TxtImagePath.Clear();
            ImgPreview.Source = null;

            DgQuestions.SelectedItem = null;
        }
    }
}