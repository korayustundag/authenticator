using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace Authenticator.Controls
{
    /// <summary>
    /// Limits the keyboard input of a control to digits.
    /// </summary>
    public static class DigitFilter
    {
        public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
            "IsEnabled", typeof(bool), typeof(DigitFilter), new PropertyMetadata(false, OnIsEnabledChanged));

        public static bool GetIsEnabled(UIElement element) => (bool)element.GetValue(IsEnabledProperty);

        public static void SetIsEnabled(UIElement element, bool value) => element.SetValue(IsEnabledProperty, value);

        private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            UIElement element = (UIElement)d;
            element.PreviewTextInput -= Element_PreviewTextInput;
            element.PreviewKeyDown -= Element_PreviewKeyDown;

            if ((bool)e.NewValue)
            {
                element.PreviewTextInput += Element_PreviewTextInput;
                element.PreviewKeyDown += Element_PreviewKeyDown;
            }
        }

        private static void Element_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(c => c >= '0' && c <= '9');
        }

        // The space bar does not raise PreviewTextInput.
        private static void Element_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Space)
            {
                e.Handled = true;
            }
        }
    }
}
