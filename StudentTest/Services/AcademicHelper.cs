using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Data.Sqlite;

namespace StudentTest.Services
{
    public class TimetableConfig
    {
        [JsonPropertyName("periods")]
        public Dictionary<string, string[]> Periods { get; set; } = new();

        [JsonPropertyName("lunch_after")]
        public int LunchAfter { get; set; } = 3;

        [JsonPropertyName("lunch_start")]
        public string LunchStart { get; set; } = "11:30";

        [JsonPropertyName("lunch_end")]
        public string LunchEnd { get; set; } = "12:30";

        [JsonPropertyName("lunch_label")]
        public string LunchLabel { get; set; } = "พักกลางวัน";

        public static TimetableConfig CreateDefault()
        {
            return new TimetableConfig
            {
                Periods = new Dictionary<string, string[]>
                {
                    ["1"] = new[] { "09:00", "09:50" },
                    ["2"] = new[] { "09:50", "10:40" },
                    ["3"] = new[] { "10:40", "11:30" },
                    ["4"] = new[] { "12:30", "13:20" },
                    ["5"] = new[] { "13:20", "14:10" },
                    ["6"] = new[] { "14:10", "15:00" },
                    ["7"] = new[] { "15:00", "15:50" },
                    ["8"] = new[] { "15:50", "16:40" },
                },
                LunchAfter = 3,
                LunchStart = "11:30",
                LunchEnd = "12:30",
                LunchLabel = "พักกลางวัน"
            };
        }

        public List<(int No, string Start, string End)> GetOrderedPeriods()
        {
            var result = new List<(int No, string Start, string End)>();
            for (int i = 1; i <= 12; i++)
            {
                if (Periods.TryGetValue(i.ToString(), out var pair) && pair != null && pair.Length >= 2)
                {
                    result.Add((i, pair[0] ?? "09:00", pair[1] ?? "09:50"));
                }
            }
            if (result.Count == 0)
            {
                return CreateDefault().GetOrderedPeriods();
            }
            return result;
        }
    }

    public class SchoolHeaderInfo
    {
        public string SchoolName { get; set; } = "สถานศึกษา";
        public ImageSource? SchoolLogo { get; set; }
        public string SignerName { get; set; } = string.Empty;
        public string SignerTitle { get; set; } = "หัวหน้ากลุ่มบริหารงานวิชาการ";
        public string DirectorName { get; set; } = string.Empty;
        public string DirectorTitle { get; set; } = "ผู้อำนวยการสถานศึกษา";
    }

    public static class AcademicHelper
    {
        private static readonly string[] ThaiMonths =
        {
            "", "มกราคม", "กุมภาพันธ์", "มีนาคม", "เมษายน", "พฤษภาคม", "มิถุนายน",
            "กรกฎาคม", "สิงหาคม", "กันยายน", "ตุลาคม", "พฤศจิกายน", "ธันวาคม"
        };

        private static readonly string[] ThaiDays =
        {
            "อาทิตย์", "จันทร์", "อังคาร", "พุธ", "พฤหัสบดี", "ศุกร์", "เสาร์"
        };

        public static string ThaiWeekdayName(int dayOfWeek1To5) => dayOfWeek1To5 switch
        {
            1 => "จันทร์",
            2 => "อังคาร",
            3 => "พุธ",
            4 => "พฤหัสบดี",
            5 => "ศุกร์",
            6 => "เสาร์",
            7 => "อาทิตย์",
            _ => "-"
        };

        public static string ComputeThaiGrade(double totalScore, string? specialStatus = null)
        {
            string sp = (specialStatus ?? string.Empty).Trim();
            if (sp == "ร" || sp == "มส." || sp == "มส")
            {
                return sp == "มส" ? "มส." : sp;
            }
            double sc = Math.Round(totalScore, 2);
            if (sc >= 80.0) return "4";
            if (sc >= 75.0) return "3.5";
            if (sc >= 70.0) return "3";
            if (sc >= 65.0) return "2.5";
            if (sc >= 60.0) return "2";
            if (sc >= 55.0) return "1.5";
            if (sc >= 50.0) return "1";
            return "0";
        }

