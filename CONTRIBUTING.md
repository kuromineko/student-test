# แนวทางการมีส่วนร่วมพัฒนาโครงการ (Contributing Guide)

**StudentTest (Windows Desktop)** — [ภาษาไทย](#ภาษาไทย) | [English](#english)

ขอบคุณที่สนใจร่วมพัฒนา **StudentTest** โปรแกรมเดสก์ท็อปบริหารงานวิชาการ ตัดเกรด ปพ.5 และตรวจข้อสอบ OMR แบบ Open Source ภายใต้สัญญาอนุญาต **MIT License**

---

## ภาษาไทย

### 1. รูปแบบการมีส่วนร่วม

- **แจ้งข้อผิดพลาด (Bug Reports):** เปิด Issue พร้อมระบุเวอร์ชันโปรแกรม, เวอร์ชัน Windows, ขั้นตอนการเกิดปัญหา และภาพหน้าจอหรือภาพตัวอย่างกระดาษคำตอบที่เซ็นเซอร์ชื่อ-รหัสจริงของนักเรียนแล้ว
- **เสนอความสามารถใหม่ (Feature Requests):** อธิบายบริบทการใช้งานจริงในสถานศึกษาเพื่อออกแบบให้สอดคล้องทั้งฝั่ง Desktop และ Web Portal
- **ส่งโค้ดปรับปรุง (Pull Requests):** แก้ไขบั๊ก ปรับปรุงอัลกอริทึม OpenCV OMR พัฒนาฟอร์มพิมพ์ A4 หรือเพิ่มความสามารถใหม่
- **เอกสารและคู่มือ:** ปรับปรุง `README.md` และคู่มือในตัวโปรแกรม (`UserGuideWindow.xaml`)

### 2. การเตรียมเครื่องสำหรับพัฒนา (Build Environment)

- **ระบบปฏิบัติการ:** Windows 10 หรือ Windows 11 (x64)
- **เครื่องมือ:** [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (Visual Studio 2026 หรือ VS Code)

ขั้นตอน Clone และ Build:

```powershell
git clone https://github.com/<your-username>/student-test.git
cd student-test
dotnet restore StudentTest/StudentTest.csproj
dotnet build StudentTest/StudentTest.csproj -c Release -p:Platform=x64
dotnet run --project StudentTest/StudentTest.csproj -p:Platform=x64
```

### 3. มาตรฐานการเขียนโค้ดและข้อกำหนดสำคัญ

ก่อนเปิด Pull Request กรุณาตรวจสอบทุกข้อต่อไปนี้:

- **Build สะอาดไร้คำเตือน:** คำสั่ง `dotnet build StudentTest/StudentTest.csproj -c Release -p:Platform=x64` ต้องผ่านด้วย **`0 Warning(s), 0 Error(s)`**
- **ฐานข้อมูล SQLite & Schema Compatibility:**
  - ใช้ Parameterized Queries (`SqliteCommand.Parameters.AddWithValue`) ทุกคำสั่ง SQL
  - การเพิ่มตารางหรือคอลัมน์ใหม่ต้องรองรับไฟล์ `.STDB` เดิมผ่าน `SchoolDatabaseService.EnsureSchema(...)` โดยไม่ทำให้ข้อมูลเก่าสูญหาย
- **สถาปัตยกรรมความปลอดภัย 3 ระดับของ `.STDB` & PDPA:**
  - **ห้ามเด็ดขาด** ในการส่งออกตาราง `Users`, `Teachers`, `Questions`, `AnswerKeys` หรือเลขบัตร ปชช. ตัวจริงเข้าสู่ไฟล์ **Web-Export `.STDB`** (ต้องแฮช SHA-256 และใส่ `WebExportMeta` เท่านั้น)
  - รักษาความเข้ากันได้ของ `.STDB` FormatVersion 2 กับฝั่ง [StudentTest Web Portal](https://github.com/kuromineko/StudentTest-Webportal)
- **มาตรฐานกระดาษคำตอบ OMR (100% Web Parity):**
  - พิกัดกระดาษคำตอบ `794×1123` ใน `AnswerSheetGeneratorWindow.xaml.cs` และตัวตรวจ OpenCV ใน `TeacherGradingWindow.xaml.cs` ต้องตรงกับฝั่ง Web Portal 100%
- **มาตรฐานเอกสารพิมพ์ A4 และ UI:**
  - เอกสารราชการ A4 (`AcademicPrintService.cs`, `ScoreReportWindow.xaml.cs`) ใช้ฟอนต์ `TH SarabunPSK` และหัวกระดาษแสดงเฉพาะตราประจำสถานศึกษาและชื่อโรงเรียน
  - ใช้ Vector SVG ใน `Resources/Icons.xaml` แทน Emoji และห้ามระบุชื่อซอฟต์แวร์เชิงพาณิชย์ของบุคคลที่สาม
- **ห้าม Commit ไฟล์ฐานข้อมูลจริง:** ตรวจสอบว่าไม่มีไฟล์ `*.STDB`, `*.sqlite`, `bin/`, `obj/` หรือ `dist/` หลุดเข้ามาใน Commit

### 4. ขั้นตอนการส่ง Pull Request

1. สร้าง Branch ใหม่จาก `main`:
   ```powershell
   git checkout -b fix/short-description
   # หรือ
   git checkout -b feat/short-description
   ```
2. ใช้รูปแบบ Commit แบบ Conventional Commits (`feat:`, `fix:`, `security:`, `docs:`, `refactor:`)
3. ทดสอบคอมไพล์ `Release | x64` และทดสอบหน้าต่างที่แก้ไขจริงด้วยฐานข้อมูลสมมติ
4. เปิด Pull Request มายัง Branch `main` พร้อมคำอธิบายการเปลี่ยนแปลงและผลการทดสอบ

### 5. สัญญาอนุญาตของการมีส่วนร่วม

การส่ง Pull Request เข้าสู่โครงการนี้ถือว่าคุณยินยอมให้ผลงานเผยแพร่ภายใต้สัญญาอนุญาต **[MIT License](LICENSE)** และปฏิบัติตาม **[หลักปฏิบัติของชุมชน (Code of Conduct)](CODE_OF_CONDUCT.md)**

---

## English

Thank you for your interest in contributing to **StudentTest (Windows Desktop)**, an open-source academic management, grading (PorPor 5), and OMR exam grading suite released under the **MIT License**.

### 1. Ways to Contribute

- **Bug Reports:** Open an Issue with your app version, Windows version, reproduction steps, and redacted screenshots or sample OMR scans (never attach real student personal data).
- **Feature Requests:** Describe real school workflows so features remain cohesive across Desktop and Web Portal.
- **Pull Requests:** Fix bugs, improve OpenCV OMR recognition, refine A4 print templates, or add features.
- **Documentation:** Improve `README.md` or the built-in `UserGuideWindow.xaml`.

### 2. Build Environment

- **OS:** Windows 10 or Windows 11 (`x64`)
- **SDK:** [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (Visual Studio 2026 or VS Code)

Clone and build:

```powershell
git clone https://github.com/<your-username>/student-test.git
cd student-test
dotnet restore StudentTest/StudentTest.csproj
dotnet build StudentTest/StudentTest.csproj -c Release -p:Platform=x64
dotnet run --project StudentTest/StudentTest.csproj -p:Platform=x64
```

### 3. Coding Standards & Checklist

Please verify every item before submitting a Pull Request:

- **Clean Release Build:** `dotnet build StudentTest/StudentTest.csproj -c Release -p:Platform=x64` must pass with **`0 Warning(s), 0 Error(s)`**.
- **SQLite Safety & Backward Compatibility:**
  - Use parameterized queries (`SqliteCommand.Parameters.AddWithValue`) for all SQL operations.
  - Ensure schema additions are idempotent inside `SchoolDatabaseService.EnsureSchema(...)` so existing `.STDB` files upgrade safely.
- **3-Tier `.STDB` Security & PDPA Compliance:**
  - **Never** export `Users`, `Teachers`, `Questions`, `AnswerKeys`, or raw Citizen IDs into **Web-Export `.STDB`** packages (salted SHA-256 hashes and `WebExportMeta` only).
  - Keep `.STDB` FormatVersion 2 fully compatible with [StudentTest Web Portal](https://github.com/kuromineko/StudentTest-Webportal).
- **OMR 100% Web Parity (`794×1123`):**
  - Keep `AnswerSheetGeneratorWindow.xaml.cs` and `TeacherGradingWindow.xaml.cs` geometry strictly aligned with Web Portal OMR sheets and scanner.
- **Official A4 Prints & Clean UI:**
  - Official A4 documents (`AcademicPrintService.cs`, `ScoreReportWindow.xaml.cs`) use `TH SarabunPSK` with clean headers (School Emblem + School Name only).
  - Use vector icons from `Resources/Icons.xaml` rather than emojis, and avoid third-party commercial software names.
- **No School Data or Build Artifacts:** Never commit `*.STDB`, `*.sqlite`, `bin/`, `obj/`, or `dist/`.

### 4. Pull Request Workflow

1. Branch from `main`:
   ```powershell
   git checkout -b fix/your-fix-name
   # or
   git checkout -b feat/your-feature-name
   ```
2. Use Conventional Commits (`feat:`, `fix:`, `security:`, `docs:`, `refactor:`).
3. Verify `Release | x64` compiles cleanly and manually test modified views with sample data.
4. Open a Pull Request targeting `main` with a clear summary and verification steps.

### 5. License & Conduct

By contributing, you agree that your contributions will be licensed under the **[MIT License](LICENSE)** and that you will abide by our **[Code of Conduct](CODE_OF_CONDUCT.md)**.
