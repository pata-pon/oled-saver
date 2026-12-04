using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace OledSaver.Ui;

public partial class InspectionWindow : Window, IComponentConnector
{
	private readonly int[] _colors = new int[4] { 0, 16777215, 8421504, 8388608 };

	private int _index;

	private readonly DispatcherTimer _timer;

	public InspectionWindow(string displayName)
	{
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		//IL_0046: Expected Obj, but got Unknown
		InitializeComponent();
		ThemeManager.Apply(this, ThemeManager.IsDarkMode);
		_timer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(3L)
		};
		_timer.Tick += (object? _, EventArgs _) =>
		{
			_index = (_index + 1) % _colors.Length;
			ApplyColor();
		};
		ApplyColor();
		KeyDown += (object _, KeyEventArgs e) =>
		{
			//IL_0001: Unknown result type (might be due to invalid IL or missing references)
			//IL_0008: Invalid comparison between Unknown and I4
			//IL_000b: Unknown result type (might be due to invalid IL or missing references)
			//IL_0012: Invalid comparison between Unknown and I4
			if ((int)e.Key == 13 || (int)e.Key == 18)
			{
				Close();
			}
		};
	}

	public void MoveToDisplay(int left, int top, int width, int height, double dpiScale)
	{
		Left = (double)left / Math.Max(1.0, dpiScale);
		Top = (double)top / Math.Max(1.0, dpiScale);
		Width = (double)width / Math.Max(1.0, dpiScale);
		Height = (double)height / Math.Max(1.0, dpiScale);
	}

	public void Begin()
	{
		_timer.Start();
	}

	public void Stop()
	{
		_timer.Stop();
	}

	private void ApplyColor()
	{
		byte r = (byte)((_colors[_index] >> 16) & 0xFF);
		byte g = (byte)((_colors[_index] >> 8) & 0xFF);
		byte b = (byte)(_colors[_index] & 0xFF);
		Root.Background = new SolidColorBrush(Color.FromRgb(r, g, b));
		Label.Text = "Panel inspection (" + (_index + 1) + " of " + _colors.Length + ") - Esc to close";
	}
}
