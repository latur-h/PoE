using System;
using System.Collections.Generic;
using System.Drawing.Text;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PoE.dlls.Style
{
    public class FlatComboBox : ComboBox
    {
        public FlatComboBox()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;

            SetStyle(
                ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer,
                true);
        }
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;

            Color bgColor = e.State.HasFlag(DrawItemState.Selected)
                ? Color.FromArgb(50, 100, 180)
                : Color.FromArgb(31, 31, 31);

            using var backgroundBrush = new SolidBrush(bgColor);
            e.Graphics.FillRectangle(backgroundBrush, e.Bounds);

            string text = GetItemText(Items[e.Index])!;
            using var textBrush = new SolidBrush(StaticColors.ForeGround);

            var format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };

            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            e.Graphics.DrawString(text, Font, textBrush, e.Bounds, format);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(StaticColors.BackGround);
            e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            string text = GetItemText(SelectedItem) ?? string.Empty;
            using var brush = new SolidBrush(StaticColors.ForeGround);
            using var format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            };

            SizeF textSize = TextRenderer.MeasureText(text, Font);
            const int arrowPadding = 6;
            const int arrowWidth = 6;
            int totalWidth = (int)Math.Ceiling(textSize.Width) + arrowPadding + arrowWidth;
            int startX = (Width - totalWidth) / 2;
            int centerY = Height / 2;
            var textRect = new Rectangle(startX, 0, (int)textSize.Width, Height);
            e.Graphics.DrawString(text, Font, brush, textRect, format);

            int arrowX = textRect.Right + arrowPadding;
            Point[] triangle =
            [
                new Point(arrowX, centerY - 2),
                new Point(arrowX + arrowWidth, centerY - 2),
                new Point(arrowX + arrowWidth / 2, centerY + 2),
            ];
            e.Graphics.FillPolygon(brush, triangle);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!DroppedDown)
                DroppedDown = true;
        }
        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            SelectionLength = 0;
        }
        protected override void OnEnter(EventArgs e) => SelectionLength = 0;
    }
}