        public static string FormatThaiDate(DateTime dt)
        {
            int buddhistYear = dt.Year + 543;
            return $"{dt.Day} {ThaiMonths[dt.Month]} พ.ศ. {buddhistYear}";
        }

        public static string FormatThaiDateWeekday(string? ymd)
        {
            if (string.IsNullOrWhiteSpace(ymd)) return "-";
            if (DateTime.TryParseExact(ymd.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
                || DateTime.TryParse(ymd.Trim(), out dt))
            {
                return $"วัน{ThaiDays[(int)dt.DayOfWeek]}ที่ {dt.Day} {ThaiMonths[dt.Month]} พ.ศ. {dt.Year + 543}";
            }
            return ymd;
        }

        public static string FormatThaiNowFull()
        {
            var now = DateTime.Now;
            return $"{FormatThaiDate(now)} เวลา {now:HH:mm:ss} น.";
        }

        public static string GetSetting(string dbPath, string key, string defaultValue = "")
        {
            try
            {
                using var conn = new SqliteConnection($"Data Source={dbPath}");
                conn.Open();
                using var cmd = new SqliteCommand("SELECT SettingValue FROM PortalSettings WHERE SettingKey = @k LIMIT 1", conn);
                cmd.Parameters.AddWithValue("@k", key);
                var val = cmd.ExecuteScalar()?.ToString();
                return string.IsNullOrEmpty(val) ? defaultValue : val;
            }
            catch
            {
                return defaultValue;
            }
        }

        public static void SetSetting(string dbPath, string key, string value)
        {
            using var conn = new SqliteConnection($"Data Source={dbPath}");
            conn.Open();
            SchoolDatabaseService.EnsureSchema(conn);
            using var cmd = new SqliteCommand(
                "INSERT INTO PortalSettings (SettingKey, SettingValue) VALUES (@k, @v) ON CONFLICT(SettingKey) DO UPDATE SET SettingValue = excluded.SettingValue;",
                conn);
            cmd.Parameters.AddWithValue("@k", key);
            cmd.Parameters.AddWithValue("@v", value ?? string.Empty);
            cmd.ExecuteNonQuery();
        }

        public static TimetableConfig GetTimetableConfig(string dbPath)
        {
            string raw = GetSetting(dbPath, "TimetableConfig", string.Empty);
            if (!string.IsNullOrWhiteSpace(raw))
            {
                try
                {
                    var cfg = JsonSerializer.Deserialize<TimetableConfig>(raw);
                    if (cfg != null && cfg.Periods != null && cfg.Periods.Count > 0)
                    {
                        if (string.IsNullOrWhiteSpace(cfg.LunchLabel)) cfg.LunchLabel = "พักกลางวัน";
                        return cfg;
                    }
                }
                catch { }
            }
            return TimetableConfig.CreateDefault();
        }

        public static void SaveTimetableConfig(string dbPath, TimetableConfig config)
        {
            string json = JsonSerializer.Serialize(config);
            SetSetting(dbPath, "TimetableConfig", json);
        }

        public static (string Semester, string AcademicYear) GetCurrentAcademicTerm(string dbPath)
        {
            try
            {
                using var conn = new SqliteConnection($"Data Source={dbPath}");
                conn.Open();
                using var cmd = new SqliteCommand("SELECT Semester, AcademicYear FROM ExamProjects ORDER BY AcademicYear DESC, Semester DESC, ProjectId DESC LIMIT 1", conn);
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    string sem = r["Semester"]?.ToString() ?? "1";
                    string yr = r["AcademicYear"]?.ToString() ?? (DateTime.Now.Year + 543).ToString();
                    if (!string.IsNullOrWhiteSpace(yr))
                        return (string.IsNullOrWhiteSpace(sem) ? "1" : sem, yr);
                }
            }
            catch { }
            return ("1", (DateTime.Now.Year + 543).ToString());
        }

