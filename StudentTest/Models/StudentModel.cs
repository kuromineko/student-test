namespace StudentTest.Models
{
    public class StudentModel
    {
        public string CitizenId { get; set; } = string.Empty;
        public string StudentId { get; set; } = string.Empty; // รหัสนักเรียนประจำตัว
        public string StudentName { get; set; } = string.Empty; // ชื่อ-นามสกุล
        public string Level { get; set; } = string.Empty; // ระดับชั้น (เช่น ม.1, ปวช.1)
        public string Room { get; set; } = string.Empty; // ห้อง (เช่น 1, 2, 3 หรือ 1/1)
    }
}