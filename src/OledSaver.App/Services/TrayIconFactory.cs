using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OledSaver.App.Services;

internal static class TrayIconFactory
{
	public static NotifyIcon? Last { get; private set; }

	public static Icon Create(TrayVisualState state)
	{
		using Bitmap bitmap = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
		using Graphics graphics = Graphics.FromImage(bitmap);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
		graphics.Clear(Color.Transparent);
		switch (state)
		{
		case TrayVisualState.Active:
			DrawSun(graphics, Color.FromArgb(255, 209, 102));
			break;
		case TrayVisualState.Dimmed:
			DrawMoon(graphics, Color.FromArgb(160, 200, 255));
			break;
		case TrayVisualState.Paused:
			DrawTextGlyph(graphics, "Z", Color.FromArgb(140, 150, 165));
			break;
		case TrayVisualState.Hdr:
			DrawTextGlyph(graphics, "H", Color.FromArgb(196, 160, 255));
			break;
		case TrayVisualState.Error:
			DrawError(graphics);
			break;
		}
		nint hicon = bitmap.GetHicon();
		try
		{
			using Icon icon = Icon.FromHandle(hicon);
			return (Icon)icon.Clone();
		}
		finally
		{
			DestroyIcon(hicon);
		}
	}

	[DllImport("user32.dll")]
	private static extern bool DestroyIcon(nint handle);

	private static void DrawSun(Graphics g, Color color)
	{
		using Pen pen = new Pen(color, 2.5f)
		{
			StartCap = LineCap.Round,
			EndCap = LineCap.Round
		};
		using SolidBrush brush = new SolidBrush(color);
		for (int i = 0; i < 8; i++)
		{
			double num = (double)i * Math.PI / 4.0;
			float x = 16f + 10f * (float)Math.Cos(num);
			float y = 16f + 10f * (float)Math.Sin(num);
			float x2 = 16f + 14f * (float)Math.Cos(num);
			float y2 = 16f + 14f * (float)Math.Sin(num);
			g.DrawLine(pen, x, y, x2, y2);
		}
		g.FillEllipse(brush, 8f, 8f, 16f, 16f);
		using SolidBrush brush2 = new SolidBrush(Color.FromArgb(240, 245, 220, 110));
		g.FillEllipse(brush2, 11f, 11f, 10f, 10f);
	}

	private static void DrawMoon(Graphics g, Color color)
	{
		using Pen pen = new Pen(color, 3f)
		{
			StartCap = LineCap.Round,
			EndCap = LineCap.Round
		};
		g.DrawArc(pen, 7f, 7f, 18f, 18f, 40f, 230f);
		g.DrawArc(pen, 14f, 7f, 12f, 12f, 140f, 300f);
	}

	private static void DrawTextGlyph(Graphics g, string text, Color color)
	{
		using Font font = new Font("Segoe UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel);
		using SolidBrush brush = new SolidBrush(color);
		SizeF sizeF = g.MeasureString(text, font);
		g.DrawString(text, font, brush, (32f - sizeF.Width) / 2f, (32f - sizeF.Height) / 2f);
	}

	private static void DrawError(Graphics g)
	{
		using SolidBrush brush = new SolidBrush(Color.FromArgb(180, 35, 24));
		g.FillEllipse(brush, 4f, 4f, 24f, 24f);
		using Pen pen = new Pen(Color.White, 2.5f);
		g.DrawLine(pen, 16f, 9f, 16f, 18f);
		g.FillEllipse(Brushes.White, 15f, 21f, 2f, 2f);
	}
}
