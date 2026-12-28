using System;
using System.Windows;
using System.Windows.Controls;
using GameSaveCenter.Playnite.Infrastructure;

namespace GameSaveCenter.Playnite.Views
{
    public partial class BlueprintGameBanner : UserControl
    {
        private bool compact;
        private bool shortHost;
        private bool compactWithoutArtwork;
        private bool hasArtworkReference;

        public BlueprintGameBanner()
        {
            InitializeComponent();
            // The mask is transparent over the summary. Center fallback covers in the remaining region.
            Art.CoverViewport = new Rect(0.44, 0, 0.56, 1);
            SizeChanged += (_, __) => ApplyLayout();
            Art.ArtworkContextChanged += (_, __) => UpdateArtworkLayout();
        }

        public bool Compact
        {
            get => compact;
            set { compact = value; ApplyLayout(); }
        }

        /// <summary>Opt-in: keep a full artwork banner only for games with a Playnite image reference.</summary>
        public bool CompactWithoutArtwork
        {
            get => compactWithoutArtwork;
            set
            {
                compactWithoutArtwork = value;
                if (value) UpdateArtworkLayout();
                else ApplyLayout();
            }
        }

        private void UpdateArtworkLayout()
        {
            if (!compactWithoutArtwork) return;
            // Do not probe the disk or wait on bitmap decoding for layout decisions.
            // A stable SDK reference avoids shifting rows when an image finishes fading in.
            hasArtworkReference = Art.HasLocalArtworkReference();
            ApplyLayout();
        }

        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property == AdaptiveThemePaletteFactory.HighContrastActiveProperty && CompactWithoutArtwork && Surface != null)
                ApplyLayout();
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
            var plain = (!compactWithoutArtwork && shortHost) || ActualWidth < (compactWithoutArtwork ? 400 : 540) || (compactWithoutArtwork
                && ((!hasArtworkReference && Art.Owner == null) || SystemParameters.HighContrast || AdaptiveThemePaletteFactory.GetHighContrastActive(this)));
            Art.Visibility = plain ? Visibility.Collapsed : Visibility.Visible;
            Scope.Visibility = compact || (plain && !compactWithoutArtwork) ? Visibility.Collapsed : Visibility.Visible;
            Actions.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            // Only the Home caller opts in. A plain summary can put its one existing
            // action beside the fields; the artwork and narrow layouts keep the bottom action.
            var inlineHomeAction = plain && compactWithoutArtwork && !compact && ActualWidth >= 720;
            Grid.SetRow(Actions, inlineHomeAction ? 0 : 1);
            Grid.SetColumn(Actions, inlineHomeAction ? 1 : 0);
            Grid.SetColumnSpan(Actions, inlineHomeAction ? 1 : 2);
            Actions.Margin = inlineHomeAction ? new Thickness(16, 0, 0, 0)
                : plain && compactWithoutArtwork ? new Thickness(0, 6, 0, 0) : new Thickness(0, 14, 0, 0);
            Title.FontSize = plain ? 17 : compact ? 22 : 26;
            Surface.MinHeight = plain ? 0 : compact ? 112 :
                compactWithoutArtwork ? (shortHost || ActualWidth < 580 ? 144 : 232) : 192;
            Summary.Margin = plain ? new Thickness(12, 8, 12, 8) :
                new Thickness(22, 14, Math.Max(16, ActualWidth * (compactWithoutArtwork ? 0.46 : 0.53)), 14);
        }
    }
}
