using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PoE.dlls.Style
{
    public class FlatTabControl : TabControl
    {
        private static readonly Font HeaderFont = new("Roboto", 16, FontStyle.Regular, GraphicsUnit.Pixel);
        private static readonly SolidBrush HeaderFill = new(StaticColors.BackGround);
        private static readonly Pen UnderlinePen = new(StaticColors.Underline, 1);

        public FlatTabControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

            DrawMode = TabDrawMode.OwnerDrawFixed;
            ItemSize = new Size(100, 32);
            SizeMode = TabSizeMode.Fixed;
            Appearance = TabAppearance.Normal;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            for (int i = 0; i < TabCount; i++)
                DrawTabHeader(e.Graphics, i);
        }
        private void DrawTabHeader(Graphics g, int index)
        {
            TabPage tab = TabPages[index];
            bool isSelected = index == SelectedIndex;
            Rectangle bounds = GetTabRect(index);

            g.FillRectangle(HeaderFill, bounds);

            Color color = isSelected ? StaticColors.TabControlSelectedForeGround : StaticColors.TabControlForeGround;
            TextRenderer.DrawText(g, tab.Text, HeaderFont, bounds, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            if (!isSelected)
                return;

            for (int i = 0; i < 3; i++)
                g.DrawLine(UnderlinePen, bounds.Left, bounds.Bottom - 1 - i, bounds.Right, bounds.Bottom - 1 - i);
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(StaticColors.BackGround);
        }
        protected override bool ShowFocusCues => false;
    }

}
