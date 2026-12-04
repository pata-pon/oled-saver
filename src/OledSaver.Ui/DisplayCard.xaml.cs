using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using OledSaver.Core.Models;
using OledSaver.Core.Policy;
using OledSaver.Core.Services;

namespace OledSaver.Ui;

public partial class DisplayCard : UserControl
{
	private readonly IOledSaverController _controller;

	private bool _updating;

	public DisplayState State { get; }

	public DisplayCard(DisplayState state, IOledSaverController controller, bool showDetails)
	{
		InitializeComponent();
		State = state;
		_controller = controller;
		ModeBox.ItemsSource = Enum.GetValues<DisplayMode>();
		DetailsPanel.Visibility = ((!showDetails) ? Visibility.Collapsed : Visibility.Visible);
		State.PropertyChanged += OnStatePropertyChanged;
		Refresh();
	}

	public void Refresh()
	{
		_updating = true;
		try
		{
			NameText.Text = State.Name;
			PrimaryBadge.Visibility = ((!State.IsPrimary) ? Visibility.Collapsed : Visibility.Visible);
			AutomationProperties.SetName(ModeBox, State.Name + " dimming mode");
			AutomationProperties.SetName(InfoButton, State.Name + " display information");
			ModeBox.SelectedItem = State.Mode;
			DimSlider.Value = State.ExtraDimPercent;
			DimSlider.IsEnabled = !State.HdrEnabled;
			DimValueText.Text = State.ExtraDimText;
			AutomationProperties.SetName(DimSlider, State.Name + " extra dimming " + State.ExtraDimPercent + " percent");
			ActiveText.Text = "Active: " + DimmingPolicy.Describe(State.Effective);
			TextBlock activeText = ActiveText;
			Brush foreground;
			if (State.HasError)
			{
				foreground = (Brush)FindResource("DangerBrush");
			}
			else if (State.IsHdrSuspended)
			{
				foreground = (Brush)FindResource("NoticeBrush");
			}
			else
			{
				foreground = (State.IsActiveDimming ? ((Brush)FindResource("AccentBrush")) : ((Brush)FindResource("SecondaryTextBrush")));
			}
			activeText.Foreground = foreground;
			StatusText.Text = State.Status;
			NoticeText.Text = State.Notice ?? string.Empty;
			NoticeText.Visibility = ((!State.HasNotice) ? Visibility.Collapsed : Visibility.Visible);
			ErrorText.Text = State.Error ?? string.Empty;
			ErrorText.Visibility = ((!State.HasError) ? Visibility.Collapsed : Visibility.Visible);
			OverlayWarning.Visibility = ((State.Effective != EffectiveMechanism.Overlay) ? Visibility.Collapsed : Visibility.Visible);
			EnabledCheck.IsChecked = State.Enabled;
			BlackoutButton.Content = (State.IsBlackedOut ? "Restore" : "Blackout");
			AutomationProperties.SetName(IdentifyButton, "Identify " + State.Name);
			AutomationProperties.SetName(InspectButton, "Inspect " + State.Name);
			AutomationProperties.SetName(BlackoutButton, (State.IsBlackedOut ? "Restore " : "Blackout ") + State.Name);
			ResolutionText.Text = $"{State.Width} x {State.Height} at {State.Left},{State.Top}";
			HdrText.Text = State.HdrText;
			DdcText.Text = State.DdcText;
		}
		finally
		{
			_updating = false;
		}
	}

	public void Detach()
	{
		State.PropertyChanged -= OnStatePropertyChanged;
	}

	private void OnStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		Refresh();
	}

	private void ModeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (!_updating && ModeBox.SelectedItem is DisplayMode mode)
		{
			_controller.SetMode(State.Id, mode);
		}
	}

	private void DimSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		if (!_updating)
		{
			_controller.SetExtraDim(State.Id, (int)Math.Round(e.NewValue));
		}
	}

	private void DimSlider_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
	{
		if (DimSlider.IsEnabled)
		{
			int num = ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) ? 1 : 5;
			int num2 = ((e.Delta > 0) ? num : (-num));
			int num3 = Math.Clamp(State.ExtraDimPercent + num2, 0, 100);
			DimSlider.Value = num3;
			e.Handled = true;
		}
	}

	private void DimSlider_PreviewKeyDown(object sender, KeyEventArgs e)
	{
		if (DimSlider.IsEnabled)
		{
			int num = ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) ? 1 : 5;
			int? num2 = e.Key switch
			{
				Key.Left or Key.Down => Math.Clamp(State.ExtraDimPercent - num, 0, 100),
				Key.Up or Key.Right => Math.Clamp(State.ExtraDimPercent + num, 0, 100),
				Key.PageDown => Math.Clamp(State.ExtraDimPercent - 10, 0, 100),
				Key.PageUp => Math.Clamp(State.ExtraDimPercent + 10, 0, 100),
				Key.Home => 0,
				Key.End => 100,
				_ => null
			};
			if (num2.HasValue)
			{
				DimSlider.Value = num2.Value;
				e.Handled = true;
			}
		}
	}

	private void EnabledCheck_Changed(object sender, RoutedEventArgs e)
	{
		if (!_updating)
		{
			_controller.SetDisplayEnabled(State.Id, EnabledCheck.IsChecked == true);
		}
	}

	private void IdentifyButton_Click(object sender, RoutedEventArgs e)
	{
		_controller.Identify(State.Id);
	}

	private void BlackoutButton_Click(object sender, RoutedEventArgs e)
	{
		_controller.Blackout(State.Id);
	}

	private void InspectButton_Click(object sender, RoutedEventArgs e)
	{
		_controller.InspectDisplay(State.Id);
	}

	private void InfoButton_Click(object sender, RoutedEventArgs e)
	{
		new InfoWindow("Display settings", "Mode selects how OLED Saver dims:" + Environment.NewLine + "Auto uses gamma, Hardware uses monitor brightness, Overlay uses a black layer, and Off restores everything." + Environment.NewLine + Environment.NewLine + "Extra dimming is an additive 0-100% software dimming. 0% leaves the display untouched." + Environment.NewLine + "HDR pauses all dimming." + Environment.NewLine + "Blackout temporarily turns a display black. Screensaver eligibility and care features are displayed separately.").Show();
	}

	public void RefreshBlackout()
	{
		BlackoutButton.Content = (State.IsBlackedOut ? "Restore" : "Blackout");
	}
}
