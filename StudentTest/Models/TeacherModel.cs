namespace StudentTest.Models
{
    public class TeacherModel
    {
        public string TeacherId { get; set; } // ใช้เป็น Username ตอนล็อกอิน (เช่น รหัสประจำตัวครู)
        public string TeacherName { get; set; } // ชื่อ-นามสกุล
        public string Password { get; set; } // รหัสผ่านสำหรับเข้าสู่ระบบ
    }
}