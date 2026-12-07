using Microsoft.Win32;
using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace StudentTest.Views
{
    public partial class SuperAdminWindow : Window
    {
        // ตัวแปรเก็บที่อยู่ไฟล์รูปภาพ
        private string _selectedLogoPath = string.Empty;

        public SuperAdminWindow()
        {
            InitializeComponent();
        }

        private void BtnBrowseLogo_Click(object sender, RoutedEventArgs e)
        {
            // เปิดหน้าต่างให้เลือกไฟล์รูปภาพ
            OpenFileDialog openFileDialog = new OpenFileDialog();
            openFileDialog.Title = "เลือกโลโก้โรงเรียน";
            openFileDialog.Filter = "Image Files|*.jpg;*.jpeg;*.png";

            if (openFileDialog.ShowDialog() == true)
            {
                _selectedLogoPath = openFileDialog.FileName;
                TxtLogoPath.Text = _selectedLogoPath;

                // แสดงรูปภาพพรีวิวบนหน้าจอ
                try
                {
                    BitmapImage bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(_selectedLogoPath);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad; // โหลดเข้า RAM เพื่อไม่ให้ล็อคไฟล์
                    bitmap.EndInit();

                    ImgLogoPreview.Source = bitmap;
                }
                catch (Exception ex)
                {
                    MessageBox.Show("ไม่สามารถโหลดรูปภาพได้: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnGenerate_Click(object sender, RoutedEventArgs e)
        {
            // 1. ตรวจสอบข้อมูลเบื้องต้น
            if (string.IsNullOrWhiteSpace(TxtSchoolId.Text) || TxtSchoolId.Text.Length != 10)
            {
                MessageBox.Show("กรุณากรอกรหัส สพฐ. ให้ครบ 10 หลัก", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(TxtSchoolName.Text))
            {
                MessageBox.Show("กรุณากรอกชื่อโรงเรียน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 🌟 ตรวจสอบว่าไม่ได้เว้นว่าง Username/Password
            if (string.IsNullOrWhiteSpace(TxtAdminUser.Text) || string.IsNullOrWhiteSpace(TxtAdminPass.Text))
            {
                MessageBox.Show("กรุณากำหนด Username และ Password สำหรับผู้ดูแลระบบ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 2. ดึงข้อมูลจาก UI
            string schoolId = TxtSchoolId.Text;
            string schoolName = TxtSchoolName.Text;
            string schoolType = CmbSchoolType.Text;
            string address = TxtAddress.Text;
            string logoPath = _selectedLogoPath;

            // 🌟 ดึงข้อมูลบัญชีผู้ใช้
            string adminUser = TxtAdminUser.Text;
            string adminPass = TxtAdminPass.Text;

            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                Title = "บันทึกไฟล์ฐานข้อมูลสถานศึกษา (.STDB)",
                Filter = "StudentTest Database (*.STDB)|*.STDB",
                FileName = Services.SchoolDatabaseService.BuildDefaultFileName(schoolId, schoolName)
            };

            if (saveFileDialog.ShowDialog() != true)
            {
                return;
            }

            try
            {
                // 3. สร้างไฟล์ฐานข้อมูล (.STDB) โดยตรง
                Services.SchoolDatabaseService.CreateSchoolDatabase(
                    saveFileDialog.FileName,
                    schoolId,
                    schoolName,
                    schoolType,
                    address,
                    logoPath,
                    adminUser,
                    adminPass);

                MessageBox.Show($"สร้างไฟล์ฐานข้อมูลสถานศึกษาสำเร็จเรียบร้อยแล้ว!\n\nตำแหน่งไฟล์: {saveFileDialog.FileName}",
                                "สำเร็จ", MessageBoxButton.OK, MessageBoxImage.Information);

                this.DialogResult = true;
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("เกิดข้อผิดพลาดในการสร้างไฟล์: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}