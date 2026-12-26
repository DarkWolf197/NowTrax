using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace NowTrax
{
    /// <summary>I movimenti: ogni riga di "in" e "out" cambia una proprietà di un livello, da "from" a "to" oppure passando per i "frames".</summary>
    public sealed partial class StyleBanner
    {
        /// <summary>Le trasformazioni di un livello, nell'ordine in cui si applicano.</summary>
        sealed class Moves
        {
            public readonly SkewTransform Skew = new SkewTransform();
            public readonly ScaleTransform Scale = new ScaleTransform();
            public readonly RotateTransform Turn = new RotateTransform();
            public readonly TranslateTransform Shift = new TranslateTransform();
        }

        readonly Dictionary<UIElement, Moves> moves = new Dictionary<UIElement, Moves>();

        Moves MovesOf(UIElement e)
        {
            if (moves.TryGetValue(e, out var known)) return known;
            var m = moves[e] = new Moves();
            var own = e.RenderTransform; // la misura dei disegni come la coppa
            var chain = new TransformGroup { Children = { m.Skew, m.Scale, m.Turn, m.Shift } };
            if (own != null && !own.Value.IsIdentity) chain.Children.Insert(0, own);
            e.RenderTransform = chain;
            return m;
        }

        static IEasingFunction Ease(string name)
        {
            switch (name)
            {
                case null: return null;
                case "out": return new QuarticEase { EasingMode = EasingMode.EaseOut };
                case "in": return new QuarticEase { EasingMode = EasingMode.EaseIn };
                case "softOut": return new QuadraticEase { EasingMode = EasingMode.EaseOut };
                case "softIn": return new QuadraticEase { EasingMode = EasingMode.EaseIn };
                case "bounce": return new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.4 };
                case "sine": return new SineEase();
                default: throw new FormatException($"\"{name}\" non è un andamento (in, out, softIn, softOut, bounce, sine)");
            }
        }

        static IEnumerable<string> Targets(JsonObject motion)
        {
            var target = motion.Get<object>("target");
            return target is List<object> many ? many.Cast<string>() : new[] { target as string ?? throw new FormatException("in un movimento manca \"target\"") };
        }

        /// <summary>Un movimento che punta a un id sbagliato non farebbe niente, senza dirlo.</summary>
        void Check(JsonObject from, string name)
        {
            var known = new HashSet<string> { "all" };
            void Look(object value)
            {
                if (value is List<object> list) list.ForEach(Look);
                if (!(value is JsonObject item)) return;
                if (item.TryGetValue("id", out var id) && id is string text) known.Add(text);
                foreach (var inner in item.Values) Look(inner);
            }
            Look(style.Get<object>("layers"));
            Look(style.Get<object>("parts"));
            foreach (var item in List(from, name))
                foreach (var target in Targets(item as JsonObject ?? throw new FormatException($"in \"{name}\" ogni movimento va tra {{ }}")))
                    if (!target.Contains("{") && !known.Any(id => id == target || id.Contains("{") && Regex.IsMatch(target, "^" + Regex.Replace(Regex.Escape(id), @"\\\{.*?}", ".*") + "$"))) throw new FormatException($"\"{name}\" muove \"{target}\", ma nessun livello ha questo id");
        }

        /// <summary>Avvia i movimenti e restituisce quanti millisecondi durano in tutto.</summary>
        double Play(List<object> motions)
        {
            double longest = 0;
            try
            {
                foreach (JsonObject motion in motions)
                    Repeat(motion, () =>
                    {
                        var parts = Targets(motion).SelectMany(t => ids.TryGetValue(Fill(t), out var list) ? list : new List<UIElement>()).ToList();
                        var stagger = Number(motion, "stagger", 0); // con le lettere: quanto dopo la prima parte l'ultima
                        for (int i = 0; i < parts.Count; i++) longest = Math.Max(longest, Move(parts[i], motion, stagger * i / Math.Max(1, parts.Count - 1)));
                    });
            }
            catch (Exception ex) { Log.Write("Movimento in " + file, ex); }
            return longest;
        }

        /// <summary>Muove un livello e restituisce quando finisce, o 0 se non finisce mai.</summary>
        double Move(UIElement e, JsonObject motion, double late)
        {
            var name = motion.Get<string>("prop") ?? throw new FormatException("in un movimento manca \"prop\"");
            bool loops = motion.Has("loop");
            if (Still && (loops || motion.Get("live", false))) return 0; // le figure della galleria sono ferme

            var film = new Film { Delay = Number(motion, "delay", 0) + late, Ease = Ease(motion.Get<string>("ease")), Steps = motion.Get("steps", false), Loop = loops, Back = motion.Get<object>("loop") as string == "back" };
            bool color = name == "color";
            if (motion.Has("frames"))
                foreach (var frame in List(motion, "frames"))
                {
                    if (!(frame is List<object> pair) || pair.Count != 2) throw new FormatException("\"frames\" è fatto di coppie [millisecondi, valore]");
                    film.Frames.Add((Number(pair[0]), Number(pair[1])));
                }
            else
            {
                film.Length = Number(motion, "ms", 0);
                if (!color) { film.From = motion.Has("from") ? Number(motion["from"]) : (double?)null; film.To = Number(motion.Get<object>("to")); }
            }

            switch (name)
            {
                case "opacity": film.Run(e, OpacityProperty); break;
                case "x": film.Run(MovesOf(e).Shift, TranslateTransform.XProperty); break;
                case "y": film.Run(MovesOf(e).Shift, TranslateTransform.YProperty); break;
                case "scale": film.Run(MovesOf(e).Scale, ScaleTransform.ScaleXProperty); film.Run(MovesOf(e).Scale, ScaleTransform.ScaleYProperty); break;
                case "scaleX": film.Run(MovesOf(e).Scale, ScaleTransform.ScaleXProperty); break;
                case "scaleY": film.Run(MovesOf(e).Scale, ScaleTransform.ScaleYProperty); break;
                case "rotate": film.Run(MovesOf(e).Turn, RotateTransform.AngleProperty); break;
                case "w": film.Run(e, WidthProperty); break;
                case "h": film.Run(e, HeightProperty); break;
                // Il bordo destro, o sinistro, della zona visibile; oppure quanto è aperta dal centro, da 0 a 1.
                case "reveal": film.Run(Cut(e), r => new Rect(cuts[e].Left, cuts[e].Top, Math.Max(0, r - cuts[e].Left), cuts[e].Height)); break;
                case "revealLeft": film.Run(Cut(e), l => new Rect(l, cuts[e].Top, Math.Max(0, cuts[e].Right - l), cuts[e].Height)); break;
                case "revealCenter": film.Run(Cut(e), k => new Rect(cuts[e].Left + cuts[e].Width * (1 - k) / 2, cuts[e].Top, cuts[e].Width * k, cuts[e].Height)); break;
                case "color":
                    var brush = (e is Shape shape ? shape.Fill : (e as TextBlock)?.Foreground) as SolidColorBrush ?? throw new FormatException("\"color\" muove solo colori pieni");
                    Color from = default, to = default;
                    Tint(motion.Get<object>("from"), c => from = c);
                    Tint(motion.Get<object>("to"), c => to = c);
                    film.Run(brush, from, to);
                    break;
                default: throw new FormatException($"\"{name}\" non è una proprietà che si può muovere");
            }
            return loops ? 0 : film.End;
        }

        RectangleGeometry Cut(UIElement e) => cuts.ContainsKey(e) ? (RectangleGeometry)e.Clip : throw new FormatException("\"reveal\" vuole un livello con \"clip\"");

        /// <summary>Com'è fatto un movimento, prima di sapere che cosa muove.</summary>
        sealed class Film
        {
            public double Delay, Length;
            public double? From;
            public double To;
            public readonly List<(double at, double value)> Frames = new List<(double, double)>(); // copiati dai fotogrammi: in linea retta dall'uno all'altro
            public IEasingFunction Ease;
            public bool Steps, Loop, Back;

            public double End => Delay + (Frames.Count > 0 ? Frames[Frames.Count - 1].at : Length);

            double Last => Frames.Count > 0 ? Frames[Frames.Count - 1].value : To;
            double? First => Frames.Count > 0 ? Frames[0].value : From;

            static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);

            T Timed<T>(T animation) where T : AnimationTimeline
            {
                animation.BeginTime = Ms(Delay);
                if (Loop) animation.RepeatBehavior = RepeatBehavior.Forever;
                if (Back) animation.AutoReverse = true;
                return animation;
            }

            public void Run(IAnimatable target, DependencyProperty property)
            {
                if (Still || First != null) ((DependencyObject)target).SetValue(property, Still ? Last : First.Value);
                if (Still) return;
                if (Frames.Count == 0) { target.BeginAnimation(property, Timed(new DoubleAnimation { From = From, To = To, Duration = Ms(Length), EasingFunction = Ease })); return; }
                var film = Timed(new DoubleAnimationUsingKeyFrames());
                foreach (var (at, value) in Frames)
                    film.KeyFrames.Add(Steps ? new DiscreteDoubleKeyFrame(value, Ms(at)) : (DoubleKeyFrame)new LinearDoubleKeyFrame(value, Ms(at)));
                target.BeginAnimation(property, film);
            }

            public void Run(RectangleGeometry cut, Func<double, Rect> open)
            {
                cut.Rect = open(Still ? Last : First ?? throw new FormatException("a \"reveal\" serve \"from\""));
                if (Still) return;
                if (Frames.Count == 0) { cut.BeginAnimation(RectangleGeometry.RectProperty, Timed(new RectAnimation(open(From.Value), open(To), Ms(Length)) { EasingFunction = Ease })); return; }
                var film = Timed(new RectAnimationUsingKeyFrames());
                foreach (var (at, value) in Frames)
                    film.KeyFrames.Add(Steps ? new DiscreteRectKeyFrame(open(value), Ms(at)) : (RectKeyFrame)new LinearRectKeyFrame(open(value), Ms(at)));
                cut.BeginAnimation(RectangleGeometry.RectProperty, film);
            }

            public void Run(SolidColorBrush brush, Color from, Color to)
            {
                brush.Color = Still ? to : from;
                if (!Still) brush.BeginAnimation(SolidColorBrush.ColorProperty, Timed(new ColorAnimation(from, to, Ms(Length)) { EasingFunction = Ease }));
            }
        }

        // ---------- testo che si scrive una lettera alla volta ----------

        readonly List<(TextBlock box, string text)> queue = new List<(TextBlock, string)>();
        readonly DispatcherTimer typing = new DispatcherTimer(), wait = new DispatcherTimer();
        string caret = "";
        int line, letter, step = 1;

        void Type(TextBlock box) { if (Still) return; queue.Add((box, box.Text)); box.Text = ""; }

        void TypeNext()
        {
            if (line >= queue.Count) { typing.Stop(); return; }
            var (box, text) = queue[line];
            letter = Math.Min(text.Length, letter + step);
            if (letter > 0 && letter < text.Length && char.IsHighSurrogate(text[letter - 1])) letter++; // non spezzare le emoji
            box.Text = text.Substring(0, letter) + (letter < text.Length || line == queue.Count - 1 ? caret : "");
            if (letter == text.Length) { line++; letter = 0; }
        }

        void StartTyping()
        {
            if (queue.Count == 0) return;
            var how = style.Get<JsonObject>("typing") ?? new JsonObject();
            typing.Interval = TimeSpan.FromMilliseconds(Number(how, "ms", 18));
            caret = how.Get("caret", "");
            // I titoli lunghi si scrivono più in fretta: tutto il testo compare entro un secondo e mezzo circa.
            step = Math.Max(1, (int)Math.Ceiling(queue.Sum(q => q.text.Length) * typing.Interval.TotalMilliseconds / 900));
            wait.Interval = TimeSpan.FromMilliseconds(Number(how, "delay", 0));
            wait.Tick += (o, e) => { wait.Stop(); typing.Start(); };
            wait.Start();
        }
    }
}
