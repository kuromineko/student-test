using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace StudentTest
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        private static ImageSource? _sharedAppIcon;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            try
            {
                var uri = new Uri("pack://application:,,,/Resources/AppIcon.ico", UriKind.Absolute);
                _sharedAppIcon = BitmapFrame.Create(uri);
                _sharedAppIcon.Freeze();

                EventManager.RegisterClassHandler(
                    typeof(Window),
                    FrameworkElement.LoadedEvent,
                    new RoutedEventHandler(OnAnyWindowLoaded));
            }
            catch
            {
                // Fallback to Win32 ApplicationIcon embedded in executable
            }
        }

        private static void OnAnyWindowLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is Window window && window.Icon == null && _sharedAppIcon != null)
            {
                window.Icon = _sharedAppIcon;
            }
        }
    }
}
