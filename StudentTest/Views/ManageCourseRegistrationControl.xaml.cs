using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using StudentTest.Models;
using StudentTest.Services;

namespace StudentTest.Views
{
    public partial class ManageCourseRegistrationControl : UserControl
    {
        public sealed class TeacherOption
        {
            public string Code { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
            public string Display => string.IsNullOrEmpty(Code) ? "-- ไม่ระบุครู --" : $"{Code} — {Name}";
            public override string ToString() => Display;
        }

        public sealed class CandidateSubjectRow : INotifyPropertyChanged
        {
            private bool _isSelected;
            private TeacherOption? _selectedTeacher;
            private string _classroom = string.Empty;
            private string _creditsText = "1.0";

            public int GroupId { get; set; }
            public string GroupName { get; set; } = string.Empty;
            public string SubjectCode { get; set; } = string.Empty;
            public string SubjectName { get; set; } = string.Empty;
            public string Level { get; set; } = string.Empty;
            public string SubjectType { get; set; } = "พื้นฐาน";
            public List<TeacherOption> AvailableTeachers { get; set; } = new();

            public bool IsSelected
            {
                get => _isSelected;
                set { _isSelected = value; OnPropertyChanged(nameof(IsSelected)); }
            }

            public string CreditsText
            {
                get => _creditsText;
                set { _creditsText = value; OnPropertyChanged(nameof(CreditsText)); }
            }

            public TeacherOption? SelectedTeacher
            {
                get => _selectedTeacher;
                set
                {
                    _selectedTeacher = value;
                    OnPropertyChanged(nameof(SelectedTeacher));
                    if (value != null && !string.IsNullOrEmpty(value.Code) && !_isSelected)
                    {
                        IsSelected = true;
                    }
                }
            }

            public string Classroom
            {
                get => _classroom;
                set
                {
                    _classroom = value;
                    OnPropertyChanged(nameof(Classroom));
                    if (!string.IsNullOrWhiteSpace(value) && !_isSelected)
                    {
                        IsSelected = true;
                    }
                }
            }

            public event PropertyChangedEventHandler? PropertyChanged;
            private void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        private readonly string _dbPath;
        private readonly List<TeacherOption> _teachers = new();
        private readonly List<SubjectGroupModel> _groups = new();
        private readonly ObservableCollection<CandidateSubjectRow> _candidates = new();
        private List<CourseRegistrationModel> _registered = new();
        private bool _isInitializing = true;

        public ManageCourseRegistrationControl(string dbPath)
        {
            InitializeComponent();
            _dbPath = dbPath;
            SchoolDatabaseService.EnsureSchema(_dbPath);

            var term = AcademicHelper.GetCurrentAcademicTerm(_dbPath);
            TxtSemester.Text = term.Semester;
            TxtYear.Text = term.AcademicYear;
            TxtCopySem.Text = term.Semester;
            TxtCopyYear.Text = term.AcademicYear;

            LoadLookups();
            DgCandidates.ItemsSource = _candidates;
            _isInitializing = false;
            LoadRoomData();
        }

        private string ActiveSemester => string.IsNullOrWhiteSpace(TxtSemester.Text) ? "1" : TxtSemester.Text.Trim();
        private string ActiveYear => string.IsNullOrWhiteSpace(TxtYear.Text) ? (DateTime.Now.Year + 543).ToString() : TxtYear.Text.Trim();
        private string ActiveLevel => (CmbLevel.Text ?? string.Empty).Trim();
        private string ActiveRoom => (CmbRoom.Text ?? string.Empty).Trim();

