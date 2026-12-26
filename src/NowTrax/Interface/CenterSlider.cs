using System;
using System.Windows;
using System.Windows.Controls;

namespace NowTrax
{
    /// <summary>Un cursore che si riempie dal centro, dove sta il valore originale: a zero è vuoto.</summary>
    public sealed class CenterSlider : Slider
    {
        const double Knob = 18; // larghezza del pomello in Controls.xaml
        FrameworkElement fill;

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            fill = GetTemplateChild("Fill") as FrameworkElement;
            Place();
        }

        protected override void OnValueChanged(double oldValue, double newValue) { base.OnValueChanged(oldValue, newValue); Place(); }
        protected override void OnMinimumChanged(double oldValue, double newValue) { base.OnMinimumChanged(oldValue, newValue); Place(); }
        protected override void OnMaximumChanged(double oldValue, double newValue) { base.OnMaximumChanged(oldValue, newValue); Place(); }
        protected override void OnRenderSizeChanged(SizeChangedInfo size) { base.OnRenderSizeChanged(size); Place(); }

        void Place()
        {
            if (fill == null || Maximum <= Minimum || ActualWidth <= Knob) return;
            double middle = ActualWidth / 2, at = Knob / 2 + (ActualWidth - Knob) * (Value - Minimum) / (Maximum - Minimum);
            fill.Margin = new Thickness(Math.Min(middle, at), 0, 0, 0);
            fill.Width = Math.Abs(at - middle);
        }
    }
}
