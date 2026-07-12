using System;
using System.Windows;
using System.Windows.Media.Animation;

namespace Kartes.desktop
{
    public partial class ToastNotificationWindow : Window
    {
        public ToastNotificationWindow(string type, string street, string priority)
        {
            InitializeComponent();
            lblType.Text = $"Τύπος: {type} ({priority})";
            lblLocation.Text = $"Τοποθεσία: {street}";

            this.Loaded += ToastNotificationWindow_Loaded;
        }

        private void ToastNotificationWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // Position at bottom-right corner of screen
            var desktopWorkingArea = SystemParameters.WorkArea;
            this.Left = desktopWorkingArea.Right - this.Width - 10;
            this.Top = desktopWorkingArea.Bottom; // Start off-screen

            // Slide up animation
            var slideAnimation = new DoubleAnimation
            {
                From = desktopWorkingArea.Bottom,
                To = desktopWorkingArea.Bottom - this.Height - 10,
                Duration = TimeSpan.FromMilliseconds(500),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };

            this.BeginAnimation(Window.TopProperty, slideAnimation);

            // Auto-close after 5 seconds with slide down
            var timer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(5)
            };
            timer.Tick += (s, args) =>
            {
                timer.Stop();
                var slideDown = new DoubleAnimation
                {
                    To = desktopWorkingArea.Bottom,
                    Duration = TimeSpan.FromMilliseconds(500),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
                };
                slideDown.Completed += (sender2, e2) => this.Close();
                this.BeginAnimation(Window.TopProperty, slideDown);
            };
            timer.Start();
        }
    }
}