        private void LoadLookups()
        {
            _teachers.Clear();
            _teachers.Add(new TeacherOption { Code = "", Name = "" });
            _groups.Clear();
            _groups.Add(new SubjectGroupModel { Id = 0, GroupCode = "", GroupName = "ทุกกลุ่มสาระการเรียนรู้" });
            _groups.AddRange(SchoolDatabaseService.GetSubjectGroups(_dbPath));

            CmbAddGroup.ItemsSource = _groups;
            CmbAddGroup.SelectedIndex = 0;

            CmbLevel.Items.Clear();
            CmbCopyLevel.Items.Clear();

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();

                var levels = new List<string>();
                using (var cmd = new SqliteCommand("SELECT DISTINCT Level FROM Students WHERE Level != '' ORDER BY Level", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        string lv = r[0]?.ToString() ?? string.Empty;
                        if (!string.IsNullOrWhiteSpace(lv)) levels.Add(lv);
                    }
                }
                if (levels.Count == 0)
                {
                    levels.AddRange(new[] { "ป.1", "ป.2", "ป.3", "ป.4", "ป.5", "ป.6", "ม.1", "ม.2", "ม.3", "ม.4", "ม.5", "ม.6" });
                }
                foreach (var lv in levels)
                {
                    CmbLevel.Items.Add(lv);
                    CmbCopyLevel.Items.Add(lv);
                }
                CmbLevel.SelectedIndex = 0;
                CmbCopyLevel.SelectedIndex = 0;

                using (var cmd = new SqliteCommand(
                    "SELECT TeacherCode, TRIM(COALESCE(Prefix,'') || COALESCE(FirstName,'') || ' ' || COALESCE(LastName,'')) AS FullName FROM Teachers ORDER BY TeacherCode",
                    conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        _teachers.Add(new TeacherOption
                        {
                            Code = r["TeacherCode"]?.ToString() ?? string.Empty,
                            Name = r["FullName"]?.ToString() ?? string.Empty
                        });
                    }
                }
            }
            catch { }

            CmbEditTeacher.ItemsSource = _teachers;
            CmbEditTeacher.SelectedIndex = 0;
            RefreshRoomsForLevel();
        }

        private void RefreshRoomsForLevel()
        {
            string lvl = ActiveLevel;
            string prevRoom = ActiveRoom;
            CmbRoom.Items.Clear();
            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                using var cmd = new SqliteCommand("SELECT DISTINCT Room FROM Students WHERE Level=@lv AND Room != '' ORDER BY CAST(Room AS INTEGER), Room", conn);
                cmd.Parameters.AddWithValue("@lv", lvl);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    string rm = r[0]?.ToString() ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(rm)) CmbRoom.Items.Add(rm);
                }
            }
            catch { }

