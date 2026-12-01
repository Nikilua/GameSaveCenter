using System;
using System.Windows.Input;
using System.Windows.Threading;
using Playnite.SDK;

namespace GameSaveCenter.Playnite.ViewModels
{
    public sealed class ReadWaitFeedback : ObservableObject
    {
        private readonly DispatcherTimer reveal;
        private readonly RelayCommand cancelCommand;
        private readonly Action statusChanged;
        private Action? cancel;
        private string waitingText = string.Empty;
        private string cancelledText = string.Empty;
        private string text = string.Empty;
        private bool isCancelling;
        private bool showCancel;

        internal ReadWaitFeedback(Action statusChanged, TimeSpan? revealDelay = null)
        {
            this.statusChanged = statusChanged;
            reveal = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = revealDelay ?? TimeSpan.FromMilliseconds(300)
            };
            reveal.Tick += (_, _) =>
            {
                reveal.Stop();
                if (cancel != null) Update(waitingText, visible: true);
            };
            cancelCommand = new RelayCommand(_ => Cancel(), _ => showCancel && !isCancelling);
        }

        public string Text => text;
        public bool ShowCancel => showCancel;
        public ICommand CancelCommand => cancelCommand;

        internal void Begin(string waiting, string cancelled, Action requestCancellation)
        {
            Reset();
            waitingText = waiting;
            cancelledText = cancelled;
            cancel = requestCancellation;
            reveal.Start();
        }

        internal void End()
        {
            var result = isCancelling ? cancelledText : string.Empty;
            Reset(result);
        }

        internal void Reset() => Reset(string.Empty);

        private void Reset(string result)
        {
            reveal.Stop();
            cancel = null;
            isCancelling = false;
            Update(result, visible: false);
        }

        private void Cancel()
        {
            var request = cancel;
            if (request == null || !showCancel || isCancelling) return;
            isCancelling = true;
            Update("正在取消…", visible: true);
            request();
        }

        private void Update(string nextText, bool visible)
        {
            var changed = !string.Equals(text, nextText, StringComparison.Ordinal);
            SetValue(ref text, nextText, nameof(Text));
            SetValue(ref showCancel, visible, nameof(ShowCancel));
            cancelCommand.RaiseCanExecuteChanged();
            if (changed) statusChanged();
        }
    }
}
