using System.Drawing;
using Forms = System.Windows.Forms;

namespace NowTrax
{
    /// <summary>Menu dell'icona scuro, coi colori della finestra (Theme.xaml).</summary>
    public sealed class DarkMenu : Forms.ToolStripProfessionalRenderer
    {
        public static readonly Color Text = Theme.Drawing("Text");
        public DarkMenu() : base(new Palette()) { RoundedEdges = false; }

        protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Text : Theme.Drawing("Edge");
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(Forms.ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Text;
            base.OnRenderArrow(e);
        }

        sealed class Palette : Forms.ProfessionalColorTable
        {
            static readonly Color Back = Theme.Drawing("Field"), Hover = Theme.Drawing("HoverRaised"), Accent = Theme.Drawing("Accent"), Line = Theme.Drawing("Line");
            public override Color ToolStripDropDownBackground => Back;
            public override Color ImageMarginGradientBegin => Back;
            public override Color ImageMarginGradientMiddle => Back;
            public override Color ImageMarginGradientEnd => Back;
            public override Color MenuItemSelected => Hover;
            public override Color MenuItemSelectedGradientBegin => Hover;
            public override Color MenuItemSelectedGradientEnd => Hover;
            public override Color MenuItemBorder => Hover;
            public override Color MenuBorder => Line;
            public override Color SeparatorDark => Line;
            public override Color SeparatorLight => Back;
            public override Color CheckBackground => Accent;
            public override Color CheckSelectedBackground => Accent;
            public override Color ButtonSelectedBorder => Accent;
        }
    }
}
