using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using StudentTest.Services;

namespace StudentTest.Views
{
    public class TeacherLoginCandidate
    {
        public string TeacherCode { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string DisplayText => $"{TeacherCode} - {FullName}";
    }

    public partial class TeacherLoginWindow : Window
    {
        private string _selectedTeacherCode = string.Empty;
        private string _selectedTeacherName = string.Empty;

        public string SelectedDbPath { get; private set; } = string.Empty;
        public string LoggedInTeacherCode { get; private set; } = string.Empty;
        public string LoggedInTeacherName { get; private set; } = string.Empty;

        public TeacherLoginWindow()
        {
            InitializeComponent();
        }

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Filter = "StudentTest Database (*.STDB)|*.STDB",
                Title = "เลือกไฟล์ฐานข้อมูลประจำตัวครู (.STDB)"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                LoadTeacherInfoFromDatabase(openFileDialog.FileName);
            }
        }

        private void LoadTeacherInfoFromDatabase(string dbPath)
        {
            try
            {
                var candidates = new List<TeacherLoginCandidate>();
                string schoolName = "-";

                using (var connection = new SqliteConnection($"Data Source={dbPath}"))
                {
                    connection.Open();
                    SchoolDatabaseService.EnsureSchema(connection);

                    using (var schoolCmd = new SqliteCommand("SELECT SchoolName FROM MasterSchoolInfo LIMIT 1", connection))
                    {
                        string? name = schoolCmd.ExecuteScalar()?.ToString();
                        if (!string.IsNullOrWhiteSpace(name))
                        {
                            schoolName = name;
                        }
                    }

                    string query = @"SELECT TeacherCode,
                                            TRIM(COALESCE(FirstName, '') || ' ' || COALESCE(LastName, '')) AS FullName
                                     FROM Teachers
                                     ORDER BY TeacherCode";
                    using var cmd = new SqliteCommand(query, connection);
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {
                        string code = reader["TeacherCode"]?.ToString()?.Trim() ?? string.Empty;
                        string fullName = reader["FullName"]?.ToString()?.Trim() ?? string.Empty;
                        if (string.IsNullOrEmpty(code)) continue;

                        candidates.Add(new TeacherLoginCandidate
                        {
                            TeacherCode = code,
                            FullName = string.IsNullOrWhiteSpace(fullName) ? "คุณครู" : fullName
                        });
                    }
                }

                if (candidates.Count == 0)
                {
                    ResetLoadedTeacher();
                    MessageBox.Show("ไม่พบข้อมูลครูผู้สอนในไฟล์ฐานข้อมูล (.STDB) นี้", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                SelectedDbPath = dbPath;
                TxtDbPath.Text = dbPath;
                TxtSchoolNameDisplay.Text = schoolName;
                TxtPassword.Clear();
                TxtPassword.IsEnabled = true;
                BtnLogin.IsEnabled = true;

                if (candidates.Count == 1)
                {
                    // กรณีไฟล์ประจำตัวครู 1 คน: แสดงรหัสและชื่อครูทันที แล้วโฟกัสช่องรหัสผ่านเลย
                    PanelTeacherSelector.Visibility = Visibility.Collapsed;
                    CmbTeachers.ItemsSource = null;
                    ApplySelectedTeacher(candidates[0]);
                }
                else
                {
                    // กรณีเปิดไฟล์รวมที่มีครูหลายคน: แสดง Dropdown ให้เลือกชื่อครูได้ทันที
                    PanelTeacherSelector.Visibility = Visibility.Visible;
                    CmbTeachers.ItemsSource = candidates;
                    CmbTeachers.SelectedIndex = 0;
                }

                TxtPassword.Focus();
            }
            catch (Exception ex)
            {
                ResetLoadedTeacher();
                MessageBox.Show("ไม่สามารถอ่านไฟล์ฐานข้อมูลได้ (ไฟล์อาจไม่ถูกต้อง): " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CmbTeachers_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbTeachers.SelectedItem is TeacherLoginCandidate selected)
            {
                ApplySelectedTeacher(selected);
                TxtPassword.Clear();
                TxtPassword.Focus();
            }
        }

        private void ApplySelectedTeacher(TeacherLoginCandidate candidate)
        {
            _selectedTeacherCode = candidate.TeacherCode;
            _selectedTeacherName = candidate.FullName;
            TxtTeacherCodeDisplay.Text = candidate.TeacherCode;
            TxtTeacherNameDisplay.Text = candidate.FullName;
        }

        private void ResetLoadedTeacher()
        {
            SelectedDbPath = string.Empty;
            _selectedTeacherCode = string.Empty;
            _selectedTeacherName = string.Empty;
            TxtDbPath.Text = string.Empty;
            TxtTeacherCodeDisplay.Text = "-";
            TxtTeacherNameDisplay.Text = "กรุณาเลือกไฟล์ .STDB ด้านบน";
            TxtSchoolNameDisplay.Text = "-";
            PanelTeacherSelector.Visibility = Visibility.Collapsed;
            CmbTeachers.ItemsSource = null;
            TxtPassword.Clear();
            TxtPassword.IsEnabled = false;
            BtnLogin.IsEnabled = false;
        }

        private void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            string password = TxtPassword.Password.Trim();

            if (string.IsNullOrEmpty(SelectedDbPath) || string.IsNullOrEmpty(_selectedTeacherCode))
            {
                MessageBox.Show("กรุณาเลือกไฟล์ฐานข้อมูลประจำตัวครู (.STDB) ก่อนครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrEmpty(password))
            {
                MessageBox.Show("กรุณากรอกรหัสผ่านให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                TxtPassword.Focus();
                return;
            }

            try
            {
                using var connection = new SqliteConnection($"Data Source={SelectedDbPath}");
                connection.Open();
                SchoolDatabaseService.EnsureSchema(connection);

                string query = @"SELECT TeacherId, TeacherCode, FirstName, LastName, Password
                                 FROM Teachers
                                 WHERE TeacherCode = @code";

                using var command = new SqliteCommand(query, connection);
                command.Parameters.AddWithValue("@code", _selectedTeacherCode);

                long matchedDbId = -1;
                string? storedPassword = null;
                string teacherCode = _selectedTeacherCode;
                string teacherName = _selectedTeacherName;

                using (var reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        string? dbPass = reader["Password"]?.ToString();
                        if (PasswordHasher.VerifyPassword(password, dbPass))
                        {
                            matchedDbId = Convert.ToInt64(reader["TeacherId"]);
                            storedPassword = dbPass;
                            teacherCode = reader["TeacherCode"]?.ToString() ?? _selectedTeacherCode;
                            teacherName = $"{reader["FirstName"]} {reader["LastName"]}".Trim();
                        }
                    }
                }

                if (matchedDbId >= 0)
                {
                    if (!PasswordHasher.IsHashed(storedPassword))
                    {
                        using var upgradeCmd = new SqliteCommand("UPDATE Teachers SET Password = @hash WHERE TeacherId = @id", connection);
                        upgradeCmd.Parameters.AddWithValue("@hash", PasswordHasher.HashPassword(password));
                        upgradeCmd.Parameters.AddWithValue("@id", matchedDbId);
                        upgradeCmd.ExecuteNonQuery();
                    }

                    if (string.IsNullOrWhiteSpace(teacherName))
                    {
                        teacherName = "คุณครู";
                    }

                    LoggedInTeacherCode = teacherCode;
                    LoggedInTeacherName = teacherName;

                    this.DialogResult = true;
                    this.Close();
                }
                else
                {
                    MessageBox.Show("รหัสผ่านไม่ถูกต้อง กรุณาลองใหม่อีกครั้ง", "เข้าสู่ระบบล้มเหลว", MessageBoxButton.OK, MessageBoxImage.Error);
                    TxtPassword.Clear();
                    TxtPassword.Focus();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการอ่านไฟล์ (ไฟล์อาจไม่ถูกต้อง): " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}