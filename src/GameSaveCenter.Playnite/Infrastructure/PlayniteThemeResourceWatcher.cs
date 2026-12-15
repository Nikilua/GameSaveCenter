using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;

namespace GameSaveCenter.Playnite.Infrastructure
{
    /// <summary>Observes the host resources used by the adaptive palette while a page is loaded.</summary>
    internal sealed class PlayniteThemeResourceWatcher : IDisposable
    {
        private static readonly ConditionalWeakTable<FrameworkElement, PlayniteThemeResourceWatcher> Active = new();
        private static readonly (string Key, DependencyProperty Property)[] Resources = CreateResources();
        private readonly FrameworkElement host;
        private readonly Action changed;
        private DispatcherOperation? pending;
        private bool disposed;

        internal PlayniteThemeResourceWatcher(FrameworkElement host, Action changed)
        {
            this.host = host;
            this.changed = changed;
            Active.Add(host, this);
            foreach (var resource in Resources)
                host.SetResourceReference(resource.Property, resource.Key);
        }

        private static (string, DependencyProperty)[] CreateResources()
        {
            var keys = new[] { "ThemeDarkStyle", "TextBrush", "TextBrushDark", "WindowBackgroundBrush",
                "MainWindowBackgroundBrush", "WindowBackgourndBrush", "ControlBackgroundBrush", "BackgroundBrush",
                "DarkWindowBackgroundBrush", "DarkMainWindowBackgroundBrush", "DarkControlBackgroundBrush",
                // AccentBrush is written by the local palette. Watching it here would
                // requeue the palette on every refresh.
                "DarkBackgroundBrush", "HighlightGlyphBrush", "HoverBrush" };
            var result = new (string, DependencyProperty)[keys.Length];
            for (var i = 0; i < keys.Length; i++)
                result[i] = (keys[i], DependencyProperty.RegisterAttached("HostTheme" + keys[i], typeof(object),
                    typeof(PlayniteThemeResourceWatcher), new PropertyMetadata(null, OnResourceChanged)));
            return result;
        }

        private static void OnResourceChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
        {
            if (sender is FrameworkElement element && Active.TryGetValue(element, out var watcher))
                watcher.QueueRefresh();
        }

        private void QueueRefresh()
        {
            if (disposed || pending != null || host.Dispatcher.HasShutdownStarted) return;
            pending = host.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                pending = null;
                if (!disposed) changed();
            }));
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Active.Remove(host);
            pending?.Abort();
            pending = null;
            foreach (var resource in Resources) host.ClearValue(resource.Property);
        }
    }
}
