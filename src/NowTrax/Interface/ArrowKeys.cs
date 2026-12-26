using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace NowTrax
{
    /// <summary>
    /// La tastiera per un gruppo di scelte: con Tab ci si ferma una volta sola, sulla scelta attuale, e con le frecce ci si muove tra le altre.
    /// </summary>
    public sealed class ArrowKeys
    {
        readonly FrameworkElement root;
        readonly Func<IEnumerable<RadioButton>> choices;

        /// <param name="select">Vero se muoversi vuol dire anche scegliere.</param>
        public ArrowKeys(FrameworkElement root, Func<IEnumerable<RadioButton>> choices, bool select = true)
        {
            this.root = root;
            this.choices = choices;
            root.AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler((o, e) => Refresh()));
            root.Loaded += (o, e) => Refresh();
            root.PreviewKeyDown += (o, e) =>
            {
                if (Keyboard.Modifiers != ModifierKeys.None) return;
                var all = Visible().ToList();
                int at = all.FindIndex(r => r.IsKeyboardFocused);
                if (at < 0 || !Target(all, at, e.Key, out var to)) return;
                e.Handled = true;
                if (to == null || to == all[at]) return;
                to.Focus();
                if (select) to.IsChecked = true;
            };
        }

        IEnumerable<RadioButton> Visible() => choices().Where(r => r.IsVisible && r.IsEnabled);

        /// <summary>Tab si ferma sulla scelta attuale, o sulla prima se non ce n'è una.</summary>
        public void Refresh()
        {
            var all = choices().ToList();
            var stop = all.Find(r => r.IsChecked == true) ?? all.FirstOrDefault();
            foreach (var r in all) r.IsTabStop = r == stop;
        }

        /// <summary>Falso se il tasto non serve a muoversi. In alto e in basso va alla scheda più vicina della riga accanto.</summary>
        bool Target(List<RadioButton> all, int at, Key key, out RadioButton to)
        {
            to = null;
            var spots = all.Select(r => r.TransformToAncestor(root).Transform(new Point(r.ActualWidth / 2, r.ActualHeight / 2))).ToList();
            var here = spots[at];
            bool oneRow = spots.All(p => Math.Abs(p.Y - here.Y) < 4);
            if (key == Key.Up && oneRow) key = Key.Left;
            if (key == Key.Down && oneRow) key = Key.Right;
            switch (key)
            {
                case Key.Left: to = all[Math.Max(0, at - 1)]; return true;
                case Key.Right: to = all[Math.Min(all.Count - 1, at + 1)]; return true;
                case Key.Home: to = all[0]; return true;
                case Key.End: to = all[all.Count - 1]; return true;
                case Key.Up:
                case Key.Down:
                    int way = key == Key.Down ? 1 : -1;
                    var next = Enumerable.Range(0, all.Count).Where(i => (spots[i].Y - here.Y) * way > 4)
                                         .OrderBy(i => Math.Round(Math.Abs(spots[i].Y - here.Y))).ThenBy(i => Math.Abs(spots[i].X - here.X)).ToList();
                    if (next.Count > 0) to = all[next[0]];
                    return true;
                default: return false;
            }
        }
    }
}
