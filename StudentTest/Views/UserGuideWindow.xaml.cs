using System.Windows;

namespace StudentTest.Views
{
    public partial class UserGuideWindow : Window
    {
        public UserGuideWindow(int initialTabIndex = 0)
        {
            InitializeComponent();
            if (initialTabIndex >= 0 && initialTabIndex < GuideTabs.Items.Count)
            {
                GuideTabs.SelectedIndex = initialTabIndex;
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
    }
}

