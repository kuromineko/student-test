# นโยบายด้านความปลอดภัย (Security Policy)

**StudentTest (Windows Desktop)** — [ภาษาไทย](#ภาษาไทย) | [English](#english)

---

## ภาษาไทย

### เวอร์ชันที่ได้รับการดูแลด้านความปลอดภัย

| เวอร์ชัน | สถานะการสนับสนุน |
| :--- | :--- |
| `2.0.x` (ล่าสุด) | รองรับและอัปเดตแพตช์ความปลอดภัย |
| `1.0.x` | แนะนำให้อัปเกรดเป็น `2.0.x` |

### วิธีรายงานช่องโหว่ด้านความปลอดภัยอย่างรับผิดชอบ

เนื่องจาก **StudentTest** จัดการไฟล์ฐานข้อมูล `.STDB` ของสถานศึกษา ข้อมูลนักเรียน รหัสผ่านครู ข้อสอบ และระบบรับภาพผ่านเครือข่าย LAN **กรุณาอย่ารายงานช่องโหว่ด้านความปลอดภัยผ่าน GitHub Issues สาธารณะ**

หากพบช่องโหว่ด้านความปลอดภัย กรุณารายงานเป็นการส่วนตัวผ่าน:

- **GitHub Private Security Advisories:**  
  [รายงานช่องโหว่แบบส่วนตัว (New Security Advisory)](https://github.com/kuromineko/student-test/security/advisories/new)

กรุณาระบุข้อมูลต่อไปนี้เท่าที่ทำได้:

1. ประเภทของช่องโหว่และผลกระทบที่อาจเกิดขึ้น
2. เวอร์ชันของโปรแกรม (เช่น `v2.0.1`) และเวอร์ชัน Windows
3. ขั้นตอนการทำซ้ำ (Steps to Reproduce) หรือ Proof of Concept (ห้ามแนบไฟล์ `.STDB` ที่มีข้อมูลจริงของสถานศึกษา)
4. ข้อเสนอแนะในการแก้ไข (ถ้ามี)

### ระยะเวลาการตอบกลับและแก้ไข

- **ยืนยันการรับรายงาน:** ภายใน **72 ชั่วโมง**
- **ประเมินความรุนแรงและวางแผนแก้ไข:** ภายใน **7 วันทำการ**
- **ออกแพตช์และประกาศเผยแพร่อย่างประสานงาน (Coordinated Disclosure):** พร้อมสร้างไฟล์ `SHA256SUMS.txt` ใหม่บนหน้า Releases

### ขอบเขตความปลอดภัยที่โครงการให้ความสำคัญ

- การเก็บรักษารหัสผ่านและการยืนยันตัวตน (PBKDF2-SHA256 password hashing)
- การแยกชั้นความปลอดภัยของไฟล์ `.STDB` ทั้ง 3 ระดับ (ฐานข้อมูลหลักโรงเรียน / ไฟล์ประจำตัวครู / ไฟล์ Web-Export ปลอดข้อมูลลับ)
- ความปลอดภัยด้าน PDPA ในการส่งออก Web-Export `.STDB` (ต้องไม่หลุดเลขบัตร ปชช. ตัวจริง, บัญชีผู้ดูแล, ข้อสอบ หรือเฉลย)
- ความปลอดภัยของเซิร์ฟเวอร์รับภาพผ่าน Wi-Fi LAN สำหรับสแกนกระดาษคำตอบจากมือถือ (`TeacherGradingWindow`)
- ช่องโหว่จากการนำเข้าไฟล์ Excel (`.xlsx`), ไฟล์ภาพ OMR หรือไฟล์ `.STDB` ที่อาจถูกดัดแปลง (SQL Injection, Path Traversal, Crash/DoS)
- ความถูกต้องของไฟล์ติดตั้ง (Integrity Verification ผ่าน `SHA256SUMS.txt` ในแต่ละ Release)

### ข้อแนะนำด้านความปลอดภัยสำหรับผู้ใช้งานในสถานศึกษา

1. **ดาวน์โหลดจาก GitHub Releases ทางการเท่านั้น** และตรวจสอบค่าแฮช SHA-256 กับไฟล์ `SHA256SUMS.txt` ก่อนใช้งาน
2. **เก็บไฟล์ `.STDB` หลักไว้เฉพาะเครื่องฝ่ายวิชาการ:** เมื่อต้องส่งให้ครูผู้สอน ให้ใช้ฟังก์ชันส่งออกไฟล์ประจำตัวครู และเมื่ออัปโหลดขึ้นเว็บให้ใช้เฉพาะ **Web-Export `.STDB`** เท่านั้น
3. **ใช้งานโหมดสแกนผ่านมือถือเฉพาะบนเครือข่าย Wi-Fi ภายในที่เชื่อถือได้** และปิดหน้าต่างตรวจข้อสอบเมื่อใช้งานเสร็จ
4. **สำรองไฟล์ `.STDB` สม่ำเสมอ** ผ่านเมนู `สำรองและกู้คืนข้อมูล` และเก็บไว้ในอุปกรณ์ที่จำกัดสิทธิ์เข้าถึง

---

## English

### Supported Versions

| Version | Supported |
| :--- | :--- |
| `2.0.x` (Latest) | Supported with security updates |
| `1.0.x` | Upgrade to `2.0.x` recommended |

### Reporting a Vulnerability

Because **StudentTest (Windows Desktop)** handles school `.STDB` databases, student records, teacher credentials, exam banks, and local LAN mobile-upload sessions, **please DO NOT report security vulnerabilities through public GitHub Issues**.

Please report vulnerabilities privately via:

- **GitHub Private Security Advisories:**  
  [https://github.com/kuromineko/student-test/security/advisories/new](https://github.com/kuromineko/student-test/security/advisories/new)

Please provide:

1. Vulnerability type and potential impact
2. Affected version (e.g., `v2.0.1`) and Windows version
3. Clear reproduction steps or Proof of Concept (never attach real school `.STDB` files)
4. Suggested fix or mitigation, if any

### Response Timeline

- **Initial acknowledgment:** Within **72 hours**
- **Triage and impact assessment:** Within **7 business days**
- **Patch & coordinated disclosure:** Patched release binaries are published with updated `SHA256SUMS.txt` checksums

### Security Scope

Key areas of concern include:

- Authentication and credential storage (PBKDF2-SHA256 password hashing)
- 3-tier `.STDB` data isolation (School Master vs. Teacher Package vs. Sanitized Web-Export)
- PDPA compliance in Web-Export `.STDB` (must strictly exclude raw Citizen IDs, `Users`, `Teachers`, `Questions`, and `AnswerKeys`)
- Local Wi-Fi LAN mobile OMR upload endpoint security (`TeacherGradingWindow`)
- Safe parsing of untrusted `.xlsx`, image, and `.STDB` inputs (SQL injection, path traversal, memory safety)
- Release binary integrity verification (`SHA256SUMS.txt`)

### User Security Recommendations

1. **Download binaries only from official GitHub Releases** and verify SHA-256 checksums against `SHA256SUMS.txt`.
2. **Keep the Master `.STDB` restricted to Academic Admin machines:** distribute per-teacher `.STDB` files to teachers, and upload only **Web-Export `.STDB`** packages to the web portal.
3. **Use the Mobile LAN scanner only on trusted school/local Wi-Fi networks** and close the grading window when finished.
4. **Maintain regular `.STDB` backups** using the built-in Backup & Restore tool and store archives securely.
