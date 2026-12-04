using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace OledSaver.Core.Models;

public sealed class DisplayState : INotifyPropertyChanged
{
	private string _name = string.Empty;

	private bool _isPrimary;

	private int _width;

	private int _height;

	private int _left;

	private int _top;

	private bool _hdrSupported;

	private bool _hdrEnabled;

	private bool _isInternal;

	private bool? _ddcAvailable;

	private bool _enabled = true;

	private DisplayMode _mode;

	private int _extraDimPercent;

	private EffectiveMechanism _effective;

	private string _status = "Not applied";

	private string? _error;

	private string? _notice;

	private bool _isPaused;

	private bool _isBlackedOut;

	public required string Id { get; init; }

	public string Name
	{
		get
		{
			return _name;
		}
		set
		{
			Set(ref _name, value, "Name");
		}
	}

	public bool IsPrimary
	{
		get
		{
			return _isPrimary;
		}
		set
		{
			Set(ref _isPrimary, value, "IsPrimary");
		}
	}

	public int Width
	{
		get
		{
			return _width;
		}
		set
		{
			Set(ref _width, value, "Width");
		}
	}

	public int Height
	{
		get
		{
			return _height;
		}
		set
		{
			Set(ref _height, value, "Height");
		}
	}

	public int Left
	{
		get
		{
			return _left;
		}
		set
		{
			Set(ref _left, value, "Left");
		}
	}

	public int Top
	{
		get
		{
			return _top;
		}
		set
		{
			Set(ref _top, value, "Top");
		}
	}

	public DisplayBounds Bounds => new DisplayBounds(Left, Top, Width, Height);

	public bool HdrSupported
	{
		get
		{
			return _hdrSupported;
		}
		set
		{
			Set(ref _hdrSupported, value, "HdrSupported");
		}
	}

	public bool HdrEnabled
	{
		get
		{
			return _hdrEnabled;
		}
		set
		{
			if (Set(ref _hdrEnabled, value, "HdrEnabled"))
			{
				OnPropertyChanged("CanDim");
				OnPropertyChanged("HdrText");
			}
		}
	}

	public bool IsInternal
	{
		get
		{
			return _isInternal;
		}
		set
		{
			Set(ref _isInternal, value, "IsInternal");
		}
	}

	public bool? DdcAvailable
	{
		get
		{
			return _ddcAvailable;
		}
		set
		{
			if (Set(ref _ddcAvailable, value, "DdcAvailable"))
			{
				OnPropertyChanged("DdcText");
			}
		}
	}

	public string DdcText
	{
		get
		{
			bool? ddcAvailable = DdcAvailable;
			if (ddcAvailable.HasValue)
			{
				if (ddcAvailable == true)
				{
					return "DDC/CI available";
				}
				return "DDC/CI unavailable";
			}
			return "DDC/CI not checked";
		}
	}

	public bool Enabled
	{
		get
		{
			return _enabled;
		}
		set
		{
			if (Set(ref _enabled, value, "Enabled"))
			{
				OnPropertyChanged("CanDim");
			}
		}
	}

	public DisplayMode Mode
	{
		get
		{
			return _mode;
		}
		set
		{
			Set(ref _mode, value, "Mode");
		}
	}

	public int ExtraDimPercent
	{
		get
		{
			return _extraDimPercent;
		}
		set
		{
			if (Set(ref _extraDimPercent, value, "ExtraDimPercent"))
			{
				OnPropertyChanged("ExtraDimText");
			}
		}
	}

	public string ExtraDimText => $"{ExtraDimPercent}%";

	public EffectiveMechanism Effective
	{
		get
		{
			return _effective;
		}
		set
		{
			if (Set(ref _effective, value, "Effective"))
			{
				OnPropertyChanged("IsHdrSuspended");
				OnPropertyChanged("IsActiveDimming");
			}
		}
	}

	public bool IsHdrSuspended => Effective == EffectiveMechanism.HdrSuspended;

	public bool IsActiveDimming
	{
		get
		{
			EffectiveMechanism effective = Effective;
			if ((uint)(effective - 1) <= 2u)
			{
				return true;
			}
			return false;
		}
	}

	public string Status
	{
		get
		{
			return _status;
		}
		set
		{
			Set(ref _status, value, "Status");
		}
	}

	public string? Error
	{
		get
		{
			return _error;
		}
		set
		{
			if (Set(ref _error, value, "Error"))
			{
				OnPropertyChanged("HasError");
			}
		}
	}

	public bool HasError => !string.IsNullOrWhiteSpace(Error);

	public bool IsBlackedOut
	{
		get
		{
			return _isBlackedOut;
		}
		set
		{
			Set(ref _isBlackedOut, value, "IsBlackedOut");
		}
	}

	public string? Notice
	{
		get
		{
			return _notice;
		}
		set
		{
			if (Set(ref _notice, value, "Notice"))
			{
				OnPropertyChanged("HasNotice");
			}
		}
	}

	public bool HasNotice => !string.IsNullOrWhiteSpace(Notice);

	public bool IsPaused
	{
		get
		{
			return _isPaused;
		}
		set
		{
			if (Set(ref _isPaused, value, "IsPaused"))
			{
				OnPropertyChanged("CanDim");
			}
		}
	}

	public bool CanDim
	{
		get
		{
			if (Enabled && !HdrEnabled)
			{
				return !IsPaused;
			}
			return false;
		}
	}

	public string HdrText
	{
		get
		{
			if (!HdrEnabled)
			{
				if (!HdrSupported)
				{
					return "HDR not reported";
				}
				return "HDR available";
			}
			return "HDR active - dimming suspended";
		}
	}

	public string ModeText => Mode.ToString();

	public event PropertyChangedEventHandler? PropertyChanged;

	private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
	{
		if (EqualityComparer<T>.Default.Equals(field, value))
		{
			return false;
		}
		field = value;
		OnPropertyChanged(name);
		return true;
	}

	private void OnPropertyChanged([CallerMemberName] string? name = null)
	{
		PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
	}
}
