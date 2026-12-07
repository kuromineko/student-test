using System;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace StudentTest.Views
{
    public partial class SuperAdminWindow : Window
    {
        private string _selectedLogoPath = string.Empty;

        public SuperAdminWindow()
        {
            InitializeComponent();
        }

        private void BtnBrowseLogo_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Title = "เลือกโลโก้โรงเรียน",
                Filter = "Image Files|*.jpg;*.jpeg;*.png"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                _selectedLogoPath = openFileDialog.FileName;
                TxtLogoPath.Text = _selectedLogoPath;

                try
                {
                    BitmapImage bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(_selectedLogoPath);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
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
            string schoolId = TxtSchoolId.Text.Trim();
            string schoolName = TxtSchoolName.Text.Trim();
            string schoolType = CmbSchoolType.Text.Trim();
            string address = TxtAddress.Text.Trim();
            string logoPath = _selectedLogoPath;
            string adminUser = TxtAdminUser.Text.Trim();
            string adminPass = TxtAdminPass.Text.Trim();

            if (schoolId.Length != 10 || !schoolId.All(char.IsDigit))
            {
                MessageBox.Show("กรุณากรอกรหัส สพฐ. เป็นตัวเลขให้ครบ 10 หลัก", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(schoolName))
            {
                MessageBox.Show("กรุณากรอกชื่อโรงเรียน", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(adminUser) || string.IsNullOrWhiteSpace(adminPass))
            {
                MessageBox.Show("กรุณากำหนด Username และ Password สำหรับผู้ดูแลระบบ", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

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