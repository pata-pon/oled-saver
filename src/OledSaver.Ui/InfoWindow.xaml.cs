using System;
using System.Windows;
using System.Windows.Markup;

namespace OledSaver.Ui;

public partial class InfoWindow : Window, IComponentConnector
{
	public InfoWindow(string title, string body)
	{
		InitializeComponent();
		ThemeManager.Apply(this, ThemeManager.IsDarkMode);
		SourceInitialized += (object? _, EventArgs _) =>
		{
			ThemeManager.ApplyWindowChrome(this, ThemeManager.IsDarkMode);
		};
		Title = title;
		TitleText.Text = title;
		BodyText.Text = body;
	}

	private void Close_Click(object sender, RoutedEventArgs e)
	{
		Close();
	}
}
