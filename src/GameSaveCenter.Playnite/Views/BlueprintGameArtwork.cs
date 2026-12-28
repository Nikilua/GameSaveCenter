using System;
using System.ComponentModel;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Converters;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.ViewModels;

namespace GameSaveCenter.Playnite.Views
{
    public enum BlueprintArtworkSource { BackgroundThenCover, BackgroundOnly, CoverOnly }

    // Rectangles with image brushes do not add the bitmap's natural size to layout.
    public sealed class BlueprintGameArtwork : Grid
    {
        public static readonly DependencyProperty GameProperty = DependencyProperty.Register(
            nameof(Game), typeof(GameStatusDto), typeof(BlueprintGameArtwork), new PropertyMetadata(null, OnSourceChanged));
        public static readonly DependencyProperty OwnerProperty = DependencyProperty.Register(
            nameof(Owner), typeof(DashboardViewModel), typeof(BlueprintGameArtwork), new PropertyMetadata(null, OnSourceChanged));

        public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
            nameof(Source), typeof(BlueprintArtworkSource), typeof(BlueprintGameArtwork),
            new PropertyMetadata(BlueprintArtworkSource.BackgroundThenCover, OnSourceChanged));
        private static readonly DependencyPropertyKey HasVisibleArtworkPropertyKey =
            DependencyProperty.RegisterReadOnly(nameof(HasVisibleArtwork), typeof(bool), typeof(BlueprintGameArtwork),
                new PropertyMetadata(false));
        public static readonly DependencyProperty HasVisibleArtworkProperty = HasVisibleArtworkPropertyKey.DependencyProperty;

        public BlueprintArtworkSource Source { get => (BlueprintArtworkSource)GetValue(SourceProperty); set => SetValue(SourceProperty, value); }
        public bool HasVisibleArtwork => (bool)GetValue(HasVisibleArtworkProperty);
        public GameStatusDto? Game { get => (GameStatusDto?)GetValue(GameProperty); set => SetValue(GameProperty, value); }
        public DashboardViewModel? Owner { get => (DashboardViewModel?)GetValue(OwnerProperty); set => SetValue(OwnerProperty, value); }

        private static readonly DependencyPropertyKey ArtworkUnavailablePropertyKey = DependencyProperty.RegisterReadOnly(
            nameof(ArtworkUnavailable), typeof(bool), typeof(BlueprintGameArtwork), new PropertyMetadata(false));
        public static readonly DependencyProperty ArtworkUnavailableProperty = ArtworkUnavailablePropertyKey.DependencyProperty;
        public bool ArtworkUnavailable => (bool)GetValue(ArtworkUnavailableProperty);

        internal event EventHandler? ArtworkContextChanged;

        internal bool HasLocalArtworkReference()
        {
            var owner = Owner;
            var id = Game?.PlayniteId;
            return owner != null && !string.IsNullOrWhiteSpace(id)
                && ((Source != BlueprintArtworkSource.CoverOnly && owner.GetLibraryArtwork(id!, cover: false) != null)
                    || (Source != BlueprintArtworkSource.BackgroundOnly && owner.GetLibraryArtwork(id!, cover: true) != null));
        }

        private readonly Rectangle previous = new Rectangle();
        private readonly Rectangle current = new Rectangle { RenderTransformOrigin = new Point(0.5, 0.5) };
        private readonly ScaleTransform artworkScale = new ScaleTransform();
        private string? presentedGame;
        private CancellationTokenSource? loading;
        private Window? host;
        private string? gameId;
        private int decodeWidth;
        private int generation;

        private readonly Func<string, bool, string?>? resolveArtwork;

        public BlueprintGameArtwork() : this(null) { }

