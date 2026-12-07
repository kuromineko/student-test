namespace StudentTest.Models
{
    public class StudentModel
    {
        public string CitizenId { get; set; }
        public string StudentId { get; set; } // รหัสนักเรียนประจำตัว
        public string StudentName { get; set; } // ชื่อ-นามสกุล
        public string Level { get; set; } // ระดับชั้น (เช่น ม.1, ปวช.1)
        public string Room { get; set; } // ห้อง (เช่น 1, 2, 3 หรือ 1/1)
    }
}