using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;

namespace StudentTest.Views
{
    public partial class AboutWindow : Window
    {
        public AboutWindow()
        {
            InitializeComponent();
        }

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri)
                {
                    UseShellExecute = true
                });
                e.Handled = true;
            }
            catch
            {
                MessageBox.Show($"ไม่สามารถเปิดลิงก์อัตโนมัติได้\nกรุณาคัดลอก URL: {e.Uri.AbsoluteUri}", "แจ้งเตือน", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}

