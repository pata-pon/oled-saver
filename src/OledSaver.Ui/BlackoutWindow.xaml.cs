using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;

namespace OledSaver.Ui;

public partial class BlackoutWindow : Window
{
	private int _remainingSeconds;

	private static double DpiScale => 1.0;

	public BlackoutWindow(string displayName, int blackSeconds)
	{
		InitializeComponent();
		_remainingSeconds = Math.Max(0, blackSeconds);
		Message.Text = displayName + " is blacked out." + Environment.NewLine + ((_remainingSeconds > 0) ? ("It will restore in about " + _remainingSeconds + " seconds.") : "Press Esc to restore.");
		KeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Escape)
			{
				Close();
			}
		};
	}

	public void MoveToDisplay(int left, int top, int width, int height)
	{
		Left = (double)left / DpiScale;
		Top = (double)top / DpiScale;
		Width = (double)width / DpiScale;
		Height = (double)height / DpiScale;
	}
}
