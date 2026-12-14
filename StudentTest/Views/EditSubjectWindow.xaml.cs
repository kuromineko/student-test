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
    public partial class EditSubjectWindow : Window
    {
        private readonly string _dbPath;

        public EditSubjectWindow(string dbPath, SubjectModel selectedSubject)
        {
            InitializeComponent();
            _dbPath = dbPath;

            var groups = new List<SubjectGroupModel>
            {
                new SubjectGroupModel { Id = 0, GroupCode = "", GroupName = "-- ไม่ระบุกลุ่มสาระฯ --" }
            };
            groups.AddRange(SchoolDatabaseService.GetSubjectGroups(_dbPath));
            CmbGroup.ItemsSource = groups;
            CmbGroup.SelectedItem = groups.FirstOrDefault(g => g.Id == selectedSubject.GroupId) ?? groups[0];

            TxtSubjectCode.Text = selectedSubject.SubjectCode;
            TxtSubjectName.Text = selectedSubject.SubjectName;
            CmbLevel.Text = selectedSubject.Level;
            TxtCredits.Text = selectedSubject.Credits.ToString("0.0", CultureInfo.InvariantCulture);

            string stype = string.IsNullOrWhiteSpace(selectedSubject.SubjectType) ? "พื้นฐาน" : selectedSubject.SubjectType;
            bool matchedType = false;
            foreach (ComboBoxItem ci in CmbSubjectType.Items)
            {
                if (string.Equals(ci.Content?.ToString(), stype, StringComparison.OrdinalIgnoreCase))
                {
                    CmbSubjectType.SelectedItem = ci;
                    matchedType = true;
                    break;
                }
            }
            if (!matchedType) CmbSubjectType.SelectedIndex = 0;
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtSubjectName.Text) || string.IsNullOrWhiteSpace(CmbLevel.Text))
            {
                MessageBox.Show("กรุณากรอกชื่อวิชา และ ระดับชั้น ให้ครบถ้วน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string code = TxtSubjectCode.Text.Trim();
            string newName = TxtSubjectName.Text.Trim();
            string newLevel = CmbLevel.Text.Trim();
            int groupId = (CmbGroup.SelectedItem as SubjectGroupModel)?.Id ?? 0;
            string groupName = groupId > 0 ? ((CmbGroup.SelectedItem as SubjectGroupModel)?.GroupName ?? string.Empty) : string.Empty;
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
                    string updateQuery = @"
                        UPDATE Subjects
                        SET SubjectName = @name,
                            Level = @level,
                            GroupId = @gid,
                            SubjectType = @stype,
                            Credits = @credits
                        WHERE SubjectCode = @code";

                    using (var command = new SqliteCommand(updateQuery, connection))
                    {
                        command.Parameters.AddWithValue("@name", newName);
                        command.Parameters.AddWithValue("@level", newLevel);
                        command.Parameters.AddWithValue("@gid", groupId);
                        command.Parameters.AddWithValue("@stype", subjectType);
                        command.Parameters.AddWithValue("@credits", credits);
                        command.Parameters.AddWithValue("@code", code);
                        command.ExecuteNonQuery();
                    }

                    // ซิงก์ชื่อวิชาและกลุ่มสาระไปยัง CourseRegistrations ที่อ้างอิงรหัสวิชานี้ด้วย
                    using (var syncCmd = new SqliteCommand(
                        @"UPDATE CourseRegistrations
                          SET SubjectName = @name, GroupId = @gid, GroupName = @gname, SubjectType = @stype
                          WHERE SubjectCode = @code;", connection))
                    {
                        syncCmd.Parameters.AddWithValue("@name", newName);
                        syncCmd.Parameters.AddWithValue("@gid", groupId);
                        syncCmd.Parameters.AddWithValue("@gname", groupName);
                        syncCmd.Parameters.AddWithValue("@stype", subjectType);
                        syncCmd.Parameters.AddWithValue("@code", code);
                        syncCmd.ExecuteNonQuery();
                    }
                }

                MessageBox.Show("อัปเดตข้อมูลรายวิชาเรียบร้อยแล้ว!", "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
                this.DialogResult = true;
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการอัปเดตข้อมูล: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}
