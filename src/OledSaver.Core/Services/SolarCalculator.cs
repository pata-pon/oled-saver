using System;

namespace OledSaver.Core.Services;

/// <summary>
/// Local sunrise/sunset estimation for schedules that follow the sun.
/// The calculation is the NOAA approximation and does not require network access.
/// </summary>
public static class SolarCalculator
{
	public static (DateTime Sunrise, DateTime Sunset) Calculate(DateTime date, double latitude, double longitude)
	{
		double radians = Math.PI / 180.0;
		double dayAngle = Math.PI * 2.0 / 365.0 * ((date.DayOfYear - 1) + 0.5);
		double declination = (0.006918 - 0.399912 * Math.Cos(dayAngle) + 0.070257 * Math.Sin(dayAngle)
			- 0.006758 * Math.Cos(2.0 * dayAngle) + 0.000907 * Math.Sin(2.0 * dayAngle)
			- 0.002697 * Math.Cos(3.0 * dayAngle) + 0.00148 * Math.Sin(3.0 * dayAngle)) * radians;

		double latitudeRadians = Math.Clamp(latitude, -89.0, 89.0) * radians;
		double denominator = Math.Cos(latitudeRadians) * Math.Cos(declination);
		double cosHourAngle = denominator == 0.0
			? 0.0
			: (Math.Cos(90.833 * radians) - Math.Sin(latitudeRadians) * Math.Sin(declination)) / denominator;

		double hourAngle = 180.0 / Math.PI * Math.Acos(Math.Clamp(cosHourAngle, -1.0, 1.0));
		double sunriseMinutes = 720.0 - 4.0 * longitude - hourAngle * 4.0;
		double sunsetMinutes = 720.0 - 4.0 * longitude + hourAngle * 4.0;

		try
		{
			DateTime utcDate = DateTime.SpecifyKind(date.Date, DateTimeKind.Utc);
			return (
				Sunrise: utcDate.AddMinutes(sunriseMinutes).ToLocalTime(),
				Sunset: utcDate.AddMinutes(sunsetMinutes).ToLocalTime());
		}
		catch (ArgumentOutOfRangeException)
		{
			return (Sunrise: date.AddHours(6.0), Sunset: date.AddHours(18.0));
		}
	}
}
