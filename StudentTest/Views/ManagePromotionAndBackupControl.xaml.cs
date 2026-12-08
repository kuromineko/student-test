using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using StudentTest.Services;

namespace StudentTest.Views
{
    public class PromotionRuleRow : INotifyPropertyChanged
    {
        private string _actionMode = "keep";
        private string _targetLevel = string.Empty;

        public string CurrentLevel { get; set; } = string.Empty;
        public int StudentCount { get; set; }
        public string CountDisplay => $"{StudentCount:N0} คน";

        public string ActionMode
        {
            get => _actionMode;
            set { _actionMode = value; OnPropertyChanged(nameof(ActionMode)); }
        }

        public string TargetLevel
        {
            get => _targetLevel;
            set { _targetLevel = value; OnPropertyChanged(nameof(TargetLevel)); }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class PromotionLogRow
    {
        public string CreatedAt { get; set; } = string.Empty;
        public string AcademicYear { get; set; } = string.Empty;
        public int MovedCount { get; set; }
        public int GraduatedCount { get; set; }
        public string SummaryText { get; set; } = string.Empty;
        public string BackupFile { get; set; } = string.Empty;
    }

    public class BackupFileRow
    {
        public string FileName { get; set; } = string.Empty;
        public string FullPath { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public DateTime CreatedAt { get; set; }
        public string SizeDisplay => SizeBytes < 1048576 ? $"{SizeBytes / 1024.0:0.0} KB" : $"{SizeBytes / 1048576.0:0.00} MB";
        public string CreatedDisplay => CreatedAt.ToString("yyyy-MM-dd HH:mm:ss");
    }

    public partial class ManagePromotionAndBackupControl : UserControl
    {
        private readonly string _dbPath;
        private readonly ObservableCollection<PromotionRuleRow> _rules = new();

        public ManagePromotionAndBackupControl(string dbPath, int initialTabIndex = 0)
        {
            InitializeComponent();
            _dbPath = dbPath;
            SchoolDatabaseService.EnsureSchema(_dbPath);

            if (initialTabIndex >= 0 && initialTabIndex < MaintTabs.Items.Count)
                MaintTabs.SelectedIndex = initialTabIndex;

            var term = AcademicHelper.GetCurrentAcademicTerm(_dbPath);
            TxtPromoYear.Text = term.AcademicYear;

            DgPromoRules.ItemsSource = _rules;
            LoadPromotionData();
            LoadBackupData();
        }

        private void LoadPromotionData()
        {
            _rules.Clear();
            string yr = string.IsNullOrWhiteSpace(TxtPromoYear.Text) ? (DateTime.Now.Year + 543).ToString() : TxtPromoYear.Text.Trim();

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();

                var levelCounts = new List<(string Level, int Cnt)>();
                using (var cmd = new SqliteCommand(@"
                    SELECT Level, COUNT(*) AS Cnt FROM Students
                    GROUP BY Level
                    ORDER BY
                        CASE
                            WHEN Level LIKE 'จบ%' OR Level LIKE 'ศิษย์เก่า%' THEN 99
                            WHEN Level LIKE 'อ.%' THEN 1
                            WHEN Level LIKE 'ป.%' THEN 2
                            WHEN Level LIKE 'ม.%' THEN 3
                            WHEN Level LIKE 'ปวช.%' THEN 4
                            WHEN Level LIKE 'ปวส.%' THEN 5
                            ELSE 50
                        END, Level ASC", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        levelCounts.Add((r["Level"]?.ToString() ?? "", Convert.ToInt32(r["Cnt"])));
                }

                var existingSet = new HashSet<string>(levelCounts.Select(x => x.Level));
                foreach (var lc in levelCounts)
                {
                    var sug = AcademicHelper.SuggestNextThaiLevel(lc.Level, yr, existingSet);
                    _rules.Add(new PromotionRuleRow
                    {
                        CurrentLevel = lc.Level,
                        StudentCount = lc.Cnt,
                        ActionMode = sug.Action,
                        TargetLevel = sug.Target
                    });
                }

                var logs = new List<PromotionLogRow>();
                using (var lCmd = new SqliteCommand("SELECT AcademicYear, MovedCount, GraduatedCount, SummaryText, BackupFile, CreatedAt FROM PromotionLogs ORDER BY Id DESC LIMIT 15", conn))
                using (var r = lCmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        logs.Add(new PromotionLogRow
                        {
                            AcademicYear = r["AcademicYear"]?.ToString() ?? "",
                            MovedCount = Convert.ToInt32(r["MovedCount"]),
                            GraduatedCount = Convert.ToInt32(r["GraduatedCount"]),
                            SummaryText = r["SummaryText"]?.ToString() ?? "",
                            BackupFile = r["BackupFile"]?.ToString() ?? "",
                            CreatedAt = r["CreatedAt"]?.ToString() ?? ""
                        });
                    }
                }
                DgPromoLogs.ItemsSource = logs;
            }
            catch (Exception ex)
            {
                MessageBox.Show("ไม่สามารถโหลดข้อมูลระดับชั้นได้: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnReloadPromo_Click(object sender, RoutedEventArgs e) => LoadPromotionData();

        private void CmbRuleMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (sender is not ComboBox cb || cb.DataContext is not PromotionRuleRow row) return;
            string yr = TxtPromoYear.Text.Trim();
            if (row.ActionMode == "keep")
            {
                row.TargetLevel = row.CurrentLevel;
            }
            else if (row.ActionMode == "graduate" && (string.IsNullOrWhiteSpace(row.TargetLevel) || row.TargetLevel == row.CurrentLevel))
            {
                row.TargetLevel = $"จบ {row.CurrentLevel} (ศิษย์เก่า {yr})";
            }
            else if (row.ActionMode == "delete")
            {
                row.TargetLevel = "(ลบออกจากทะเบียนปัจจุบัน)";
            }
        }

        private void BtnExecutePromotion_Click(object sender, RoutedEventArgs e)
        {
            DgPromoRules.CommitEdit(DataGridEditingUnit.Row, true);
            if (_rules.Count == 0)
            {
                MessageBox.Show("ยังไม่มีรายชื่อนักเรียนในระบบ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string yr = string.IsNullOrWhiteSpace(TxtPromoYear.Text) ? (DateTime.Now.Year + 543).ToString() : TxtPromoYear.Text.Trim();
            if (MessageBox.Show(
                $"ยืนยันดำเนินการเลื่อนชั้นปีการศึกษา {yr}?\n\nระบบจะสำรองไฟล์ .STDB เก็บไว้ในโฟลเดอร์ Backups อัตโนมัติก่อนเริ่มเลื่อนชั้น สามารถกู้คืนย้อนหลังได้ทุกเมื่อ",
                "ยืนยันเลื่อนชั้นปีการศึกษา",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                // 1. สำรองข้อมูลก่อนเลื่อนชั้นอัตโนมัติ
                string backupFull = SchoolDatabaseService.CreateBackupSnapshot(_dbPath, $"pre_promotion_{yr}");
                string backupFileName = Path.GetFileName(backupFull);

                // แยกรหัสยกเว้นซ้ำชั้น
                var excludeSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string token in Regex.Split(TxtExcludeIds.Text ?? string.Empty, @"[\s,;]+"))
                {
                    if (!string.IsNullOrWhiteSpace(token)) excludeSet.Add(token.Trim());
                }

                var ruleMap = new Dictionary<string, (string Mode, string Target)>();
                foreach (var r in _rules)
                {
                    string mode = r.ActionMode;
                    string target = (r.TargetLevel ?? string.Empty).Trim();
                    if (mode == "promote" && (string.IsNullOrEmpty(target) || target == r.CurrentLevel))
                        mode = "keep";
                    if (mode == "graduate" && string.IsNullOrEmpty(target))
                        target = $"จบ {r.CurrentLevel} (ศิษย์เก่า {yr})";
                    ruleMap[r.CurrentLevel] = (mode, target);
                }

                int moved = 0, graduated = 0, deleted = 0, excluded = 0;
                var perRule = new Dictionary<string, int>();

                using (var conn = new SqliteConnection($"Data Source={_dbPath}"))
                {
                    conn.Open();

                    // อ่านภาพรวมนักเรียนทั้งหมดมาก่อนในครั้งเดียว (ป้องกันเลื่อนซ้ำ 2 ชั้น)
                    var snapshot = new List<(string Id, string Level)>();
                    using (var rCmd = new SqliteCommand("SELECT StudentId, Level FROM Students", conn))
                    using (var rd = rCmd.ExecuteReader())
                    {
                        while (rd.Read())
                            snapshot.Add((rd["StudentId"]?.ToString() ?? "", rd["Level"]?.ToString() ?? ""));
                    }

                    using var tx = conn.BeginTransaction();
                    using var updCmd = new SqliteCommand("UPDATE Students SET Level=@nl WHERE StudentId=@sid", conn, tx);
                    using var delCmd = new SqliteCommand("DELETE FROM Students WHERE StudentId=@sid", conn, tx);

                    foreach (var st in snapshot)
                    {
                        if (!ruleMap.TryGetValue(st.Level, out var rule) || rule.Mode == "keep") continue;
                        if (excludeSet.Contains(st.Id))
                        {
                            excluded++;
                            continue;
                        }

                        if (rule.Mode == "promote" || rule.Mode == "graduate")
                        {
                            updCmd.Parameters.Clear();
                            updCmd.Parameters.AddWithValue("@nl", rule.Target);
                            updCmd.Parameters.AddWithValue("@sid", st.Id);
                            updCmd.ExecuteNonQuery();

                            if (rule.Mode == "promote") moved++; else graduated++;
                            string k = $"{st.Level} -> {rule.Target}";
                            perRule[k] = perRule.GetValueOrDefault(k) + 1;
                        }
                        else if (rule.Mode == "delete")
                        {
                            delCmd.Parameters.Clear();
                            delCmd.Parameters.AddWithValue("@sid", st.Id);
                            delCmd.ExecuteNonQuery();
                            deleted++;
                            string k = $"ลบ {st.Level}";
                            perRule[k] = perRule.GetValueOrDefault(k) + 1;
                        }
                    }

                    var parts = perRule.Select(kv => $"{kv.Key} ({kv.Value} คน)").ToList();
                    if (excluded > 0) parts.Add($"ยกเว้นซ้ำชั้น {excluded} คน");
                    string summary = parts.Count > 0 ? string.Join(", ", parts) : "ไม่มีการเปลี่ยนแปลง";

                    using (var logCmd = new SqliteCommand(@"
                        INSERT INTO PromotionLogs (AcademicYear, MovedCount, GraduatedCount, ExcludedCount, SummaryText, BackupFile, CreatedAt)
                        VALUES (@yr,@mv,@gr,@ex,@sum,@bk,@dt);", conn, tx))
                    {
                        logCmd.Parameters.AddWithValue("@yr", yr);
                        logCmd.Parameters.AddWithValue("@mv", moved);
                        logCmd.Parameters.AddWithValue("@gr", graduated);
                        logCmd.Parameters.AddWithValue("@ex", excluded);
                        logCmd.Parameters.AddWithValue("@sum", summary);
                        logCmd.Parameters.AddWithValue("@bk", backupFileName);
                        logCmd.Parameters.AddWithValue("@dt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                        logCmd.ExecuteNonQuery();
                    }

                    tx.Commit();
                }

                TxtExcludeIds.Text = string.Empty;
                LoadPromotionData();
                LoadBackupData();

                MessageBox.Show(
                    $"ดำเนินการเลื่อนชั้นปีการศึกษา {yr} เรียบร้อยแล้ว!\n\n" +
                    $"- เลื่อนชั้นสำเร็จ: {moved:N0} คน\n" +
                    $"- จบการศึกษา (ศิษย์เก่า): {graduated:N0} คน\n" +
                    (excluded > 0 ? $"- ยกเว้นซ้ำชั้น: {excluded:N0} คน\n" : "") +
                    (deleted > 0 ? $"- ลบออกจากทะเบียน: {deleted:N0} คน\n" : "") +
                    $"\nไฟล์สำรองความปลอดภัยก่อนเลื่อนชั้น: {backupFileName}",
                    "เลื่อนชั้นปีการศึกษาสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดระหว่างเลื่อนชั้นปี: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ==================== แท็บ 2: สำรองและกู้คืนฐานข้อมูล .STDB ====================
        private void LoadBackupData()
        {
            string bkDir = SchoolDatabaseService.GetBackupDirectory(_dbPath);
            long dbLen = File.Exists(_dbPath) ? new FileInfo(_dbPath).Length : 0;
            string lenTxt = dbLen < 1048576 ? $"{dbLen / 1024.0:0.0} KB" : $"{dbLen / 1048576.0:0.00} MB";
            TxtDbBackupInfo.Text = $"ไฟล์ฐานข้อมูลหลัก: {Path.GetFileName(_dbPath)} (ขนาด {lenTxt})";
            TxtBackupFolder.Text = $"โฟลเดอร์สำรองอัตโนมัติ: {bkDir}";

            var list = new List<BackupFileRow>();
            try
            {
                foreach (string f in Directory.GetFiles(bkDir, "*.STDB"))
                {
                    var fi = new FileInfo(f);
                    list.Add(new BackupFileRow
                    {
                        FileName = fi.Name,
                        FullPath = fi.FullName,
                        SizeBytes = fi.Length,
                        CreatedAt = fi.LastWriteTime
                    });
                }
            }
            catch { }

            DgBackups.ItemsSource = list.OrderByDescending(x => x.CreatedAt).ToList();
        }

        private void BtnRefreshBackups_Click(object sender, RoutedEventArgs e) => LoadBackupData();

        private void BtnCreateLocalSnapshot_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string path = SchoolDatabaseService.CreateBackupSnapshot(_dbPath, "manual");
                LoadBackupData();
                MessageBox.Show($"สร้างจุดสำรองข้อมูลเรียบร้อยแล้ว:\n{Path.GetFileName(path)}", "สำรองข้อมูลสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("สำรองข้อมูลไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnBackupToCustomFolder_Click(object sender, RoutedEventArgs e)
        {
            string baseName = SchoolDatabaseService.SanitizeFileName(Path.GetFileNameWithoutExtension(_dbPath));
            var dlg = new SaveFileDialog
            {
                Title = "เลือกตำแหน่งเก็บไฟล์สำรองข้อมูล (.STDB)",
                Filter = "StudentTest Database (*.STDB)|*.STDB",
                FileName = $"{baseName}_BACKUP_{DateTime.Now:yyyyMMdd_HHmm}.STDB"
            };
            if (dlg.ShowDialog() != true) return;

            try
            {
                SchoolDatabaseService.CreateBackupSnapshot(_dbPath, "manual", dlg.FileName);
                MessageBox.Show($"สำรองฐานข้อมูลลงตำแหน่งที่เลือกเรียบร้อยแล้ว:\n{dlg.FileName}", "สำรองข้อมูลสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("สำรองข้อมูลไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnRestoreFromFile_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "เลือกไฟล์สำรองข้อมูล (.STDB) ที่ต้องการกู้คืน",
                Filter = "StudentTest Database (*.STDB)|*.STDB"
            };
            if (dlg.ShowDialog() != true) return;
            ExecuteRestore(dlg.FileName);
        }

        private void BtnRestoreSnapshot_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.DataContext is not BackupFileRow row) return;
            ExecuteRestore(row.FullPath);
        }

        private void ExecuteRestore(string backupPath)
        {
            if (MessageBox.Show(
                $"ยืนยันการกู้คืนฐานข้อมูลจากไฟล์:\n{Path.GetFileName(backupPath)}\n\n(ระบบจะสำรองไฟล์ฐานข้อมูลปัจจุบันเก็บไว้เป็น pre_restore ให้อัตโนมัติก่อนเขียนทับ)",
                "ยืนยันการกู้คืนข้อมูล",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                string safety = SchoolDatabaseService.RestoreFromBackup(_dbPath, backupPath);
                LoadPromotionData();
                LoadBackupData();
                MessageBox.Show($"กู้คืนข้อมูลจาก {Path.GetFileName(backupPath)} เรียบร้อยแล้ว!\n(สำรองข้อมูลเดิมเก็บไว้ที่ {Path.GetFileName(safety)} อัตโนมัติ)", "กู้คืนสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("กู้คืนข้อมูลไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnDeleteSnapshot_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.DataContext is not BackupFileRow row) return;
            if (MessageBox.Show($"ลบไฟล์สำรองข้อมูล {row.FileName} ?", "ยืนยันการลบ", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
            try
            {
                if (File.Exists(row.FullPath)) File.Delete(row.FullPath);
                LoadBackupData();
            }
            catch (Exception ex)
            {
                MessageBox.Show("ลบไฟล์ไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}

