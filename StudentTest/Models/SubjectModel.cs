namespace StudentTest.Models
{
    public class SubjectGroupModel
    {
        public int Id { get; set; }
        public string GroupCode { get; set; } = string.Empty;
        public string GroupName { get; set; } = string.Empty;
        public int SortOrder { get; set; }
        public int SubjectCount { get; set; }
        public string DisplayText => string.IsNullOrWhiteSpace(GroupCode) ? GroupName : $"{GroupCode} — {GroupName}";
        public override string ToString() => DisplayText;
    }

    public class SubjectModel
    {
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string Level { get; set; } = string.Empty;
        public int GroupId { get; set; }
        public string GroupName { get; set; } = string.Empty;
        public string SubjectType { get; set; } = "พื้นฐาน";
        public double Credits { get; set; } = 1.0;
        public string CreditsDisplay => Credits.ToString("0.0");
    }

    public class CourseRegistrationModel
    {
        public int Id { get; set; }
        public string Semester { get; set; } = "1";
        public string AcademicYear { get; set; } = string.Empty;
        public string ClassLevel { get; set; } = string.Empty;
        public string Room { get; set; } = string.Empty;
        public string SubjectCode { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public int GroupId { get; set; }
        public string GroupName { get; set; } = string.Empty;
        public string SubjectType { get; set; } = "พื้นฐาน";
        public double Credits { get; set; } = 1.0;
        public string TeacherCode { get; set; } = string.Empty;
        public string TeacherName { get; set; } = string.Empty;
        public string Classroom { get; set; } = string.Empty;
        public string CreatedAt { get; set; } = string.Empty;
        public string CreditsDisplay => Credits.ToString("0.0");
    }
}
