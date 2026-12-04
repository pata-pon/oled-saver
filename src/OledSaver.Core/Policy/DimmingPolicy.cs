using System;
using OledSaver.Core.Models;

namespace OledSaver.Core.Policy;

public static class DimmingPolicy
{
	public const double MaximumSoftwareDimFraction = 0.8;

	public const int MaximumOverlayAlpha = 204;

	public static int ClampPercent(int percent)
	{
		return Math.Clamp(percent, 0, 100);
	}

	public static double GammaFactor(int extraDimPercent)
	{
		int num = ClampPercent(extraDimPercent);
		return 1.0 - 0.8 * (double)num / 100.0;
	}

	public static byte OverlayAlpha(int extraDimPercent)
	{
		int num = ClampPercent(extraDimPercent);
		return (byte)Math.Round(0.8 * (double)num / 100.0 * 255.0);
	}

	public static uint HardwareTarget(uint baseline, uint minimum, uint maximum, int extraDimPercent)
	{
		int num = ClampPercent(extraDimPercent);
		double num2 = 1.0 - 0.8 * (double)num / 100.0;
		long value = (long)Math.Round((double)baseline * num2, MidpointRounding.AwayFromZero);
		uint num3 = Math.Max(1u, minimum);
		uint num4 = Math.Max(num3, maximum);
		return (uint)Math.Clamp(value, num3, num4);
	}

	public static EffectiveMechanism ResolveAuto(bool hdrActive, bool gammaAvailable)
	{
		if (hdrActive)
		{
			return EffectiveMechanism.HdrSuspended;
		}
		if (!gammaAvailable)
		{
			return EffectiveMechanism.Overlay;
		}
		return EffectiveMechanism.Gamma;
	}

	public static string Describe(DisplayMode mode)
	{
		return mode switch
		{
			DisplayMode.Auto => "Auto", 
			DisplayMode.Hardware => "Hardware", 
			DisplayMode.Gamma => "Gamma", 
			DisplayMode.Overlay => "Overlay", 
			DisplayMode.Off => "Off", 
			_ => mode.ToString(), 
		};
	}

	public static string Describe(EffectiveMechanism mechanism)
	{
		return mechanism switch
		{
			EffectiveMechanism.None => "Off", 
			EffectiveMechanism.Gamma => "Gamma", 
			EffectiveMechanism.Overlay => "Overlay", 
			EffectiveMechanism.Hardware => "Hardware", 
			EffectiveMechanism.HdrSuspended => "HDR suspended", 
			EffectiveMechanism.Paused => "Paused", 
			EffectiveMechanism.Blackout => "Blacked out", 
			EffectiveMechanism.Error => "Error", 
			_ => mechanism.ToString(), 
		};
	}
}
