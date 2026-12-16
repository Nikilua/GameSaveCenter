using System.Windows.Input;
using System.Windows.Documents;

namespace GameSaveCenter.Playnite.Infrastructure
{
    internal static class TextCompositionState
    {
        internal static bool IsActive(TextComposition composition)
        {
            var framework = composition as FrameworkTextComposition;
            return (framework?.CompositionLength ?? 0) > 0
                || !string.IsNullOrEmpty(composition.CompositionText);
        }

        internal static bool IsUpdating(TextComposition composition)
            => IsActive(composition)
                || (composition is not FrameworkTextComposition && !string.IsNullOrEmpty(composition.Text));
    }
}