            if (CmbRoom.Items.Count == 0)
            {
                CmbRoom.Items.Add("1");
            }
            if (!string.IsNullOrWhiteSpace(prevRoom) && CmbRoom.Items.Contains(prevRoom))
            {
                CmbRoom.SelectedItem = prevRoom;
            }
            else
            {
                CmbRoom.SelectedIndex = 0;
            }
        }

        private void CmbLevel_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing) return;
            RefreshRoomsForLevel();
            LoadRoomData();
        }

        private void BtnLoadRoom_Click(object sender, RoutedEventArgs e) => LoadRoomData();

        private void LoadRoomData()
        {
            string sem = ActiveSemester;
            string yr = ActiveYear;
            string lvl = ActiveLevel;
            string rm = ActiveRoom;
            string roomTitle = string.IsNullOrWhiteSpace(rm) ? lvl : $"{lvl}/{rm}";

            _registered = new List<CourseRegistrationModel>();
            int stuCount = 0;

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();

                using (var sc = new SqliteCommand("SELECT COUNT(*) FROM Students WHERE Level=@lv AND (@rm='' OR Room=@rm)", conn))
                {
                    sc.Parameters.AddWithValue("@lv", lvl);
                    sc.Parameters.AddWithValue("@rm", rm);
                    stuCount = Convert.ToInt32(sc.ExecuteScalar() ?? 0);
                }

                string sql = @"
                    SELECT r.Id, r.Semester, r.AcademicYear, r.ClassLevel, r.Room,
                           r.SubjectCode, r.SubjectName, r.GroupId,
                           COALESCE(NULLIF(r.GroupName,''), g.GroupName, 'ไม่ระบุกลุ่มสาระฯ') AS GName,
                           r.SubjectType, r.Credits, r.TeacherCode, r.TeacherName, r.Classroom, r.CreatedAt
                    FROM CourseRegistrations r
                    LEFT JOIN SubjectGroups g ON g.Id = r.GroupId
                    WHERE r.Semester=@s AND r.AcademicYear=@y AND r.ClassLevel=@lv AND r.Room=@rm
                    ORDER BY COALESCE(g.SortOrder, 999) ASC, r.SubjectCode ASC";
                using var cmd = new SqliteCommand(sql, conn);
                cmd.Parameters.AddWithValue("@s", sem);
                cmd.Parameters.AddWithValue("@y", yr);
                cmd.Parameters.AddWithValue("@lv", lvl);
                cmd.Parameters.AddWithValue("@rm", rm);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    _registered.Add(new CourseRegistrationModel
                    {
                        Id = Convert.ToInt32(r["Id"]),
                        Semester = r["Semester"]?.ToString() ?? sem,
                        AcademicYear = r["AcademicYear"]?.ToString() ?? yr,
                        ClassLevel = r["ClassLevel"]?.ToString() ?? lvl,
                        Room = r["Room"]?.ToString() ?? rm,
                        SubjectCode = r["SubjectCode"]?.ToString() ?? string.Empty,
                        SubjectName = r["SubjectName"]?.ToString() ?? string.Empty,
                        GroupId = Convert.ToInt32(r["GroupId"]),
                        GroupName = r["GName"]?.ToString() ?? "ไม่ระบุกลุ่มสาระฯ",
                        SubjectType = r["SubjectType"]?.ToString() ?? "พื้นฐาน",
                        Credits = Convert.ToDouble(r["Credits"]),
                        TeacherCode = r["TeacherCode"]?.ToString() ?? string.Empty,
                        TeacherName = r["TeacherName"]?.ToString() ?? string.Empty,
                        Classroom = r["Classroom"]?.ToString() ?? string.Empty,
                        CreatedAt = r["CreatedAt"]?.ToString() ?? string.Empty
                    });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("โหลดข้อมูลลงทะเบียนเรียนไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }

            DgRegistered.ItemsSource = _registered;
            double totalCredits = _registered.Sum(x => x.Credits);
            TxtRegHeader.Text = $"รายวิชาที่ลงทะเบียนเรียนแล้ว ชั้น {roomTitle} (ภาคเรียนที่ {sem}/{yr})";
            TxtRoomSummary.Text = $"ชั้น {roomTitle} (ภาคเรียน {sem}/{yr})  ·  ลงทะเบียนแล้ว {_registered.Count} รายวิชา  ·  รวม {totalCredits:0.0} หน่วยกิต  ·  นักเรียนในห้อง {stuCount} คน";
            TxtSelectedReg.Text = "คลิกเลือกรายวิชาในตารางด้านบนเพื่อแก้ไขหรือถอนออก";
            TxtEditCredits.Clear();
            TxtEditClassroom.Clear();
            CmbEditTeacher.SelectedIndex = 0;

            LoadCandidateSubjects();
        }

        private void FilterCandidates_Changed(object sender, RoutedEventArgs e)
        {
            if (!_isInitializing) LoadCandidateSubjects();
        }

        private void LoadCandidateSubjects()
        {
            _candidates.Clear();
            var registeredCodes = new HashSet<string>(_registered.Select(x => x.SubjectCode), StringComparer.OrdinalIgnoreCase);
            int filterGid = (CmbAddGroup.SelectedItem as SubjectGroupModel)?.Id ?? 0;
            bool sameLevelOnly = ChkSameLevelOnly.IsChecked == true;
            string lvl = ActiveLevel;
            string defaultRoom = TxtDefaultClassroom.Text.Trim();

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                string sql = @"
                    SELECT s.SubjectCode, s.SubjectName, s.Level,
                           COALESCE(s.GroupId, 0) AS GroupId,
                           COALESCE(g.GroupName, 'ไม่ระบุกลุ่มสาระฯ') AS GroupName,
                           COALESCE(s.SubjectType, 'พื้นฐาน') AS SubjectType,
                           COALESCE(s.Credits, 1.0) AS Credits
                    FROM Subjects s
                    LEFT JOIN SubjectGroups g ON g.Id = s.GroupId
                    WHERE (@gid = 0 OR COALESCE(s.GroupId, 0) = @gid)
                      AND (@sameLv = 0 OR s.Level = @lv)
                    ORDER BY COALESCE(g.SortOrder, 999) ASC, s.SubjectCode ASC";
                using var cmd = new SqliteCommand(sql, conn);
                cmd.Parameters.AddWithValue("@gid", filterGid);
                cmd.Parameters.AddWithValue("@sameLv", sameLevelOnly ? 1 : 0);
                cmd.Parameters.AddWithValue("@lv", lvl);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    string sc = r["SubjectCode"]?.ToString() ?? string.Empty;
                    if (registeredCodes.Contains(sc)) continue;

                    _candidates.Add(new CandidateSubjectRow
                    {
                        GroupId = Convert.ToInt32(r["GroupId"]),
                        GroupName = r["GroupName"]?.ToString() ?? "ไม่ระบุกลุ่มสาระฯ",
                        SubjectCode = sc,
                        SubjectName = r["SubjectName"]?.ToString() ?? string.Empty,
                        Level = r["Level"]?.ToString() ?? string.Empty,
                        SubjectType = r["SubjectType"]?.ToString() ?? "พื้นฐาน",
                        CreditsText = Convert.ToDouble(r["Credits"]).ToString("0.0", CultureInfo.InvariantCulture),
                        AvailableTeachers = _teachers,
                        SelectedTeacher = _teachers[0],
                        Classroom = defaultRoom
                    });
                }
            }
            catch { }
        }

        private void DgRegistered_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DgRegistered.SelectedItem is CourseRegistrationModel item)
            {
                TxtSelectedReg.Text = $"กำลังแก้ไข: {item.SubjectCode} {item.SubjectName}";
                TxtEditCredits.Text = item.Credits.ToString("0.0", CultureInfo.InvariantCulture);
                TxtEditClassroom.Text = item.Classroom;
                var matchT = _teachers.FirstOrDefault(t => string.Equals(t.Code, item.TeacherCode, StringComparison.OrdinalIgnoreCase))
                    ?? _teachers[0];
                CmbEditTeacher.SelectedItem = matchT;
            }
        }

        private void BtnUpdateReg_Click(object sender, RoutedEventArgs e)
        {
            if (DgRegistered.SelectedItem is not CourseRegistrationModel item)
            {
                MessageBox.Show("กรุณาคลิกเลือกรายวิชาที่ลงทะเบียนแล้วด้านบนก่อนครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var tOpt = CmbEditTeacher.SelectedItem as TeacherOption;
            string tCode = tOpt?.Code ?? string.Empty;
            string tName = tOpt != null && !string.IsNullOrEmpty(tOpt.Code) ? tOpt.Name : string.Empty;
            if (!double.TryParse(TxtEditCredits.Text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double credits) || credits < 0)
            {
                credits = item.Credits;
            }
            string classroom = TxtEditClassroom.Text.Trim();

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                using var cmd = new SqliteCommand(
                    "UPDATE CourseRegistrations SET TeacherCode=@tc, TeacherName=@tn, Credits=@cr, Classroom=@cl WHERE Id=@id;", conn);
                cmd.Parameters.AddWithValue("@tc", tCode);
                cmd.Parameters.AddWithValue("@tn", tName);
                cmd.Parameters.AddWithValue("@cr", credits);
                cmd.Parameters.AddWithValue("@cl", classroom);
                cmd.Parameters.AddWithValue("@id", item.Id);
                cmd.ExecuteNonQuery();

                LoadRoomData();
            }
            catch (Exception ex)
            {
                MessageBox.Show("อัปเดตไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnDeleteReg_Click(object sender, RoutedEventArgs e)
        {
            if (DgRegistered.SelectedItem is not CourseRegistrationModel item)
            {
                MessageBox.Show("กรุณาคลิกเลือกรายวิชาที่ต้องการถอนออกจากห้องนี้ก่อนครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var ask = MessageBox.Show(
                $"ต้องการถอนรายวิชา '{item.SubjectCode} — {item.SubjectName}' ออกจากห้อง {item.ClassLevel}/{item.Room} ใช่หรือไม่?",
                "ยืนยันการถอนรายวิชา", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (ask != MessageBoxResult.Yes) return;

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                using var cmd = new SqliteCommand("DELETE FROM CourseRegistrations WHERE Id=@id;", conn);
                cmd.Parameters.AddWithValue("@id", item.Id);
                cmd.ExecuteNonQuery();
                LoadRoomData();
            }
            catch (Exception ex)
            {
                MessageBox.Show("ถอนรายวิชาไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnSelectAllCandidates_Click(object sender, RoutedEventArgs e)
        {
            foreach (var c in _candidates) c.IsSelected = true;
        }

        private void BtnClearAllCandidates_Click(object sender, RoutedEventArgs e)
        {
            foreach (var c in _candidates) c.IsSelected = false;
        }

        private void BtnBatchRegister_Click(object sender, RoutedEventArgs e)
        {
            var picked = _candidates.Where(c => c.IsSelected).ToList();
            if (picked.Count == 0)
            {
                MessageBox.Show("กรุณาติ๊กเลือกรายวิชาที่ต้องการลงทะเบียนอย่างน้อย 1 รายวิชาก่อนครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string sem = ActiveSemester;
            string yr = ActiveYear;
            string lvl = ActiveLevel;
            string rm = ActiveRoom;
            if (string.IsNullOrWhiteSpace(lvl))
            {
                MessageBox.Show("กรุณาระบุระดับชั้นก่อนลงทะเบียนเรียน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            string fallbackRoom = TxtDefaultClassroom.Text.Trim();
            int added = 0;

            try
            {
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();
                using var tx = conn.BeginTransaction();
                foreach (var c in picked)
                {
                    if (!double.TryParse((c.CreditsText ?? "1.0").Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double credits) || credits < 0)
                    {
                        credits = 1.0;
                    }
                    string tCode = c.SelectedTeacher?.Code ?? string.Empty;
                    string tName = c.SelectedTeacher != null && !string.IsNullOrEmpty(tCode) ? c.SelectedTeacher.Name : string.Empty;
                    string classroom = string.IsNullOrWhiteSpace(c.Classroom) ? fallbackRoom : c.Classroom.Trim();

                    using var cmd = new SqliteCommand(@"
                        INSERT INTO CourseRegistrations
                            (Semester, AcademicYear, ClassLevel, Room, SubjectCode, SubjectName, GroupId, GroupName, SubjectType, Credits, TeacherCode, TeacherName, Classroom, CreatedAt)
                        VALUES (@s,@y,@lv,@rm,@sc,@sn,@gid,@gn,@st,@cr,@tc,@tn,@cl,@dt)
                        ON CONFLICT(Semester, AcademicYear, ClassLevel, Room, SubjectCode) DO UPDATE SET
                            SubjectName = excluded.SubjectName,
                            GroupId = excluded.GroupId,
                            GroupName = excluded.GroupName,
                            SubjectType = excluded.SubjectType,
                            Credits = excluded.Credits,
                            TeacherCode = excluded.TeacherCode,
                            TeacherName = excluded.TeacherName,
                            Classroom = excluded.Classroom;", conn, tx);
                    cmd.Parameters.AddWithValue("@s", sem);
                    cmd.Parameters.AddWithValue("@y", yr);
                    cmd.Parameters.AddWithValue("@lv", lvl);
                    cmd.Parameters.AddWithValue("@rm", rm);
                    cmd.Parameters.AddWithValue("@sc", c.SubjectCode);
                    cmd.Parameters.AddWithValue("@sn", c.SubjectName);
                    cmd.Parameters.AddWithValue("@gid", c.GroupId);
                    cmd.Parameters.AddWithValue("@gn", c.GroupName);
                    cmd.Parameters.AddWithValue("@st", c.SubjectType);
                    cmd.Parameters.AddWithValue("@cr", credits);
                    cmd.Parameters.AddWithValue("@tc", tCode);
                    cmd.Parameters.AddWithValue("@tn", tName);
                    cmd.Parameters.AddWithValue("@cl", classroom);
                    cmd.Parameters.AddWithValue("@dt", now);
                    cmd.ExecuteNonQuery();
                    added++;
                }
                tx.Commit();

                LoadRoomData();
                MessageBox.Show($"ลงทะเบียนเรียนให้ชั้น {lvl}/{rm} สำเร็จ {added} รายวิชา", "ลงทะเบียนสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("ลงทะเบียนเรียนไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnToggleCopy_Click(object sender, RoutedEventArgs e)
        {
            PanelCopy.Visibility = PanelCopy.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        }

        private void BtnDoCopy_Click(object sender, RoutedEventArgs e)
        {
            string srcSem = TxtCopySem.Text.Trim();
            string srcYear = TxtCopyYear.Text.Trim();
            string srcLvl = (CmbCopyLevel.Text ?? string.Empty).Trim();
            string srcRm = TxtCopyRoom.Text.Trim();

            string dstSem = ActiveSemester;
            string dstYear = ActiveYear;
            string dstLvl = ActiveLevel;
            string dstRm = ActiveRoom;

            if (srcSem == dstSem && srcYear == dstYear && srcLvl == dstLvl && srcRm == dstRm)
            {
                MessageBox.Show("ห้องต้นทางและห้องปลายทางเป็นห้องเดียวกันครับ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                int copied = 0;
                string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                using var conn = new SqliteConnection($"Data Source={_dbPath}");
                conn.Open();

                var srcRows = new List<CourseRegistrationModel>();
                using (var sel = new SqliteCommand(
                    "SELECT SubjectCode, SubjectName, GroupId, GroupName, SubjectType, Credits, TeacherCode, TeacherName, Classroom FROM CourseRegistrations WHERE Semester=@s AND AcademicYear=@y AND ClassLevel=@lv AND Room=@rm",
                    conn))
                {
                    sel.Parameters.AddWithValue("@s", srcSem);
                    sel.Parameters.AddWithValue("@y", srcYear);
                    sel.Parameters.AddWithValue("@lv", srcLvl);
                    sel.Parameters.AddWithValue("@rm", srcRm);
                    using var r = sel.ExecuteReader();
                    while (r.Read())
                    {
                        srcRows.Add(new CourseRegistrationModel
                        {
                            SubjectCode = r["SubjectCode"]?.ToString() ?? string.Empty,
                            SubjectName = r["SubjectName"]?.ToString() ?? string.Empty,
                            GroupId = Convert.ToInt32(r["GroupId"]),
                            GroupName = r["GroupName"]?.ToString() ?? string.Empty,
                            SubjectType = r["SubjectType"]?.ToString() ?? "พื้นฐาน",
                            Credits = Convert.ToDouble(r["Credits"]),
                            TeacherCode = r["TeacherCode"]?.ToString() ?? string.Empty,
                            TeacherName = r["TeacherName"]?.ToString() ?? string.Empty,
                            Classroom = r["Classroom"]?.ToString() ?? string.Empty
                        });
                    }
                }

                if (srcRows.Count == 0)
                {
                    MessageBox.Show($"ไม่พบรายวิชาที่ลงทะเบียนไว้ในห้องต้นทาง {srcLvl}/{srcRm} (ภาคเรียน {srcSem}/{srcYear})", "ไม่พบข้อมูลต้นทาง", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                using var tx = conn.BeginTransaction();
                foreach (var it in srcRows)
                {
                    using var ins = new SqliteCommand(@"
                        INSERT OR IGNORE INTO CourseRegistrations
                            (Semester, AcademicYear, ClassLevel, Room, SubjectCode, SubjectName, GroupId, GroupName, SubjectType, Credits, TeacherCode, TeacherName, Classroom, CreatedAt)
                        VALUES (@s,@y,@lv,@rm,@sc,@sn,@gid,@gn,@st,@cr,@tc,@tn,@cl,@dt);", conn, tx);
                    ins.Parameters.AddWithValue("@s", dstSem);
                    ins.Parameters.AddWithValue("@y", dstYear);
                    ins.Parameters.AddWithValue("@lv", dstLvl);
                    ins.Parameters.AddWithValue("@rm", dstRm);
                    ins.Parameters.AddWithValue("@sc", it.SubjectCode);
                    ins.Parameters.AddWithValue("@sn", it.SubjectName);
                    ins.Parameters.AddWithValue("@gid", it.GroupId);
                    ins.Parameters.AddWithValue("@gn", it.GroupName);
                    ins.Parameters.AddWithValue("@st", it.SubjectType);
                    ins.Parameters.AddWithValue("@cr", it.Credits);
                    ins.Parameters.AddWithValue("@tc", it.TeacherCode);
                    ins.Parameters.AddWithValue("@tn", it.TeacherName);
                    ins.Parameters.AddWithValue("@cl", it.Classroom);
                    ins.Parameters.AddWithValue("@dt", now);
                    copied += ins.ExecuteNonQuery();
                }
                tx.Commit();

                PanelCopy.Visibility = Visibility.Collapsed;
                LoadRoomData();
                MessageBox.Show($"คัดลอกรายวิชาจากห้อง {srcLvl}/{srcRm} มายังห้อง {dstLvl}/{dstRm} สำเร็จ {copied} รายวิชาใหม่", "คัดลอกสำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("คัดลอกไม่สำเร็จ: " + ex.Message, "ข้อผิดพลาด", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            string lvl = ActiveLevel;
            string rm = ActiveRoom;
            var doc = AcademicPrintService.BuildCourseRegistrationDocument(_dbPath, ActiveSemester, ActiveYear, lvl, rm);
            var win = new PrintPreviewWindow(doc, $"ใบลงทะเบียนเรียนชั้น {lvl}/{rm}", isLandscape: false)
            {
                Owner = Window.GetWindow(this)
            };
            win.ShowDialog();
        }
    }
}