        public static SchoolHeaderInfo GetSchoolHeaderInfo(string dbPath)
        {
            var info = new SchoolHeaderInfo
            {
                SignerName = GetSetting(dbPath, "SignerName", string.Empty),
                SignerTitle = GetSetting(dbPath, "SignerTitle", "หัวหน้ากลุ่มบริหารงานวิชาการ"),
                DirectorName = GetSetting(dbPath, "DirectorName", string.Empty),
                DirectorTitle = GetSetting(dbPath, "DirectorTitle", "ผู้อำนวยการสถานศึกษา"),
            };

            try
            {
                using var conn = new SqliteConnection($"Data Source={dbPath}");
                conn.Open();
                using var cmd = new SqliteCommand("SELECT SchoolName, SchoolLogo FROM MasterSchoolInfo LIMIT 1", conn);
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    string name = r["SchoolName"]?.ToString() ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(name)) info.SchoolName = name;

                    if (r["SchoolLogo"] != DBNull.Value)
                    {
                        byte[] bytes = (byte[])r["SchoolLogo"];
                        if (bytes.Length > 0)
                        {
                            using var ms = new MemoryStream(bytes);
                            var bmp = new BitmapImage();
                            bmp.BeginInit();
                            bmp.CacheOption = BitmapCacheOption.OnLoad;
                            bmp.StreamSource = ms;
                            bmp.EndInit();
                            bmp.Freeze();
                            info.SchoolLogo = bmp;
                        }
                    }
                }
            }
            catch { }
            return info;
        }

        public static (string Action, string Target) SuggestNextThaiLevel(string currentLevel, string gradYear, HashSet<string> allExistingLevels)
        {
            string lv = (currentLevel ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(lv) || lv.StartsWith("จบ") || lv.StartsWith("ศิษย์เก่า"))
                return ("keep", lv);

            bool hasP1 = allExistingLevels.Contains("ป.1");
            bool hasM1 = allExistingLevels.Contains("ม.1");
            bool hasM4 = allExistingLevels.Contains("ม.4");

            return lv switch
            {
                "อ.1" => ("promote", "อ.2"),
                "อ.2" => ("promote", "อ.3"),
                "อ.3" => hasP1 ? ("promote", "ป.1") : ("graduate", $"จบ อ.3 (ศิษย์เก่า {gradYear})"),
                "ป.1" => ("promote", "ป.2"),
                "ป.2" => ("promote", "ป.3"),
                "ป.3" => ("promote", "ป.4"),
                "ป.4" => ("promote", "ป.5"),
                "ป.5" => ("promote", "ป.6"),
                "ป.6" => hasM1 ? ("promote", "ม.1") : ("graduate", $"จบ ป.6 (ศิษย์เก่า {gradYear})"),
                "ม.1" => ("promote", "ม.2"),
                "ม.2" => ("promote", "ม.3"),
                "ม.3" => hasM4 ? ("promote", "ม.4") : ("graduate", $"จบ ม.3 (ศิษย์เก่า {gradYear})"),
                "ม.4" => ("promote", "ม.5"),
                "ม.5" => ("promote", "ม.6"),
                "ม.6" => ("graduate", $"จบ ม.6 (ศิษย์เก่า {gradYear})"),
                "ปวช.1" => ("promote", "ปวช.2"),
                "ปวช.2" => ("promote", "ปวช.3"),
                "ปวช.3" => ("graduate", $"จบ ปวช.3 (ศิษย์เก่า {gradYear})"),
                "ปวส.1" => ("promote", "ปวส.2"),
                "ปวส.2" => ("graduate", $"จบ ปวส.2 (ศิษย์เก่า {gradYear})"),
                _ => ("keep", lv)
            };
        }
    }
}

