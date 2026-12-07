using StudentTest.Services;

namespace StudentTest.Models
{
    public class TeacherModel
    {
        public string TeacherId { get; set; } = string.Empty; // TeacherCode สำหรับใช้ล็อกอิน (เช่น T001)
        public string TeacherName { get; set; } = string.Empty; // ชื่อ-นามสกุล
        public string Password { get; set; } = string.Empty; // รหัสผ่าน (Hash)

        public string PasswordDisplay => PasswordHasher.IsHashed(Password)
            ? "•••••••• (เข้ารหัสแล้ว)"
            : (string.IsNullOrEmpty(Password) ? "ยังไม่ตั้งค่า" : "••••••••");
    }
}