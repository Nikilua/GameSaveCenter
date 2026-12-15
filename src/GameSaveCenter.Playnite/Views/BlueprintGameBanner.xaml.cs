using System;
using System.Windows;
using System.Windows.Controls;

namespace GameSaveCenter.Playnite.Views
{
    public partial class BlueprintGameBanner : UserControl
    {
        private bool compact;
        private bool shortHost;

        public BlueprintGameBanner()
        {
            InitializeComponent();
            SizeChanged += (_, __) => ApplyLayout();
        }

        public bool Compact
        {
            get => compact;
            set { compact = value; ApplyLayout(); }
        }

        internal void SetViewportHeight(double height)
        {
            var next = height > 0 && height < 540;
            if (next == shortHost) return;
            shortHost = next;
            ApplyLayout();
        }

        private void ApplyLayout()
        {
            var plain = shortHost || ActualWidth < 540;
            Art.Visibility = plain ? Visibility.Collapsed : Visibility.Visible;
            Scope.Visibility = compact || plain ? Visibility.Collapsed : Visibility.Visible;
            Actions.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            Title.FontSize = plain ? 17 : compact ? 22 : 26;
            Surface.MinHeight = plain ? 0 : compact ? 112 : 192;
            Summary.Margin = plain ? new Thickness(12, 8, 12, 8) :
                new Thickness(22, 14, Math.Max(16, ActualWidth * 0.53), 14);
        }
    }
}
