using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System;
using System.Windows.Threading;

namespace GameSaveCenter.Playnite.Controls
{
    /// <summary>
    /// Lightweight shared presenter for Loading, Empty, Error, Degraded, Offline and
    /// Disabled workspace states. Business commands stay in the ViewModel; this control
    /// only renders the state and an optional retry action.
    /// </summary>
    public sealed class WorkspaceStatePresenter : ContentControl
    {
        private DispatcherTimer? loadingFeedbackTimer;
        private static readonly DependencyPropertyKey IsLoadingFeedbackReadyPropertyKey = DependencyProperty.RegisterReadOnly(
            nameof(IsLoadingFeedbackReady), typeof(bool), typeof(WorkspaceStatePresenter), new PropertyMetadata(false));
        public static readonly DependencyProperty IsLoadingFeedbackReadyProperty = IsLoadingFeedbackReadyPropertyKey.DependencyProperty;
        public bool IsLoadingFeedbackReady => (bool)GetValue(IsLoadingFeedbackReadyProperty);

        public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(
            nameof(IsCompact), typeof(bool), typeof(WorkspaceStatePresenter), new PropertyMetadata(false));

        public bool IsCompact
        {
            get => (bool)GetValue(IsCompactProperty);
            set => SetValue(IsCompactProperty, value);
        }

        public static readonly DependencyProperty StateProperty = DependencyProperty.Register(
            nameof(State), typeof(string), typeof(WorkspaceStatePresenter),
            new PropertyMetadata("Empty", (owner, _) => ((WorkspaceStatePresenter)owner).ShowCurrentState()));

        public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
            nameof(Title), typeof(string), typeof(WorkspaceStatePresenter), new PropertyMetadata(string.Empty));

        public static readonly DependencyProperty MessageProperty = DependencyProperty.Register(
            nameof(Message), typeof(string), typeof(WorkspaceStatePresenter), new PropertyMetadata(string.Empty));

        public static readonly DependencyProperty DetailProperty = DependencyProperty.Register(
            nameof(Detail), typeof(string), typeof(WorkspaceStatePresenter), new PropertyMetadata(string.Empty));

        public static readonly DependencyProperty RetryCommandProperty = DependencyProperty.Register(
            nameof(RetryCommand), typeof(ICommand), typeof(WorkspaceStatePresenter), new PropertyMetadata(null));

        public static readonly DependencyProperty RetryTextProperty = DependencyProperty.Register(
            nameof(RetryText), typeof(string), typeof(WorkspaceStatePresenter), new PropertyMetadata("重试"));

        static WorkspaceStatePresenter()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(WorkspaceStatePresenter),
                new FrameworkPropertyMetadata(typeof(WorkspaceStatePresenter)));
        }

        public WorkspaceStatePresenter()
        {
            Loaded += (_, __) => UpdateLoadingFeedback();
            Unloaded += (_, __) => StopLoadingFeedback();
            IsVisibleChanged += (_, __) => ShowCurrentState();
        }

        private void ShowCurrentState()
        {
            if (IsVisible && GetTemplateChild("StateScroll") is ScrollViewer scroll && scroll.VerticalOffset > 0)
                scroll.ScrollToTop();
            UpdateLoadingFeedback();
        }

        private void UpdateLoadingFeedback()
        {
            StopLoadingFeedback();
            if (State != "Loading")
            {
                SetValue(IsLoadingFeedbackReadyPropertyKey, true);
                return;
            }

            SetValue(IsLoadingFeedbackReadyPropertyKey, false);
            if (!IsLoaded || !IsVisible)
                return;

            // Only the visual feedback waits. The caller's loading/error/data state is
            // never delayed, and Hidden in the template keeps the same measured slot.
            loadingFeedbackTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
            {
                Interval = TimeSpan.FromMilliseconds(180)
            };
            loadingFeedbackTimer.Tick += OnLoadingFeedbackReady;
            loadingFeedbackTimer.Start();
        }

        private void OnLoadingFeedbackReady(object? sender, EventArgs e)
        {
            StopLoadingFeedback();
            if (IsLoaded && IsVisible && State == "Loading")
                SetValue(IsLoadingFeedbackReadyPropertyKey, true);
        }

        private void StopLoadingFeedback()
        {
            if (loadingFeedbackTimer == null)
                return;
            loadingFeedbackTimer.Stop();
            loadingFeedbackTimer.Tick -= OnLoadingFeedbackReady;
            loadingFeedbackTimer = null;
        }

        public string State
        {
            get => (string)GetValue(StateProperty);
            set => SetValue(StateProperty, value);
        }

        public string Title
        {
            get => (string)GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        public string Message
        {
            get => (string)GetValue(MessageProperty);
            set => SetValue(MessageProperty, value);
        }

        public string Detail
        {
            get => (string)GetValue(DetailProperty);
            set => SetValue(DetailProperty, value);
        }

        public ICommand? RetryCommand
        {
            get => (ICommand?)GetValue(RetryCommandProperty);
            set => SetValue(RetryCommandProperty, value);
        }

        public string RetryText
        {
            get => (string)GetValue(RetryTextProperty);
            set => SetValue(RetryTextProperty, value);
        }

        public string StateGlyph => State switch
        {
            "Loading" => "\uE823",
            "Error" => "\uE711",
            "Degraded" => "\uE7BA",
            "Offline" => "\uE774",
            "Disabled" => "\uE7B3",
            _ => "\uE7BA"
        };

        public string StateDisplay => State switch
        {
            "Loading" => "加载中",
            "Error" => "错误",
            "Degraded" => "部分可用",
            "FilterEmpty" => "无结果",
            "Offline" => "离线",
            "Disabled" => "已禁用",
            _ => "暂无内容"
        };
    }
}
