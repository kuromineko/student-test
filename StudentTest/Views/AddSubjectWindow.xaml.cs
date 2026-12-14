using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using StudentTest.Models;
using StudentTest.Services;

namespace StudentTest.Views
{
    public partial class AddSubjectWindow : Window
    {
        private readonly string _dbPath;
        private readonly List<SubjectGroupModel> _groups = new();
        private bool _userPickedGroup;
        private bool _suppressGroupChange;

        public AddSubjectWindow(string dbPath, int initialGroupId = 0)
        {
            InitializeComponent();
            _dbPath = dbPath;

            LoadGroups(initialGroupId);
            CmbLevel.SelectedIndex = 3; // ป.1 เป็นค่าเริ่มต้น
        }

        private void LoadGroups(int initialGroupId)
        {
            _suppressGroupChange = true;
            _groups.Clear();
            _groups.Add(new SubjectGroupModel { Id = 0, GroupCode = "", GroupName = "-- ไม่ระบุกลุ่มสาระฯ (เลือกอัตโนมัติตามรหัส) --" });
            _groups.AddRange(SchoolDatabaseService.GetSubjectGroups(_dbPath));

            CmbGroup.ItemsSource = _groups;
            var match = initialGroupId > 0 ? _groups.FirstOrDefault(g => g.Id == initialGroupId) : null;
            if (match != null)
            {
                CmbGroup.SelectedItem = match;
                _userPickedGroup = true;
            }
            else
            {
                CmbGroup.SelectedIndex = 0;
            }
            _suppressGroupChange = false;
        }

        private void CmbGroup_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_suppressGroupChange && CmbGroup.SelectedItem is SubjectGroupModel g && g.Id > 0)
            {
                _userPickedGroup = true;
            }
        }

        private void TxtSubjectCode_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_userPickedGroup) return;
            string gCode = SchoolDatabaseService.GuessGroupCodeBySubjectCode(TxtSubjectCode.Text);
            if (!string.IsNullOrEmpty(gCode))
            {
                var matched = _groups.FirstOrDefault(g => string.Equals(g.GroupCode, gCode, StringComparison.OrdinalIgnoreCase));
                if (matched != null)
                {
                    _suppressGroupChange = true;
                    CmbGroup.SelectedItem = matched;
                    _suppressGroupChange = false;
                }
            }
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtSubjectCode.Text) || string.IsNullOrWhiteSpace(TxtSubjectName.Text) || string.IsNullOrWhiteSpace(CmbLevel.Text))
            {
                MessageBox.Show("กรุณากรอกข้อมูล รหัสวิชา, ชื่อวิชา และ ระดับชั้น ให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string code = TxtSubjectCode.Text.Trim();
            string name = TxtSubjectName.Text.Trim();
            string level = CmbLevel.Text.Trim();
            int groupId = (CmbGroup.SelectedItem as SubjectGroupModel)?.Id ?? 0;
            string subjectType = (CmbSubjectType.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "พื้นฐาน";
            if (!double.TryParse(TxtCredits.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double credits) || credits < 0)
            {
                credits = 1.0;
            }

            try
            {
                using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    connection.Open();
                    SchoolDatabaseService.EnsureSchema(connection);
                    if (groupId == 0)
                    {
                        groupId = SchoolDatabaseService.GuessSubjectGroupIdByCode(connection, code);
                    }

                    string insertQuery = @"
                        INSERT INTO Subjects (SubjectCode, SubjectName, Level, GroupId, SubjectType, Credits)
                        VALUES (@code, @name, @level, @gid, @stype, @credits)";

                    using (var command = new SqliteCommand(insertQuery, connection))
                    {
                        command.Parameters.AddWithValue("@code", code);
                        command.Parameters.AddWithValue("@name", name);
                        command.Parameters.AddWithValue("@level", level);
                        command.Parameters.AddWithValue("@gid", groupId);
                        command.Parameters.AddWithValue("@stype", subjectType);
                        command.Parameters.AddWithValue("@credits", credits);

                        command.ExecuteNonQuery();
                    }
                }

                MessageBox.Show("บันทึกข้อมูลรายวิชาเรียบร้อยแล้ว!", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
                this.DialogResult = true;
                this.Close();
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                MessageBox.Show($"รหัสวิชา '{code}' มีอยู่ในระบบแล้ว กรุณาใช้รหัสอื่น", "ข้อมูลซ้ำ", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการบันทึกข้อมูล: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}