        internal BlueprintGameArtwork(Func<string, bool, string?>? resolveArtwork)
        {
            this.resolveArtwork = resolveArtwork;
            IsHitTestVisible = false;
            Children.Add(previous);
            current.RenderTransform = artworkScale;
            Children.Add(current);
            Loaded += (_, __) =>
            {
                host = Window.GetWindow(this);
                if (host != null) host.StateChanged += OnHostStateChanged;
                SystemParameters.StaticPropertyChanged += OnSystemChanged;
                UpdateSource(true);
            };
            Unloaded += (_, __) =>
            {
                if (host != null) host.StateChanged -= OnHostStateChanged;
                SystemParameters.StaticPropertyChanged -= OnSystemChanged;
                host = null;
                ClearArtwork();
            };
            SizeChanged += (_, __) => UpdateSource(false);
            IsVisibleChanged += (_, __) => UpdateSource(false);
        }

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            UpdateSource(false);
        }

        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (!IsLoaded) return;
            if (e.Property == AdaptiveThemePaletteFactory.HighContrastActiveProperty) UpdateSource(true);
            if (e.Property == AdaptiveThemePaletteFactory.MotionEnabledActiveProperty && !CanAnimate) StopFade();
        }

        private bool CanAnimate => AdaptiveThemePaletteFactory.GetMotionEnabledActive(this) && GscMotion.IsEnabled(true);
        private void OnHostStateChanged(object? sender, EventArgs e) => UpdateSource(false);
        private void OnSystemChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(SystemParameters.HighContrast)
                && e.PropertyName != nameof(SystemParameters.ClientAreaAnimation)) return;
            if (!Dispatcher.CheckAccess())
            {
                if (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
                    Dispatcher.InvokeAsync(() => OnSystemChanged(null, e));
                return;
            }
            if (!IsLoaded) return;
            if (e.PropertyName == nameof(SystemParameters.HighContrast)) UpdateSource(true);
            if (e.PropertyName == nameof(SystemParameters.ClientAreaAnimation) && !CanAnimate) StopFade();
        }

        private static void OnSourceChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
        {
            var artwork = (BlueprintGameArtwork)target;
            if (e.Property == SourceProperty) artwork.ClearArtwork();
            artwork.ArtworkContextChanged?.Invoke(artwork, EventArgs.Empty);
            artwork.UpdateSource(true);
        }

        private void StopFade()
        {
            current.BeginAnimation(OpacityProperty, null);
            artworkScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            artworkScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            previous.Fill = null;
        }

        private void ClearArtwork()
        {
            SetValue(ArtworkUnavailablePropertyKey, false);
            generation++;
            loading?.Cancel();
            loading = null;
            StopFade();
            current.Fill = null;
            SetValue(HasVisibleArtworkPropertyKey, false);
            gameId = null;
        }

        internal static int DecodeWidth(double width, double scale)
            => (int)Math.Min(AsyncThumbnailLoader.MaximumDecodeDimension, Math.Ceiling(width * scale / 128) * 128);

        internal Rect CoverViewport { get; set; } = new Rect(0, 0, 1, 1);

        private Rect GetViewport(bool cover) => cover ? CoverViewport : new Rect(0, 0, 1, 1);

        internal ImageBrush CreateBrush(ImageSource image, bool cover)
            => new ImageBrush(image)
            {
                // The banner reserves a wide slot. Cropping a portrait to fill it loses faces and titles.
                Stretch = cover && CoverViewport.Width < 1 && image.Width <= image.Height
                    ? Stretch.Uniform : Stretch.UniformToFill,
                AlignmentX = cover && CoverViewport.Width < 1 ? AlignmentX.Center : AlignmentX.Right,
                Viewport = GetViewport(cover)
            };

        private async void UpdateSource(bool refresh)
        {
            var owner = Owner;
            var id = Game?.PlayniteId;
            if ((owner == null && resolveArtwork == null) || string.IsNullOrWhiteSpace(id) || !IsLoaded || !IsVisible || ActualWidth <= 0 ||
                host?.WindowState == WindowState.Minimized || SystemParameters.HighContrast ||
                AdaptiveThemePaletteFactory.GetHighContrastActive(this))
            {
                ClearArtwork();
                return;
            }

            var pixels = DecodeWidth(ActualWidth, VisualTreeHelper.GetDpi(this).DpiScaleX);
            if (!refresh && gameId == id && decodeWidth == pixels) return;
            if (gameId != id)
            {
                ClearArtwork();
                if (presentedGame != id) presentedGame = null;
                SetValue(ArtworkUnavailablePropertyKey, true);
            }
            gameId = id;
            decodeWidth = pixels;
            var request = ++generation;
            loading?.Cancel();
            StopFade();
            using var source = new CancellationTokenSource();
            loading = source;
            try
            {
                // A game change can arrive on the UI thread outside a dispatcher callback.
                // Enter its synchronization context before awaiting background decoding.
                if (!(SynchronizationContext.Current is System.Windows.Threading.DispatcherSynchronizationContext))
                {
                    await System.Windows.Threading.Dispatcher.Yield();
                    if (request != generation || source.IsCancellationRequested) return;
                }

                var first = Source == BlueprintArtworkSource.CoverOnly ? 1 : 0;
                var count = Source == BlueprintArtworkSource.BackgroundOnly ? 1 : 2;
                for (var index = first; index < count; index++)
                {
                    var path = resolveArtwork != null
                        ? resolveArtwork(id!, index == 1)
                        : owner!.GetLibraryArtwork(id!, cover: index == 1);
                    if (path == null) continue;
                    var image = await AsyncThumbnailLoader.LoadAsync(path, pixels, source.Token, preserveSourceSize: true);
                    if (request != generation || source.IsCancellationRequested || gameId != id) return;
                    if (image == null) continue;
                    SetValue(ArtworkUnavailablePropertyKey, false);
                    // A library edit can reuse the same cached bitmap in a different crop.
                    var isCover = index == 1;
                    if (current.Fill is ImageBrush existing && existing.ImageSource == image &&
                        existing.Viewport == GetViewport(isCover)) return;
                    previous.Fill = current.Fill;
                    current.Fill = CreateBrush(image, isCover);
                    SetValue(HasVisibleArtworkPropertyKey, true);
                    var changedGame = presentedGame != id;
                    presentedGame = id;
                    if (!CanAnimate || !changedGame) { StopFade(); return; }
                    var fade = new DoubleAnimation(0, 1, GscMotion.GetDuration(this, GscMotion.MotionDurationKind.Normal))
                    {
                        EasingFunction = GscMotion.CreateEaseOut(),
                        FillBehavior = FillBehavior.Stop
                    };
                    fade.Completed += (_, __) => { if (request == generation) StopFade(); };
                    var settle = new DoubleAnimation(1.04, 1, fade.Duration)
                    {
                        EasingFunction = GscMotion.CreateEaseOut(),
                        FillBehavior = FillBehavior.Stop
                    };
                    artworkScale.BeginAnimation(ScaleTransform.ScaleXProperty, settle);
                    artworkScale.BeginAnimation(ScaleTransform.ScaleYProperty, settle);
                    current.BeginAnimation(OpacityProperty, fade, HandoffBehavior.SnapshotAndReplace);
                    return;
                }
                current.Fill = null;
                SetValue(ArtworkUnavailablePropertyKey, true);
                SetValue(HasVisibleArtworkPropertyKey, false);
            }
            catch (OperationCanceledException) when (source.IsCancellationRequested) { }
            finally
            {
                if (request == generation) loading = null;
            }
        }
    }
}
